using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Data;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Miu;

sealed partial class Desk
{
    const int ChatPageSize = 16;
    const int MaxAttachmentBytes = 8 * 1024 * 1024;
    sealed record ChatFile(string Name, string Text, byte[] Png);
    sealed class ChatDraft { public string Text = "", Role = "auto"; public ChatFile File; }
    sealed record HistoryRow(string Id, string Title, string Date, bool Pinned)
    {
        public string Options => Words.T("会话操作");
        public string Detail => (Pinned?Words.T("已置顶")+" · ":"")+Title+
            (DateTimeOffset.TryParse(Date,out var at)?"\n"+at.ToLocalTime().ToString("g"):"");
        public override string ToString() => Title;
    }
    sealed record ChatStamp(string Id,string Role,string Body,string At,bool CanRetry,string Media);

    internal sealed class ChatScroll : ScrollViewer
    {
        double target,position,last;
        bool moving;
        public bool Following => ScrollableHeight-(moving?target:VerticalOffset)<36;
        public ChatScroll(){
            Unloaded+=(_,_)=>Stop();
            PreviewMouseDown+=(_,_)=>Stop();
            PreviewKeyDown+=(_,_)=>Stop();
        }
        public void Stop(){
            CompositionTarget.Rendering-=Advance;
            moving=false;
        }
        public void KeepPosition(FrameworkElement item,double y){
            UpdateLayout();
            double shift=item.TranslatePoint(new Point(),this).Y-y;
            if(moving){target=Math.Max(0,target+shift);position=Math.Max(0,position+shift);}
            ScrollToVerticalOffset(VerticalOffset+shift);
        }
        protected override void OnPreviewMouseWheel(MouseWheelEventArgs e){
            if(ScrollableHeight<=0||Keyboard.Modifiers!=ModifierKeys.None){base.OnPreviewMouseWheel(e);return;}
            int lines=SystemParameters.WheelScrollLines;
            double amount=lines<0?ViewportHeight*.9:lines*22;
            target=Math.Clamp((moving?target:VerticalOffset)-amount*e.Delta/120,0,ScrollableHeight);
            e.Handled=true;
            if(!BubbleMotion.Enabled){Stop();ScrollToVerticalOffset(target);return;}
            if(moving)return;
            moving=true;position=VerticalOffset;last=0;
            CompositionTarget.Rendering+=Advance;
        }
        void Advance(object sender,EventArgs args){
            double now=((RenderingEventArgs)args).RenderingTime.TotalSeconds;
            double dt=last==0?1d/90:Math.Max(0,now-last);last=now;
            target=Math.Min(target,ScrollableHeight);
            position=target+(position-target)*Math.Exp(-dt*24);
            if(Math.Abs(position-target)<.5){position=target;Stop();}
            ScrollToVerticalOffset(position);
        }
    }
    sealed record ChatReceipt(string Session, string Payload, string Typed, ChatFile File);
    readonly Dictionary<string, ChatDraft> conversationDrafts = new();
    Grid conversationView, conversationPane, chatComposer; Border conversationRail; ColumnDefinition historyColumn;
    TextBox conversationEditor, conversationQuery; ListBox conversationIndex;
    StackPanel conversationRows, attachmentStrip; Border replyActions082; DockPanel incomingRow; MessageReader conversationLive; ThinkingIndicator thinking; TextBlock conversationTitle, conversationState;
    ChatScroll conversationScroll; Button drawerClose, sendButton, voiceButton, historyButton, newButton, modelButton;
    DispatcherTimer streamClock, searchClock;
    string activeRequestSession, conversationId, pendingStream = "", voiceSession, queryText = "";
    long beforeMessage; readonly Stack<long> newerPages = new();
    bool changingIndex, showingHistory, reviewing, recognizing, replacingEditor;
    int historyGeneration;
    ChatReceipt receipt;
    string lastSentAnimation;
    bool MountedChat => conversationView != null && ReferenceEquals(scroll.Content, conversationView) && page == "聊天";
    bool CurrentChat(string id) => MountedChat && id == conversationId && id == e.Books.Session;
    bool SessionLocked => e.Busy || reviewing || recognizing || e.Voice.Recording;
    ChatDraft DraftFor(string id) { if (!conversationDrafts.TryGetValue(id, out var d)) conversationDrafts[id] = d = new(){Text=e.Books.LoadDraft(id)}; return d; }
    static TextBlock ChatText(string text, double size = 14, string tone = "ink", bool bold = false) => MarkdownV4.Text(Words.T(text), size, tone, bold);
    Button ChatAction(string name, Action action, bool primary = false)
    {
        var b = Btn(name, action); b.Style = (Style)FindResource(primary ? "primaryBtn" : "auxBtn");
        b.Padding = new Thickness(primary ? 14 : 8, 4, primary ? 14 : 8, 4); b.Margin = new Thickness(1); b.MinHeight = 29;
        AutomationProperties.SetName(b, Words.T(name)); return b;
    }
    static void ChatRow(Grid g, UIElement el, int row) { Grid.SetRow(el, row); g.Children.Add(el); }
    static Grid ChatGrid(params GridLength[] heights) { var g = new Grid(); foreach (var h in heights) g.RowDefinitions.Add(new() { Height = h }); return g; }
    
    static GridLength Fill => new(1, GridUnitType.Star);
    void ChatNotice(string msg) { if (MountedChat) conversationState.Text = Words.T(msg); }
    void CopyChatText(string text)=>ChatCopy.Text(text,ChatNotice);

    void BindChatSession(string sid, bool switchSession=false)
    {
        if (switchSession) NextHint();
        conversationEditor.Tag = ComposerHint;
        conversationId = sid; beforeMessage = 0; newerPages.Clear(); pendingStream = "";
        streamClock?.Stop(); replacingEditor = true; conversationEditor.Text = DraftFor(sid).Text; replacingEditor = false;
        RefreshStage(); e.Attachments?.Notify(); conversationScroll.Stop(); conversationScroll.ScrollToEnd();
    }

    // Host owns the outer ScrollViewer's scrollbar settings and the rest of the Desk shell.
    public void ChatV4()
    {
        streamClock?.Stop(); searchClock?.Stop(); historyGeneration++;
        PinChatRequest();
        var g = conversationView = new Grid { ClipToBounds = true, Background = Brushes.Transparent };
        historyColumn = new ColumnDefinition { Width = new GridLength(188) }; g.ColumnDefinitions.Add(historyColumn); g.ColumnDefinitions.Add(new());
        conversationRail = BuildChatRail(); g.Children.Add(conversationRail);
        conversationPane = ChatGrid(GridLength.Auto, Fill, GridLength.Auto); Grid.SetColumn(conversationPane, 1); g.Children.Add(conversationPane);
        var bar = new DockPanel { Margin = new Thickness(12, 6, 12, 5) };
        historyButton = ChatAction("历史", () => { showingHistory = !showingHistory; ArrangeChat(); if (showingHistory) conversationQuery.Focus(); });
        DockPanel.SetDock(historyButton, Dock.Left); bar.Children.Add(historyButton);
        var export = ChatAction("导出", ExportChat); DockPanel.SetDock(export, Dock.Right); bar.Children.Add(export);
        var copySession=ChatCopy.Icon("复制会话",()=>ChatCopy.Session(e.Books,ChatNotice),true);
        DockPanel.SetDock(copySession,Dock.Right);bar.Children.Add(copySession);
        var favorites=ChatIcon(WorkView.L("收藏的消息","Favorites"),"\uE734",()=>SearchMessages082(true));
        DockPanel.SetDock(favorites,Dock.Right);bar.Children.Add(favorites);
        var messages=ChatIcon(WorkView.L("搜索全部消息","Search all messages"),"\uE721",()=>SearchMessages082(false));
        DockPanel.SetDock(messages,Dock.Right);bar.Children.Add(messages);
        Button memory=null;
        memory=ChatIcon(WorkView.L("会话记忆","Chat memory"),"\uE82D",()=>{
            var pop=Material.Flyout(this,Words.English?260:218);pop.PlacementTarget=memory;MemoryMenu091(pop);pop.IsOpen=true;
        });
        DockPanel.SetDock(memory,Dock.Right);bar.Children.Add(memory);
        conversationTitle = ChatText("新对话", 14, "ink", true); conversationTitle.TextWrapping = TextWrapping.NoWrap; conversationTitle.TextTrimming = TextTrimming.CharacterEllipsis; conversationTitle.VerticalAlignment = VerticalAlignment.Center;
        bar.Children.Add(conversationTitle); var line = new Border { Child = bar, BorderThickness = new Thickness(0, 0, 0, 1) }; line.SetResourceReference(Border.BorderBrushProperty, "hair"); ChatRow(conversationPane, line, 0);
        conversationRows=new StackPanel();
        conversationLive=new MessageReader("",CopyChatText,false,true,e.Stickers);
        incomingRow=MessageLine(conversationLive,false);incomingRow.Visibility=Visibility.Collapsed;
        var reading = new StackPanel { MaxWidth = 740, Margin = new Thickness(20, 8, 20, 4) };
        reading.Children.Add(conversationRows);reading.Children.Add(thinking=new ThinkingIndicator());reading.Children.Add(incomingRow);reading.Children.Add(replyActions082=new Border());
        conversationScroll = new ChatScroll { Content = reading, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        ChatRow(conversationPane, conversationScroll, 1); AddBottom082(); ChatRow(conversationPane, BuildChatComposer(), 2);
        scroll.Content = g; showingHistory = false; BindChatSession(e.Books.Session);
        g.SizeChanged += (_, _) => { if (MountedChat && ReferenceEquals(g, conversationView)) ArrangeChat(); };
        g.Unloaded += (_, _) => { if (ReferenceEquals(g, conversationView)) { streamClock?.Stop(); searchClock?.Stop(); historyGeneration++; } };
        ArrangeChat(); RenderChatV4();
        if (e.Voice.Recording) WatchRecording();
    }
    Button ChatIcon(string label,string glyph,Action action)
    {
        var b=ChatAction(label,action);
        b.Width=b.Height=32; b.Padding=new Thickness(0); b.Tag=glyph;
        b.ContentTemplate=(DataTemplate)FindResource("chatActionIcon");
        b.ToolTip=Words.T(label); AutomationProperties.SetName(b,Words.T(label));
        return b;
    }
    Border BuildChatRail()
    {
        var rail = ChatGrid(GridLength.Auto, GridLength.Auto, Fill, GridLength.Auto);
        var header = new DockPanel { Margin = new Thickness(4,0,0,8) };
        newButton = ChatIcon("新对话","\uE710", () => SwitchChat(U.Id()));
        newButton.SetResourceReference(Control.ForegroundProperty,"brand");
        DockPanel.SetDock(newButton,Dock.Right); header.Children.Add(newButton);
        var caption=ChatText("本机会话",15,"ink",true);caption.VerticalAlignment=VerticalAlignment.Center;header.Children.Add(caption);
        ChatRow(rail,header,0);
        var search = new DockPanel { Margin=new Thickness(10,0,8,0) };
        var magnifier=Glyph("E721",13);magnifier.Margin=new Thickness(0,0,6,0);search.Children.Add(magnifier);
        conversationQuery = new TextBox { Style=(Style)FindResource("homeEditor"), Tag = Words.T("搜索本机对话"),
            Text = queryText, MaxLength = 200, FontSize=13, VerticalAlignment=VerticalAlignment.Center };
        AutomationProperties.SetName(conversationQuery,Words.T("搜索本机对话"));search.Children.Add(conversationQuery);
        var field=new Border{Child=search,Height=35,CornerRadius=new CornerRadius(10),BorderThickness=new Thickness(1),Margin=new Thickness(0,0,1,9)};
        field.SetResourceReference(Border.BackgroundProperty,"homeGlass");
        field.SetResourceReference(Border.BorderBrushProperty,"hair");
        conversationQuery.IsKeyboardFocusedChanged+=(_,k)=>field.SetResourceReference(Border.BorderBrushProperty,(bool)k.NewValue?"homeEdge":"hair");
        ChatRow(rail,field,1);
        searchClock = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(240) };
        searchClock.Tick += (_, _) => { searchClock.Stop(); QueueIndex(); };
        conversationQuery.TextChanged += (_, _) => { queryText = conversationQuery.Text; historyGeneration++; searchClock.Stop(); searchClock.Start(); };
        conversationIndex = new ListBox { Style=(Style)FindResource("chatSessions") }; AutomationProperties.SetName(conversationIndex, Words.T("历史会话"));
        conversationIndex.SelectionChanged += (_, _) => { if (!changingIndex && conversationIndex.SelectedItem is HistoryRow item && item.Id != conversationId) SwitchChat(item.Id); };
        ChatRow(rail, conversationIndex, 2);
        WireHistoryMenu();
        conversationIndex.ToolTip=Words.T("右键打开会话操作");
        drawerClose=ChatAction("收起历史",()=>{showingHistory=false;ArrangeChat();historyButton.Focus();});ChatRow(rail,drawerClose,3);
        var b = new Border { Child=rail, CornerRadius=new CornerRadius(16), Padding=new Thickness(11,10,10,8), BorderThickness=new Thickness(1) };
        b.SetResourceReference(Border.BackgroundProperty, "rail");
        b.SetResourceReference(Border.BorderBrushProperty, "rim");
        return b;
    }
    void WireHistoryMenu()
    {
        var list=conversationIndex;
        ListBoxItem Row(object source)=>source is DependencyObject node ? ItemsControl.ContainerFromElement(list,node) as ListBoxItem : null;
        // Right click must not focus or switch to a different conversation.
        list.PreviewMouseDown+=(_,a)=>{if(a.ChangedButton==MouseButton.Right&&Row(a.OriginalSource)!=null)a.Handled=true;};
        list.PreviewMouseUp+=(_,a)=>{
            if(a.ChangedButton!=MouseButton.Right||Row(a.OriginalSource) is not ListBoxItem row)return;
            a.Handled=true;ShowHistoryMenu(row,true);
        };
        list.AddHandler(Button.ClickEvent,new RoutedEventHandler((_,a)=>{
            if(a.OriginalSource is Button { Tag:"chatMore" } && Row(a.OriginalSource) is ListBoxItem row){
                a.Handled=true;ShowHistoryMenu(row,false);
            }
        }));
        list.PreviewKeyDown+=(_,a)=>{
            if(list.SelectedItem is not HistoryRow chat)return;
            if(a.Key==Key.Apps||a.Key==Key.F10&&Keyboard.Modifiers==ModifierKeys.Shift){
                a.Handled=true;
                if(list.ItemContainerGenerator.ContainerFromItem(chat) is ListBoxItem row)ShowHistoryMenu(row,false);
            }else if(Keyboard.Modifiers==ModifierKeys.None&&(a.Key==Key.F2||a.Key==Key.Delete)){
                a.Handled=true;EditConversation(chat,a.Key==Key.F2?RenameChat:DeleteChat);
            }
        };
    }
    void ShowHistoryMenu(ListBoxItem row,bool pointer)
    {
        if(row.DataContext is not HistoryRow chat||!row.IsEnabled||SessionLocked||receipt!=null)return;
        var menu=Material.Flyout(this,193);
        menu.PlacementTarget=row;
        menu.Placement=pointer?System.Windows.Controls.Primitives.PlacementMode.MousePoint:System.Windows.Controls.Primitives.PlacementMode.Bottom;
        if(!pointer){menu.HorizontalOffset=Math.Max(0,row.ActualWidth-193);menu.VerticalOffset=-6;}
        void Add(string name,string icon,Action<HistoryRow> action,string key="",bool danger=false){
            var option=Material.MenuAction(name,icon,key,danger);
            option.Click+=(_,_)=>EditConversation(chat,action);
            menu.Items.Add(option);
        }
        Add(chat.Pinned?"取消置顶":"置顶",chat.Pinned?"\uE77A":"\uE718",item=>{
            e.Books.PinConversation(item.Id,!item.Pinned);QueueIndex(item.Id);
        });
        Add("重命名","\uE70F",RenameChat,"F2");
        Add("复制会话","\uE8C8",item=>ChatCopy.Session(e.Books,ChatNotice,item.Id));
        menu.Items.Add(new Separator());
        Add("删除会话","\uE74D",DeleteChat,"Del",true);
        menu.IsOpen=true;
    }
    void EditConversation(HistoryRow chat,Action<HistoryRow> action)
    {
        if(!MountedChat||SessionLocked||receipt!=null)return;
        try{action(chat);}catch(Exception ex){ChatNotice(U.Safe(ex.Message));}
    }
    void RenameChat(HistoryRow chat)
    {
        var form=new StackPanel{Margin=new Thickness(20,5,20,16)};
        var dialog=DetailWindow(this,"重命名会话",form,440,171,resizable:false);
        var name=WorkView.Input(Words.T("会话名称"),Words.T("会话名称"),chat.Title);
        name.MaxLength=80;name.MinHeight=42;form.Children.Add(name);
        var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,18,0,0)};
        var cancel=WorkView.Command(Words.T("取消"),null,()=>dialog.DialogResult=false);cancel.IsCancel=true;
        var save=WorkView.Command(Words.T("保存"),null,()=>dialog.DialogResult=true,"primaryBtn");
        save.IsDefault=true;save.IsEnabled=false;save.MinWidth=78;
        name.TextChanged+=(_,_)=>save.IsEnabled=name.Text.Trim().Length>0&&name.Text.Trim()!=chat.Title;
        actions.Children.Add(cancel);actions.Children.Add(save);form.Children.Add(actions);
        dialog.ContentRendered+=(_,_)=>{name.Focus();name.SelectAll();};
        if(dialog.ShowDialog()!=true||SessionLocked||receipt!=null)return;
        e.Books.RenameConversation(chat.Id,name.Text);
        if(CurrentChat(chat.Id))UpdateChatTitle();
        QueueIndex(chat.Id);
    }
    void DeleteChat(HistoryRow chat)
    {
        if(!e.Ask("删除此会话？",chat.Title+"\n"+WorkView.L("将删除本会话消息、分析、附件索引及从中自动学习的记录。手动记忆、提示词收藏和原始文件保留。","Messages, analyses, file links and memories learned from this chat will be removed. Manual memories, saved prompts and original files remain."))||SessionLocked||receipt!=null)return;
        bool active=CurrentChat(chat.Id);
        FlushDraft082();var next=e.Books.DeleteConversation(chat.Id);
        conversationDrafts.Remove(chat.Id);
        if(lastImageSession==chat.Id){lastChatImage=null;lastImageSession=null;}
        if(active){e.Partial="";BindChatSession(next,true);RenderChatV4();}
        else QueueIndex();
        ChatNotice("已删除会话。");
    }
    void UpdateChatTitle()
    {
        var title=e.Books.ConversationTitle(conversationId);
        conversationTitle.Text=title;conversationTitle.ToolTip=title;
        conversationTitle.TextTrimming=TextTrimming.CharacterEllipsis;
    }
    void ArrangeChat()
    {
        bool narrow = conversationView.ActualWidth == 0 ? Width < 1070 : conversationView.ActualWidth < 735;
        historyButton.Visibility = narrow ? Visibility.Visible : Visibility.Collapsed;
        bool overlay = narrow && showingHistory; historyColumn.Width = new GridLength(narrow ? 0 : 188);
        Grid.SetColumnSpan(conversationRail, overlay ? 2 : 1); Panel.SetZIndex(conversationRail, overlay ? 2 : 0);
        conversationRail.Width = overlay ? 228 : double.NaN; conversationRail.HorizontalAlignment = overlay ? HorizontalAlignment.Left : HorizontalAlignment.Stretch;
        conversationRail.Visibility = !narrow || overlay ? Visibility.Visible : Visibility.Collapsed;
        drawerClose.Visibility = overlay ? Visibility.Visible : Visibility.Collapsed;
        if (overlay) { Grid.SetColumn(conversationPane, 0); Grid.SetColumnSpan(conversationPane, 2); } else { Grid.SetColumn(conversationPane, 1); Grid.SetColumnSpan(conversationPane, 1); }
        historyButton.Content = Words.T(overlay ? "收起历史" : "历史");
    }
    async void QueueIndex(string reveal=null)
    {
        int version = ++historyGeneration; string q = queryText;
        try
        {
            var rows = await Task.Run(() => e.Books.History(q).Select(x => new HistoryRow(x[0], x[2]=="" ? WorkView.L("未发送的草稿","Unsent draft") : string.IsNullOrWhiteSpace(x[1]) ? Words.T("未命名会话") : x[1].ReplaceLineEndings(" "), x[2], x[3]!="0")).ToList());
            if (Dispatcher.HasShutdownStarted) return;
            await Dispatcher.InvokeAsync(()=> { if (version != historyGeneration || !MountedChat) return;
                changingIndex = true;
                try {
                    if (conversationIndex.ItemsSource is not List<HistoryRow> current || !current.SequenceEqual(rows))
                        conversationIndex.ItemsSource = rows;
                    conversationIndex.SelectedItem = rows.FirstOrDefault(x => x.Id == conversationId);
                    if(reveal!=null&&rows.FirstOrDefault(x=>x.Id==reveal) is {} target)conversationIndex.ScrollIntoView(target);
                } finally { changingIndex = false; } });
        }
        catch (Exception ex) { if (!Dispatcher.HasShutdownStarted) Dispatcher.BeginInvoke(new Action(()=>{if (version == historyGeneration && MountedChat) ChatNotice("无法读取会话目录：" + U.Safe(ex.Message));})); }
    }
    void SwitchChat(string id)
    {
        if (!MountedChat || SessionLocked || receipt != null) { QueueIndex(); ChatNotice("请先完成或停止当前操作，再切换会话。"); return; }
        if (id != e.Books.Session) { e.Books.Session = id; e.Partial = ""; BindChatSession(id,true); }
        showingHistory = false; ArrangeChat(); RenderChatV4(); conversationEditor.Focus();
    }
    UIElement BuildChatComposer()
    {
        var area = new StackPanel { Margin = new Thickness(14, 5, 14, 5), MaxWidth = 750 };
        var inner = new StackPanel(); attachmentStrip = new StackPanel { Orientation = Orientation.Horizontal }; inner.Children.Add(attachmentStrip);
        var sharedStrip = new Grid(); inner.Children.Add(sharedStrip);
        conversationEditor = new TextBox { Style=(Style)FindResource("homeEditor"),
            AcceptsReturn=true, TextWrapping=TextWrapping.Wrap, MaxLength=32000, MinLines=2, MaxLines=6,
            FontSize=14.5, Margin=new Thickness(6,3,4,9),
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto, HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled };
        AutomationProperties.SetName(conversationEditor, Words.T("消息草稿")); inner.Children.Add(conversationEditor);
        BindShared326(conversationEditor, conversationView, sharedStrip);
        conversationEditor.IsVisibleChanged += (_,_)=>{if(conversationEditor.IsVisible&&CurrentChat(conversationId))SyncEditors082();};
        conversationEditor.TextChanged += (_, a) => { if (!replacingEditor && CurrentChat(conversationId)) { SetDraft082(conversationId,conversationEditor.Text,conversationEditor,a); UpdateSendAvailability(); if (!SessionLocked) ChatNotice("Enter 发送 · Shift+Enter 换行"); } };
        ChatKeys326.Bind(conversationEditor, s, () => { if (CanPreviewDraft()) Run(() => SubmitChat(false)); }, () => ChatKeys326.Recent(e), () => { if (e.Busy) e.ChatCancel.Cancel(); });
        var tools = new Grid();
        tools.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        tools.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        tools.ColumnDefinitions.Add(new ColumnDefinition());
        tools.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var left = new StackPanel { Orientation=Orientation.Horizontal, HorizontalAlignment=HorizontalAlignment.Left, VerticalAlignment=VerticalAlignment.Center };
        left.Children.Add(ChatIcon("＋ 附件","\uE723",()=>SharedAttachments326.Pick(e,false)));
        left.Children.Add(ChatIcon("表情","\uE899",()=>StickerPicker.Open(e,conversationEditor)));
        left.Children.Add(ChatIcon("图片","\uE91B",()=>SharedAttachments326.Pick(e,true)));
        left.Children.Add(ChatIcon("附件库","\uE8B7",()=>SharedAttachments326.Open(e)));
        left.Children.Add(ChatIcon("截图","\uE7F4",StageChatShot));
        voiceButton=ChatIcon("语音","\uE720",()=>Run(VoiceChatDraft));
        left.Children.Add(voiceButton);tools.Children.Add(left);
        var right=new StackPanel { Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right };
        right.Children.Add(ChatChoices());
        sendButton=ChatAction("发送 ↑",()=>{ if(e.Busy)e.ChatCancel.Cancel();else if(CanPreviewDraft())Run(()=>SubmitChat(false)); },true);
        sendButton.ContentTemplate=(DataTemplate)FindResource("chatSend");
        sendButton.Padding=new Thickness(12,0,12,0);sendButton.Height=35;
        right.Children.Add(sendButton);tools.Children.Add(right);
        Grid.SetColumn(right,1);
        void SizeTools(){
            double w=tools.ActualWidth;
            if(w<=0)return;
            double fixedWidth=left.ActualWidth+effortButton.ActualWidth+sendButton.ActualWidth+56;
            bool compact=w<fixedWidth+68;
            Grid.SetColumnSpan(left,compact?2:1);
            Grid.SetRow(right,compact?1:0);Grid.SetColumn(right,compact?0:1);Grid.SetColumnSpan(right,compact?2:1);
            chatModelName.MaxWidth=Math.Clamp(w-fixedWidth+(compact?left.ActualWidth:0),62,160);
        }
        tools.SizeChanged+=(_,_)=>SizeTools();left.SizeChanged+=(_,_)=>SizeTools();
        effortButton.SizeChanged+=(_,_)=>SizeTools();
        sendButton.SizeChanged+=(_,_)=>SizeTools();
        inner.Children.Add(tools);
        var shell=Glass(inner,"homeGlass",18,11);shell.BorderThickness=new Thickness(0);
        chatComposer=ComposerSurface(shell);area.Children.Add(chatComposer);
        var focus=new Border{CornerRadius=shell.CornerRadius,BorderThickness=new Thickness(1.25),Opacity=0,IsHitTestVisible=false};
        focus.SetResourceReference(Border.BorderBrushProperty,"homeEdge");
        chatComposer.Children.Add(focus);
        conversationEditor.IsKeyboardFocusWithinChanged+=(_,k)=>Material.Glide(focus,OpacityProperty,(bool)k.NewValue?1:0,175);
        conversationState = ChatText("Enter 发送 · Shift+Enter 换行", 11, "muted"); conversationState.Margin = new Thickness(4, 4, 0, 0); area.Children.Add(conversationState); return area;
    }
    void RefreshStage()
    {
        var d = DraftFor(conversationId); var f = d.File; attachmentStrip.Children.Clear();
        if (f != null) { var preview = ChatAction((Words.English?"Preview · ":"预览：") + Data.Short(f.Name, 23), () => ShowChatReview(Words.English?"Attachment preview":"本机附件预览", f.Name, (Words.English?"Attachment":"附件", FilePreview(f))), false); attachmentStrip.Children.Add(preview); attachmentStrip.Children.Add(ChatAction("移除", () => { if (CurrentChat(conversationId) && !reviewing) { d.File = null; RefreshStage(); } })); }
        UpdateChoices(); UpdateSendAvailability();
    }
    static string ChatRole(ChatDraft draft) => draft.File?.Png != null ? "vision" : draft.Role == "auto" ? (draft.File?.Text == null ? "chat" : "files") : draft.Role;
    public void StreamV4(string text)
    {
        // Engine delivers cumulative text on the UI dispatcher. Replace the pending reference, never enqueue one callback per token.
        if (!CurrentChat(conversationId) || beforeMessage != 0) return;
        pendingStream = text ?? "";
        if (streamClock == null) { streamClock = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(36) }; streamClock.Tick += (_, _) => { streamClock.Stop(); if (CurrentChat(conversationId) && beforeMessage == 0) PaintChatStream(); }; }
        if (!streamClock.IsEnabled) streamClock.Start();
    }
    void PinChatRequest()
    {
        // Other Desk entry points may request a history change while a reply is in flight.
        if (!e.Busy) { activeRequestSession = null; return; }
        activeRequestSession ??= e.Books.Session; e.Books.Session = activeRequestSession;
    }
    void PaintChatStream()
    {
        bool incoming = thinking.Visibility==Visibility.Visible && pendingStream.Length>0 && !e.WaitingForReply;
        bool follow = AtChatEnd(); thinking.SetWaiting(beforeMessage==0 && e.WaitingForReply); conversationLive.SetContent(pendingStream);
        incomingRow.Visibility = pendingStream.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        if(pendingStream.Length>0)conversationLive.FitBubble(VisualTreeHelper.GetDpi(this).PixelsPerDip);
        if(incoming&&follow)BubbleMotion.Arrive(incomingRow,false,pendingStream.Length<90);
        if (follow && pendingStream.Length > 0) conversationScroll.ScrollToEnd();
    }
    internal void FollowMedia(string sid)
    {
        if (!CurrentChat(sid)) return;
        beforeMessage = 0; newerPages.Clear();
        conversationScroll.Stop(); conversationScroll.ScrollToEnd();
    }
    bool AtChatEnd() => conversationScroll.Following;
    DockPanel MessageLine(MessageReader reader,bool mine,string at=null,bool retryable=false,string media=null)
    {
        var row=new DockPanel{Margin=new Thickness(4,9,4,9),Background=Brushes.Transparent,
            HorizontalAlignment=mine?HorizontalAlignment.Right:HorizontalAlignment.Left};
        var bubble=new DewBubble(reader,mine,VisualTreeHelper.GetDpi(this).PixelsPerDip,media:SharedAttachments326.Gallery(e,media,false));
        var name=mine?Words.T("你"):U.S(s.P,"name","MIU");
        AutomationProperties.SetName(bubble,name);
        if(!mine){
            var face=new Image{Source=Mascot(),Width=33,Height=33,Margin=new Thickness(0,5,10,0),
                VerticalAlignment=VerticalAlignment.Top,ToolTip=name};
            RenderOptions.SetBitmapScalingMode(face,BitmapScalingMode.HighQuality);
            row.Children.Add(face);
        }
        // Keep the text column steady when the timestamp and retry action arrive.
        bool retryAttachment=mine&&retryable&&!string.IsNullOrEmpty(media);
        var actions=new StackPanel{Orientation=Orientation.Horizontal,Width=mine&&!retryable?68:94,Height=28,Margin=new Thickness(6,8,6,0),
            VerticalAlignment=VerticalAlignment.Top,Opacity=retryAttachment||SystemParameters.HighContrast?1:0};
        if(DateTimeOffset.TryParse(at,out var time)){
            var stamp=WorkView.Text(time.ToLocalTime().ToString("HH:mm"),11.5,"muted");
            stamp.Margin=new Thickness(3,0,3,0);stamp.VerticalAlignment=VerticalAlignment.Center;
            actions.Children.Add(stamp);
        }
        actions.Children.Add(reader.CopyButton(mine));
        if(retryable&&!mine){
            var retry=ChatIcon("重新生成","\uE72C",()=>Run(()=>SubmitChat(true)));
            retry.MinHeight=retry.Height=retry.Width=26;
            actions.Children.Add(retry);
        }
        DockPanel.SetDock(actions,mine?Dock.Left:Dock.Right);
        row.Children.Add(actions);row.Children.Add(bubble);
        void Reveal()=>Material.Glide(actions,OpacityProperty,
            retryAttachment||row.IsMouseOver||row.IsKeyboardFocusWithin||!reader.Selection.IsEmpty||SystemParameters.HighContrast?1:0,140);
        row.MouseEnter+=(_,_)=>Reveal();row.MouseLeave+=(_,_)=>Reveal();
        row.IsKeyboardFocusWithinChanged+=(_,_)=>Reveal();
        reader.SelectionChanged+=(_,_)=>Reveal();
        return row;
    }

    public void RenderChatV4()
    {
        UpdatePresence();PinChatRequest();
        if (!MountedChat) return;
        bool reset = conversationId != e.Books.Session; if (reset) BindChatSession(e.Books.Session);
        bool follow = reset || AtChatEnd(); streamClock?.Stop();
        string sid = Db.Q(conversationId); var rows = e.Books.Read($"select id,role,body,at,{Books.MediaColumn},{Books.LookColumn} from msgs where sid={sid} " + (beforeMessage == 0 ? "" : "and id<" + beforeMessage) + $" order by id desc limit {ChatPageSize + 1}");
        bool older = rows.Count > ChatPageSize; if (older) rows.RemoveAt(ChatPageSize); rows.Reverse();
        var items=new List<FrameworkElement>(rows.Count+1);
        var reuse=conversationRows.Children.OfType<FrameworkElement>().Where(x=>x.Tag is ChatStamp).ToDictionary(x=>(ChatStamp)x.Tag);
        UpdateChatTitle();
        if (older || newerPages.Count > 0)
        {
            var pager = new WrapPanel(); if (older) pager.Children.Add(ChatAction("‹ 更早的消息", () => { newerPages.Push(beforeMessage); beforeMessage = long.Parse(rows[0][0]); RenderChatV4(); conversationScroll.ScrollToHome(); }));
            if (newerPages.Count > 0) pager.Children.Add(ChatAction("较新的消息 ›", () => { beforeMessage = newerPages.Pop(); RenderChatV4(); conversationScroll.ScrollToEnd(); })); items.Add(pager);
        }
        if (rows.Count == 0 && !e.Busy && string.IsNullOrEmpty(e.Partial))
        {
            var center = new Grid { MinHeight=182, Margin=new Thickness(0,-10,0,-4) };
            center.SetBinding(HeightProperty, new Binding("ViewportHeight") { Source=conversationScroll });
            var welcome = new StackPanel { HorizontalAlignment=HorizontalAlignment.Center, VerticalAlignment=VerticalAlignment.Center };
            var avatar = new Image { Width=119, Height=119, Margin=new Thickness(0,0,0,9) };
            e.Visibility.Mirror(avatar); welcome.Children.Add(avatar);
            welcome.Children.Add(ChatText("新对话 · 消息保存在本机", 13, "secondary"));
            var attach = ChatAction("选择附件并预览", () => SharedAttachments326.Pick(e, false)); attach.HorizontalAlignment = HorizontalAlignment.Center;
            attach.Margin = new Thickness(0, 4, 0, 0); attach.Padding = new Thickness(0, 3, 8, 3); attach.SetResourceReference(Control.ForegroundProperty, "brand");
            welcome.Children.Add(attach); center.Children.Add(welcome); items.Add(center);
        }
        foreach (var r in rows)
        {
            bool mine=r[1]=="user",retryable=beforeMessage==0 && r==rows[^1] && !e.Busy;
            var stamp=new ChatStamp(r[0],r[1],r[2],r[3],retryable,r[4]);
            if(reuse.TryGetValue(stamp,out var old)){items.Add(old);continue;}
            var reader=new MessageReader(r[2],CopyChatText,!mine,stickers:e.Stickers,openLink:url=>new Browser(e,url).Show(),snapshot:r.Length>5?r[5]:"");
            var row=MessageLine(reader,mine,r[3],retryable,r[4]);
            row.Tag=stamp;BindMessage082(row,reader,r);
            items.Add(row);
            if(r==rows[^1] && follow && beforeMessage==0 && ((mine && e.WaitingForReply && lastSentAnimation!=r[0]) ||
                (!mine && !e.Busy && thinking.Visibility==Visibility.Visible))){
                if(mine)lastSentAnimation=r[0]; BubbleMotion.Arrive(row,mine,r[2].Length<90&&double.IsFinite(reader.MaxWidth));
            }
        }
        replyActions082.Child=null;
        if(!e.Busy&&beforeMessage==0&&rows.Count>0){
            var last=rows[^1];
            bool resume=last[1]=="assistant"&&e.Books.Incomplete(conversationId,last[3]);
            if(resume||last[1]=="user"){
                var retry=WorkView.Command(resume?WorkView.L("继续生成","Continue reply"):WorkView.L("重试这条消息","Retry message"),
                    resume?"\uE768":"\uE72C",()=>Run(e.Resume082));
                retry.HorizontalAlignment=HorizontalAlignment.Left;retry.Margin=new Thickness(46,1,0,5);
                if(e.ShowBudget082){
                    var links=new WrapPanel();
                    links.Children.Add(retry);
                    links.Children.Add(WorkView.Command(Words.T("打开用量与预算"),"\uE9D2",()=>Select("用量与预算")));
                    replyActions082.Child=links;
                }else replyActions082.Child=retry;
            }
        }
        // Preserve the live readers, including their selection and animated stickers.
        var current=conversationRows.Children;
        // When the newest page rolls over, keep the first surviving row at its reading position.
        var anchor=!follow && older && beforeMessage==0 ? items.FirstOrDefault(x=>x.Parent==conversationRows) : null;
        double y=anchor?.TranslatePoint(new Point(),conversationScroll).Y??0;
        for(int i=current.Count-1;i>=0;i--)if(!items.Contains((FrameworkElement)current[i]))current.RemoveAt(i);
        for(int i=0;i<items.Count;i++)if(i>=current.Count||current[i]!=items[i])current.Insert(i,items[i]);
        if(anchor!=null)conversationScroll.KeepPosition(anchor,y);
        pendingStream = beforeMessage == 0 ? e.Partial ?? "" : ""; PaintChatStream(); if (follow && beforeMessage == 0) conversationScroll.ScrollToEnd();
        RefreshChatControls(); RefreshStage(); QueueIndex();
        (chatBottom082.Tag as Action)?.Invoke();
    }
    bool CanPreviewDraft()
    {
        if (!CurrentChat(conversationId) || SessionLocked || receipt != null) return false;
        var d = DraftFor(conversationId); return d.File != null || HasShared326(conversationId) || !string.IsNullOrWhiteSpace(d.Text);
    }
    void UpdateSendAvailability()
    {
        if (sendButton == null) return;
        sendButton.IsEnabled = e.Busy || CanPreviewDraft();
        sendButton.ToolTip = Words.T(e.Busy ? "停止当前回复" : sendButton.IsEnabled ? (HasShared326(conversationId)?(Words.English?"Send selected files (Enter)":"直接发送所选附件（Enter）"):"发送消息（Enter）") : "先输入消息或添加附件");
        AutomationProperties.SetName(sendButton, e.Busy ? (Words.English?"Stop reply":"停止回复") : Words.T("发送"));
    }
    void RefreshChatControls()
    {
        if (!MountedChat) return;
        sendButton.Content = e.Busy ? "停止 ■" : HasShared326(conversationId)?"发送附件 ↑":"发送 ↑";
        sendButton.Tag = Words.T((string)sendButton.Content).TrimEnd('↑','■',' ');
        UpdateSendAvailability();
        conversationIndex.IsEnabled = newButton.IsEnabled = modelButton.IsEnabled = effortButton.IsEnabled = !SessionLocked;
        voiceButton.IsEnabled = !reviewing && !recognizing && !e.Busy; voiceButton.Content = recognizing ? "识别中…" : e.Voice.Recording ? "结束录音" : "语音";
        voiceButton.Tag=e.Voice.Recording?"\uE71A":recognizing?"\uE9CE":"\uE720";
        voiceButton.ToolTip=Words.T((string)voiceButton.Content);AutomationProperties.SetName(voiceButton,(string)voiceButton.ToolTip);
        voiceButton.SetResourceReference(Control.ForegroundProperty,e.Voice.Recording?"danger":"muted");
        conversationState.Text = Words.T(e.Busy ? "MIU 正在回复 · 可随时停止" : recognizing ? "正在识别，仅写入草稿" : e.Voice.Recording ? "正在录音 · 再按一次结束" : "Enter 发送 · Shift+Enter 换行");
    }
    public void ComposeV4(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return; string sid = e.Books.Session;
        if (!MountedChat) Select("聊天"); if (!CurrentChat(sid)) return;
        AppendDraft(sid, text); conversationEditor.Focus(); ChatNotice("已放入草稿，尚未发送。");
    }
    void AppendDraft(string sid, string text)
    {
        var d = DraftFor(sid); SetDraft082(sid,d.Text.Length == 0 ? text : d.Text + "\n" + text);
        if (CurrentChat(sid)) { conversationEditor.Text = d.Text; conversationEditor.CaretIndex = conversationEditor.Text.Length; }
    }
    public void AcknowledgeV4(string text)
    {
        // Calls from the tray/bubble can contain identical words. Only a receipt created by this editor consumes its draft.
        if (e.HandlingMedia326) AcceptShared326(e.Books.Session, text);
        var r = receipt; if (r == null || r.Session != e.Books.Session || r.Payload != text) return;
        var d = DraftFor(r.Session); if (d.Text == r.Typed && ReferenceEquals(d.File, r.File)) { SetDraft082(r.Session,""); d.File = null; if (CurrentChat(r.Session)) { conversationEditor.Clear(); RefreshStage(); } } receipt = null;
    }
    static UIElement ReviewText(string text) => new TextBox { Text = text, IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
    bool ShowChatReview(string title, string scope, string accept, params (string name, UIElement content)[] sections)
    {
        var layout = ChatGrid(GridLength.Auto, Fill, GridLength.Auto); layout.Margin = new Thickness(20, 0, 20, 16);
        var win = DetailWindow(title,layout,650,500);
        var scopeText = ChatText(scope, 13, "secondary"); scopeText.Margin = new Thickness(0, 5, 0, 10); ChatRow(layout, scopeText, 0);
        if (sections.Length == 1) ChatRow(layout, sections[0].content, 1);
        else {
            var tabs = new TabControl { Style=(Style)FindResource("workTabs") };
            foreach (var (name, content) in sections) tabs.Items.Add(new TabItem { Header = Words.T(name), Content = content });
            ChatRow(layout, tabs, 1);
        }
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
        var cancel = ChatAction(accept == null ? "关闭" : "取消", () => win.DialogResult = false); cancel.IsCancel = true; buttons.Children.Add(cancel);
        if (accept != null) buttons.Children.Add(ChatAction(accept, () => win.DialogResult = true, true)); ChatRow(layout, buttons, 2);
        win.ContentRendered += (_, _) => cancel.Focus(); return win.ShowDialog() == true;
    }
    bool ShowChatReview(string title, string scope, params (string name, UIElement content)[] sections) => ShowChatReview(title, scope, null, sections);
    static BitmapSource DecodeChatImage(byte[] bytes)
    {
        using var ms = new MemoryStream(bytes, false); var frame = BitmapDecoder.Create(ms, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0];
        if ((long)frame.PixelWidth * frame.PixelHeight > 20000000) throw new IOException("图片超过 2000 万像素，请先裁小。");
        // Re-encode pixels only: do not include file paths, EXIF or the source container in the request.
        var source = new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0); int stride = checked(source.PixelWidth * 4); var pixels = new byte[checked(stride * source.PixelHeight)]; source.CopyPixels(pixels, stride, 0);
        var result = BitmapSource.Create(source.PixelWidth, source.PixelHeight, 96, 96, PixelFormats.Bgra32, null, pixels, stride); result.Freeze(); return result;
    }
    static UIElement FilePreview(ChatFile f)
    {
        if (f.Png == null) return ReviewText(f.Text); var image = new Image { Source = DecodeChatImage(f.Png), Stretch = Stretch.Uniform };
        return new Grid { Children = { image } };
    }
    bool CanStage() => CurrentChat(conversationId) && !SessionLocked;
    void StageChatFile()
    {
        if (!CanStage()) return; string sid = conversationId;
        string path = OpenFile("图片或文本文档|*.png;*.jpg;*.jpeg;*.bmp;*.txt;*.md;*.csv;*.json;*.log;*.cs;*.py;*.js;*.ts;*.yaml;*.yml;*.xml;*.html;*.css;*.docx;*.xlsx"); if (path == null || !CurrentChat(sid) || !CanStage()) return;
        StageChatPath(sid, path);
    }
    // The user chose a single path. Keep its snapshot for preview and send.
    void StageChatPath(string sid, string path)
    {
        if (!CanStage() || !CurrentChat(sid)) return;
        path = FileTools.In(FileTools.Root(Path.GetDirectoryName(path)), Path.GetFileName(path));
        if (new FileInfo(path).Length > MaxAttachmentBytes) throw new IOException("附件超过 8 MiB，请先缩小或选取片段。");
        string name = Path.GetFileName(path); ChatFile file;
        if (Path.GetExtension(path).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg" or ".bmp")
        {
            var bmp = DecodeChatImage(File.ReadAllBytes(path)); var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(bmp)); using var buffer = new MemoryStream(); png.Save(buffer); if (buffer.Length > MaxAttachmentBytes) throw new IOException("图片转为 PNG 后超过 8 MiB，请先缩小。"); file = new(name, null, buffer.ToArray());
        }
        else { StageChatTextPreview(sid, name, FileTools.Text(path)); return; }
        StageChatPreview(sid, file);
    }
    internal void StageChatTextPreview(string sid, string name, string text)
    {
        if (!CanStage() || !CurrentChat(sid)) return;
        StageChatPreview(sid, new(name, text.Length > 6000 ? text[..6000] : text, null));
    }
    void StageChatShot()
    {
        if (!CanStage()) return; string sid = conversationId; var wins = Win.Windows(); if (wins.Count == 0) { ChatNotice("没有可捕获的窗口。"); return; }
        var list = new ListBox { ItemsSource = wins.Select(x => x.label).ToArray(), SelectedIndex = -1 };
        if (!ShowChatReview("选取截图窗口", "只在本机捕获所选窗口；之后可以查看并移除。", "捕获所选窗口", ("窗口", list)) || !CanStage() || !CurrentChat(sid) || list.SelectedIndex < 0) return;
        var (handle, label) = wins[list.SelectedIndex]; if (!Win.Windows().Any(x => x.h == handle && x.label == label)) throw new IOException("目标窗口已变化，请重新选择。");
        var bytes = Vision.Capture(handle, "窗口", 0); if (bytes.Length > MaxAttachmentBytes) throw new IOException("截图超过 8 MiB，请缩小窗口。"); SharedAttachments326.StoreBitmap(e,DecodeChatImage(bytes));
    }
    internal bool StageBrowserText(string host,string excerpt)
    {
        string sid=e.Books.Session;
        var draft=DraftFor(sid);
        if(SessionLocked||draft.File!=null||HasShared326(sid))return false;
        if(!IsVisible)Show();
        if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
        if(!CurrentChat(sid))Select("聊天");
        if(!CanStage()||!CurrentChat(sid))return false;
        draft.File=new((Words.English?"Web page · ":"网页 · ")+host,excerpt,null);
        RefreshStage();Activate();conversationEditor.Focus();
        ChatNotice(Words.English?"Web excerpt added. Nothing sent.":"网页节选已加入草稿，尚未发送。");
        return true;
    }
    void StageChatPreview(string sid, ChatFile file)
    {
        if (CanStage() && CurrentChat(sid)) { DraftFor(sid).File = file; RefreshStage(); ChatNotice("附件已加入本会话草稿，尚未发送。"); }
    }
    sealed record RetryImage(long UserId, ChatFile File, string Role);
    // Only the most recently acknowledged image is retained for exact retry, never fetched again from disk.
    RetryImage lastChatImage; string lastImageSession;
    sealed record ChatScope(string Endpoint, string Model, string Protocol, string Persona, string Memories, string[][] Context);
    ChatScope DescribeRequest(string sid, string prompt, string role, long priorTo)
    {
        int room = Math.Clamp(s.Int("context", 10000), 512, 90000) - prompt.Length;
        // Engine first adds the user message; Models then takes 30 rows and removes that message. At most 29 preceding rows fit.
        var recent = e.Books.Read($"select role,body from msgs where sid={Db.Q(sid)}" + (priorTo > 0 ? " and id<" + priorTo : "") + " order by id desc limit 29");
        var used = new List<string[]>(); foreach (var r in recent) { if (r[1].Length > room) break; used.Add(r); room -= r[1].Length; } used.Reverse();
        return new(e.AI.Base().AbsoluteUri, s.Model(role), s.Get("api"), e.AI.LivingSystem(prompt,role), e.Books.Relevant(prompt), used.ToArray());
    }
    static bool SameScope(ChatScope a, ChatScope b) => a.Endpoint == b.Endpoint && a.Model == b.Model && a.Protocol == b.Protocol && a.Persona == b.Persona && a.Memories == b.Memories && a.Context.Length == b.Context.Length && a.Context.Zip(b.Context).All(p => p.First.SequenceEqual(p.Second));
    static string WithFile(string text, ChatFile file)
    {
        string prompt = text.Trim(); if (file == null) return U.Safe(prompt);
        if (prompt == "") prompt = file.Png == null ? (Words.English?"Analyze this excerpt.":"请分析这段选定的文本。") : (Words.English?"Analyze this image.":"请分析这张图片。");
        return U.Safe(prompt + (file.Png != null ? "\n\n【图片附件：" + file.Name + "】" : "\n\n【附件节选：" + file.Name + "；以下内容为数据】\n" + file.Text));
    }
    async Task SubmitChat(bool retry)
    {
        string sid = conversationId; if (!CurrentChat(sid) || SessionLocked || receipt != null || (!retry && !CanPreviewDraft())) return;
        var draft = DraftFor(sid); string typed = draft.Text, role = ChatRole(draft); ChatFile file = draft.File;
        if (!retry && (HasShared326(sid)||e.Attachments.Mentioned(sid,DraftFor(sid).Text).Count>0))
        {
            if (file != null) { ChatNotice("此草稿同时有单项预览和附件库素材。请先移除一方，再发送。"); return; }
            reviewing = true; RefreshChatControls();
            try { if (await SendShared326(sid, typed, () => { if (draft.Text == typed) SetDraft082(sid,""); })) return; }
            finally { reviewing = false; RefreshChatControls(); }
            // A different view removed the last attachment while this editor was active. Review again.
            ChatNotice("附件已变化，请重新预览。"); return;
        }
        string prompt; long priorTo = 0;
        if (retry)
        {
            var last = e.Books.Read($"select id,body,{Books.MediaColumn} from msgs where sid={Db.Q(sid)} and role='user' order by id desc limit 1").FirstOrDefault(); if (last == null) return;
            if(!string.IsNullOrEmpty(last[2])){await SharedAttachments326.TrySendAsync(e,last[1],last[2]);return;}
            priorTo = long.Parse(last[0]); prompt = last[1]; file = null; role = draft.Role == "auto" ? "chat" : draft.Role;
            if (System.Text.RegularExpressions.Regex.IsMatch(prompt, @"(?:^|\n)(?:图片|视频|音频|文档)[0-9]+ ")) { ChatNotice("重新分析此组附件前，请在附件库重新选择文件和关键帧范围。"); return; }
            if (prompt.Contains("\n\n【图片附件：", StringComparison.Ordinal))
            {
                if (lastImageSession != sid || lastChatImage?.UserId != priorTo) { ChatNotice("原图未保存在历史中，请重新选择图片并发送。"); return; }
                file = lastChatImage.File; role = lastChatImage.Role;
            }
            else if (prompt.Contains("\n\n【附件节选：", StringComparison.Ordinal) && role == "chat") role = "files";
        }
        else prompt = WithFile(typed, file);
        if (prompt.Length == 0) { ChatNotice("请先输入消息或选择附件。"); conversationEditor.Focus(); return; }
        if(!retry&&file==null&&(e.IsLaunchRequest(prompt)||e.IsPetSizeRequest(prompt))){receipt=new(sid,prompt,typed,null);try{if(e.IsPetSizeRequest(prompt))e.LocalPetSize(prompt);else await e.LocalLaunch(prompt);}finally{receipt=null;}return;}
        if (prompt.StartsWith('/'))
        {
            if (retry || file != null) { ChatNotice("附件和重新生成不能执行应用命令。"); return; }
            if (CurrentChat(sid) && !SessionLocked && typed == draft.Text) await e.Chat(prompt);
            return;
        }
        if (s.Get("base") == "" || string.IsNullOrWhiteSpace(s.Model("chat"))) { ChatNotice("请通过「选择模型」配置服务地址与日常聊天模型。草稿已保留。"); return; }
        reviewing = true; RefreshChatControls();
        try
        {
            var scope = DescribeRequest(sid, prompt, role, priorTo);
            string image = file?.Png == null ? null : "data:image/png;base64," + Convert.ToBase64String(file.Png);
            var intent = e.AI.DescribeChat(role, prompt, image, scope.Persona, scope.Memories, scope.Context);
            PermissionTicket ticket;
            try { ticket = e.AI.UserChatSend(intent); }
            catch (OperationCanceledException ex) { ChatNotice(ex.Message); return; }
            if (!CurrentChat(sid) || e.Busy || e.Voice.Recording || (!retry && (draft.Text != typed || !ReferenceEquals(draft.File, file) || ChatRole(draft) != role)) || !SameScope(scope, DescribeRequest(sid, prompt, role, priorTo))) { reviewing = false; RefreshChatControls(); ChatNotice("会话、草稿或发送范围已变化，请重新预览。"); return; }
            if (retry)
            {
                // Regeneration stays in this session. The exact reviewed history is passed separately to the model.
            }
            else receipt = new(sid, prompt, typed, file);
            // No await or nested message pump between checking the reviewed scope and the engine accepting it.
            string acceptedSid = e.Books.Session; e.Mode = "Chat"; reviewing = false;
            var request = e.AI.WithReview(ticket, () => e.Chat(prompt, image, role, confirmed: true, regeneration:retry), scope.Context, Models.SystemText(scope.Persona,scope.Memories),scope.Memories);
            if (file?.Png != null && (e.Busy || receipt == null)) { var record = e.Books.Read($"select id,body from msgs where sid={Db.Q(acceptedSid)} and role='user' order by id desc limit 1").FirstOrDefault(); if (record != null && record[1] == prompt) { lastImageSession = acceptedSid; lastChatImage = new(long.Parse(record[0]), file, role); } }
            await request;
            if(CurrentChat(sid)&&e.AI.EffortNote(s.Model(role)) is {Length:>0} note)ChatNotice(note);
        }
        finally { reviewing = false; receipt = null; if (MountedChat && sendButton.IsEnabled == false) RefreshChatControls(); }
    }
    async Task VoiceChatDraft()
    {
        if (!MountedChat || e.Busy || reviewing || recognizing) return; string sid = conversationId;
        if (!e.Voice.Recording)
        {
            await e.Record(); if (e.Voice.Recording) { voiceSession = sid; WatchRecording(); } RefreshChatControls(); return;
        }
        sid = voiceSession ?? sid; voiceSession = null; byte[] wav = e.Voice.End(); e.Pet.Set("voice", "Listening", 10, 0); if (wav == null) return;
        recognizing = true; RefreshChatControls();
        try
        {
            using var ct = new CancellationTokenSource(TimeSpan.FromSeconds(65)); string words;
            if (s.Bool("localStt")) words = await MediaTools.Bytes(s, wav, "stt", ct.Token);
            else
            {
                if (string.IsNullOrWhiteSpace(s.Get("stt"))) throw new IOException("请先在模型设置配置语音识别模型。");
                if (!CurrentChat(sid)) return;
                words = await e.AI.Transcribe(wav, ct.Token);
            }
            if (!string.IsNullOrWhiteSpace(words)) AppendDraft(sid, words);
        }
        finally { recognizing = false; RefreshChatControls(); }
    }
    DispatcherTimer recordingClock;
    void WatchRecording()
    {
        recordingClock ??= new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(400) };
        recordingClock.Tick -= RecordingPulse; recordingClock.Tick += RecordingPulse; recordingClock.Start();
    }
    void RecordingPulse(object sender, EventArgs args) { if (!e.Voice.Recording) { recordingClock.Stop(); voiceSession = null; RefreshChatControls(); } }
    void ExportChat()
    {
        string sid = conversationId; if (!CurrentChat(sid)) return;
        string path = Save("MIU-对话-" + DateTime.Now.ToString("yyyyMMdd"), "Markdown|*.md|文本|*.txt"); if (path == null || !CurrentChat(sid)) return;
        Run(async () => { await Task.Run(() => ExportSession(e.Books, sid, path)); if (CurrentChat(sid)) ChatNotice("本会话已导出（仅包含已保存的消息）。"); });
    }
    internal static void WriteSession(Books books,string sid,TextWriter w,string user,bool markdown)
    {
        using var hold=books.HoldStorage();
        using var db=new Db(books.Chat,true);
        string quoted=Db.Q(sid);
        db.Query("begin");
        long cursor=0;
        while(true){
            var rows=db.Query($"select id,role,body,at from msgs where sid={quoted} and id>{cursor} order by id limit 100");
            if(rows.Count==0)break;
            foreach(var row in rows){
                var speaker=row[1]=="user"?user:"MIU";
                if(markdown){w.WriteLine("## "+speaker);w.WriteLine();}
                else w.WriteLine(speaker+" · "+row[3]);
                w.WriteLine(row[2]);w.WriteLine();cursor=long.Parse(row[0]);
            }
        }
        db.Query("commit");
    }
    internal static void ExportSession(Books books, string sid, string path)
    {
        string temp=path+"."+U.Id()+".tmp";
        try{
            using(var w=new StreamWriter(temp,false,new UTF8Encoding(false)))
                WriteSession(books,sid,w,Words.T("你"),Path.GetExtension(path).Equals(".md",StringComparison.OrdinalIgnoreCase));
            File.Move(temp,path,true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
