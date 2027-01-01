using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using static Miu.WorkView;

namespace Miu;

sealed partial class Desk
{
    Func<bool> canLeaveMemory082;
    Border toast082;
    DispatcherTimer toastTime082;
    void CloseNotice082()
    {
        toastTime082?.Stop();
        if(toast082?.Parent is Panel parent)parent.Children.Remove(toast082);
        toast082=null;toastTime082=null;
    }
    internal void Notice082(string message, Action undo=null, Grid host=null,Action view=null)
    {
        host??=MountedChat?conversationPane:glassScene;
        CloseNotice082();
        var content=new StackPanel{Orientation=Orientation.Horizontal};
        content.Children.Add(WorkView.Icon(undo!=null?"\uE73E":"\uE946",15,"brand"));
        var text=Text(message,13,"ink",true);text.MaxWidth=Math.Max(135,Math.Min(430,host.ActualWidth-140));
        text.Margin=new Thickness(9,0,8,0);text.VerticalAlignment=VerticalAlignment.Center;
        AutomationProperties.SetLiveSetting(text,AutomationLiveSetting.Polite);
        content.Children.Add(text);
        if(view!=null){
            var see=Command(L("查看","View"),"",()=>{CloseNotice082();view();});
            see.Padding=new Thickness(5,3,5,3);content.Children.Add(see);
            text.MaxWidth=Math.Max(82,Math.Min(392,host.ActualWidth-180));
        }
        if(undo!=null)content.Children.Add(Command(L("撤销","Undo"),"\uE7A7",()=>{
            CloseNotice082();try{undo();}catch(Exception ex){Notice082(ex.Message,null,host);}
        }));
        toast082=Pane(content,0,"menu",16);
        toast082.Padding=new Thickness(15,undo==null?12:4,undo==null?8:4,undo==null?12:4);
        toast082.VerticalAlignment=VerticalAlignment.Bottom;toast082.HorizontalAlignment=HorizontalAlignment.Center;
        toast082.Margin=new Thickness(0,0,0,host==glassScene?46:12);
        if(host!=glassScene)Grid.SetRow(toast082,1);else Grid.SetRowSpan(toast082,Math.Max(1,host.RowDefinitions.Count)); Grid.SetColumnSpan(toast082,Math.Max(1,host.ColumnDefinitions.Count));
        Panel.SetZIndex(toast082,90);host.Children.Add(toast082);Flash(toast082);
        toastTime082=new DispatcherTimer{Interval=TimeSpan.FromSeconds(undo==null?3:6)};
        toastTime082.Tick+=(_,_)=>CloseNotice082();toastTime082.Start();
    }

    internal void Remember082(string message,Grid host=null)
    {
        try {
            var id=e.Books.SaveMemory(message,source:"chat");
            if(id==null){Notice082(L("这句话已经记住了。","I already remember this."),null,host);return;}
            Notice082(L("我记住啦","I'll remember that"),()=>{
                e.Books.ForgetMemory(id.Value,message.Trim());
                Notice082(L("已撤销","Undone"),null,host);
            },host);
        }catch(Exception ex){Notice082(ex.Message,null,host);}
    }

    void MemoryPage082()=>MemoryRecords091(false);
    void MemoryRecords091(bool adding)
    {
        var grid=ChatGrid(GridLength.Auto,Fill,GridLength.Auto);
        grid.MinHeight=223;
        grid.SetBinding(HeightProperty,new System.Windows.Data.Binding("ViewportHeight"){Source=scroll});
        grid.ColumnDefinitions.Add(new(){Width=new GridLength(1.18,GridUnitType.Star)});
        grid.ColumnDefinitions.Add(new(){MinWidth=228});
        scroll.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
        scroll.Content=grid;

        var top=new DockPanel{Margin=new Thickness(0,0,0,14)};
        Grid.SetColumnSpan(top,2);grid.Children.Add(top);
        var title=Text("",17);title.VerticalAlignment=VerticalAlignment.Center;
        var article=Command(L("返回记忆摘要","Back to summary"),"\uE72B",null,"auxBtn",true);
        DockPanel.SetDock(article,Dock.Left);top.Children.Add(article);
        var filter=new ComboBox{ItemsSource=new[]{L("全部记忆","All memories"),L("已置顶","Pinned"),L("已锁定","Locked")},SelectedIndex=0,Width=Words.English?151:115,Height=38,Margin=new Thickness(0,0,8,0)};
        AutomationProperties.SetName(filter,L("筛选记忆","Filter memories"));
        var search=Input(L("搜索记忆","Search memories"),L("搜索记忆","Search memories"));
        search.Margin=new Thickness(14,0,10,0);search.SetResourceReference(StyleProperty,"search082");
        var add=Command(L("添加记忆","Add memory"),"\uE710",null,"primaryBtn");
        DockPanel.SetDock(add,Dock.Right);top.Children.Add(add);
        var import=Command(L("从 AI 导入","Import from AI"),"\uE8B5",null);
        add.Height=import.Height=search.Height=38;
        import.Margin=new Thickness(0,0,6,0);DockPanel.SetDock(import,Dock.Right);top.Children.Add(import);
        DockPanel.SetDock(filter,Dock.Right);top.Children.Add(filter);
        DockPanel.SetDock(title,Dock.Left);top.Children.Add(title);top.Children.Add(search);
        string summary="";
        void Title(){
            bool compact=grid.ActualWidth<(Words.English?722:552)||grid.ActualWidth<840&&summary.Contains('/');
            title.Text=compact?summary+(summary.Contains('/')?"":L(" 条"," saved")):L("长期记忆","Memories")+"  "+summary;
        }

        var sheet=new Grid();
        var list=new ListBox{Background=Brushes.Transparent,BorderThickness=new Thickness(0),ItemTemplate=(DataTemplate)FindResource("memoryRow082")};
        AutomationProperties.SetName(list,L("长期记忆","Long-term memories"));
        ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
        ScrollViewer.SetVerticalScrollBarVisibility(list,ScrollBarVisibility.Auto);
        VirtualizingPanel.SetVirtualizationMode(list,VirtualizationMode.Recycling);
        VirtualizingPanel.SetScrollUnit(list,ScrollUnit.Pixel);
        sheet.Children.Add(list);
        var empty=new StackPanel{VerticalAlignment=VerticalAlignment.Center, Margin=new Thickness(19)};
        var mascot=new Image{Source=Mascot(),Height=86,Margin=new Thickness(0,0,0,8)};
        empty.Children.Add(mascot);
        var blank=Text("",16,"ink",true);blank.TextAlignment=TextAlignment.Center;empty.Children.Add(blank);
        var tip=Text("",13,"muted",true);tip.Margin=new Thickness(0,8,0,0);tip.TextAlignment=TextAlignment.Center;empty.Children.Add(tip);
        sheet.Children.Add(empty);
        var library=Pane(sheet,7,"homeGlass",17);ChatRow(grid,library,1);

        var details=ChatGrid(GridLength.Auto,GridLength.Auto,Fill,GridLength.Auto);
        var heading=new DockPanel();ChatRow(details,heading,0);
        var count=Text("",12,"muted");count.VerticalAlignment=VerticalAlignment.Center;
        DockPanel.SetDock(count,Dock.Right);heading.Children.Add(count);
        var back=Command(L("返回列表","Back to list"),"\uE72B",null,"auxBtn",true);
        heading.Children.Add(back);
        var caption=Text("",17);caption.VerticalAlignment=VerticalAlignment.Center;heading.Children.Add(caption);
        var meta=Text("",12,"muted",true);meta.Margin=new Thickness(0,5,0,14);ChatRow(details,meta,1);
        var editor=new TextBox{AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,Padding=new Thickness(8),
            VerticalContentAlignment=VerticalAlignment.Top,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            MinHeight=68,Tag=L("例如，我喜欢浅蓝色。","I like light blue.")};
        AutomationProperties.SetName(editor,L("记忆内容","Memory text"));ChatRow(details,editor,2);
        var actions=new DockPanel{Margin=new Thickness(0,8,0,0),LastChildFill=false};ChatRow(details,actions,3);
        var row=new StackPanel{Orientation=Orientation.Horizontal};
        actions.Children.Add(row);
        var save=Command(L("保存记忆","Save memory"),"\uE73E",null,"primaryBtn");
        var remove=Command(L("删除","Delete"),"\uE74D",null,"dangerBtn",true);
        DockPanel.SetDock(save,Dock.Right);actions.Children.Add(save);
        DockPanel.SetDock(remove,Dock.Left);actions.Children.Add(remove);
        var detailPane=Pane(details,17,"homeGlass",17);
        detailPane.Margin=new Thickness(14,0,0,0);Grid.SetColumn(detailPane,1);ChatRow(grid,detailPane,1);
        var bottom=new WrapPanel{Margin=new Thickness(0,11,0,0),VerticalAlignment=VerticalAlignment.Center};
        Grid.SetColumnSpan(bottom,2);ChatRow(grid,bottom,2);
        var auto=new CheckBox{Content=L("自动保存以「记住：」开头的消息","Save messages starting with “Remember:”"),IsChecked=s.Bool("autoMemory"),
            Margin=new Thickness(3,0,12,0),VerticalAlignment=VerticalAlignment.Center};
        auto.SetResourceReference(ForegroundProperty,"secondary");
        auto.Click+=(_,_)=>{try{s.S["autoMemory"]=auto.IsChecked==true;s.Save();}catch(Exception ex){Error(ex);}};
        var learn=LearningToggle091();bottom.Children.Add(learn);
        bottom.Children.Add(auto);
        var history=Command(L("变更记录","Changes"),"\uE81C",null);
        var options=Command(L("学习与隐私","Learning & privacy"),"\uE72E",null);
        bottom.Children.Add(history);bottom.Children.Add(options);
        var backup=Command(L("备份与换机","Backup & transfer"),"\uE895",()=>Select("迁移"));
        bottom.Children.Add(backup);
        var clear=Command(L("清空未锁定记忆","Clear unlocked"),"\uE74D",null);
        bottom.Children.Add(clear);

        MemoryItem current=null;
        bool refreshing=false,editing=false;
        string autoLabel=(string)auto.Content;
        auto.ToolTip=autoLabel;AutomationProperties.SetName(auto,autoLabel);
        void Fit(){
            double width=grid.ActualWidth;
            bool narrow=width<(Words.English?705:555),shortPage=grid.ActualHeight<350;
            bool compact=narrow||shortPage;
            bool single=width<520;
            grid.ColumnDefinitions[0].Width=single&&editing?new GridLength(0):new GridLength(narrow?.78:1.18,GridUnitType.Star);
            grid.ColumnDefinitions[1].MinWidth=single?0:228;
            grid.ColumnDefinitions[1].Width=single&&!editing?new GridLength(0):Fill;
            library.Visibility=single&&editing?Visibility.Collapsed:Visibility.Visible;
            detailPane.Visibility=single&&!editing?Visibility.Collapsed:Visibility.Visible;
            back.Visibility=single?Visibility.Visible:Visibility.Collapsed;
            top.Margin=compact?new Thickness(1,2,1,7):new Thickness(1,13,8,14);
            Title();
            title.FontSize=narrow?13:17;
            search.Margin=new Thickness(narrow?8:14,0,8,0);
            search.Tag=narrow?L("搜索","Search"):L("搜索记忆","Search memories");
            filter.Width=Words.English?(narrow?130:151):108;
            IconOnly(import,narrow);
            IconOnly(add,width<(Words.English?545:455));
            bottom.Margin=new Thickness(0,shortPage?5:11,0,shortPage?1:6);
            auto.Content=narrow?L("自动保存「记住：」","Auto-save “Remember:”"):autoLabel;
            IconOnly(backup,width<(Words.English?1160:940));
            IconOnly(clear,width<(Words.English?1200:1010));
            IconOnly(options,width<(Words.English?990:835));
            IconOnly(history,width<(Words.English?886:685));
            learn.Content=width<(Words.English?870:690)?L("日常学习","Learn from chat"):L("从日常聊天学习","Learn from daily chats");
            auto.Visibility=width<(Words.English?625:548)||shortPage&&width<770?Visibility.Collapsed:Visibility.Visible;
            mascot.Height=shortPage?54:86;
            empty.Margin=new Thickness(compact?9:19);
            tip.Visibility=shortPage?Visibility.Collapsed:Visibility.Visible;
            detailPane.Padding=new Thickness(compact?9:17);
            detailPane.Margin=new Thickness(single?0:compact?8:14,0,0,0);
            caption.FontSize=compact?14:17;
            caption.ToolTip=meta.Text;
            meta.Visibility=shortPage?Visibility.Collapsed:Visibility.Visible;
            heading.Margin=new Thickness(0,0,0,shortPage?5:0);
            DockPanel.SetDock(row,shortPage?Dock.Left:Dock.Top);
            foreach(Button action in row.Children)IconOnly(action,compact);
            row.Margin=new Thickness(0,0,0,shortPage||current==null?0:6);
            FitSave();
        }
        grid.SizeChanged+=(_,_)=>{if(editor.IsKeyboardFocusWithin||editor.Text!=(current?.Body??""))editing=true;Fit();};
        void FitSave()=>IconOnly(save,grid.ActualHeight<350&&current!=null&&actions.ActualWidth<(Words.English?300:275));
        actions.SizeChanged+=(_,_)=>FitSave();
        void Guard(Action action){try{action();}catch(Exception ex){Notice082(ex.Message);}}
        void Enable(){
            var length=editor.Text.Trim().Length;
            count.Text=length+" / 6000";
            count.SetResourceReference(TextBlock.ForegroundProperty,length>6000?"danger":"muted");
            save.IsEnabled=!editor.IsReadOnly && length is >0 and <=6000 && editor.Text.Trim()!=current?.Body;
        }
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(150)};
        string appliedSearch="";int appliedFilter=0;
        bool CanLeave(){
            if(current==null&&string.IsNullOrWhiteSpace(editor.Text)||editor.Text==(current?.Body??""))return true;
            timer.Stop();
            int start=editor.SelectionStart,length=editor.SelectionLength;
            if(Confirm(this,L("放弃修改？","Discard changes?"),L("这条记忆的修改还没有保存。","Changes to this memory have not been saved.")))return true;
            refreshing=true;
            try {search.Text=appliedSearch;filter.SelectedIndex=appliedFilter;}
            finally{refreshing=false;}
            editor.Focus();editor.Select(start,length);
            return false;
        }
        back.Click+=(_,_)=>{if(CanLeave()){editing=false;Refresh(current?.Id);list.Focus();}};
        canLeaveMemory082=CanLeave;
        article.Click+=(_,_)=>{if(CanLeave())MemorySummary091();};
        history.Click+=(_,_)=>{if(CanLeave())MemoryChanges091();};
        options.Click+=(_,_)=>{if(CanLeave())MemorySettings091();};
        void Inspect(MemoryItem item){
            current=item;
            caption.Text=item==null?L("新增记忆","New memory"):L("记忆详情","Memory details");
            meta.Text=item==null?L("只写下希望 MIU 长期记住的内容。","Write what you want MIU to remember."):item.SourceLabel+"  ·  "+item.Created;
            editor.IsReadOnly=item?.Locked==true;editor.Text=item?.Body??"";editor.ScrollToHome();
            remove.IsEnabled=!editor.IsReadOnly;remove.Visibility=item==null?Visibility.Collapsed:Visibility.Visible;
            row.Children.Clear();
            if(item!=null) {
                void Flag(bool pin,bool on)=>Guard(()=>{
                    if(!CanLeave())return;
                    e.Books.FlagMemory(item.Id,pin,on);Refresh(item.Id);
                });
                row.Children.Add(Command(item.Pinned?L("取消置顶","Unpin"):L("置顶","Pin"),item.Pinned?"\uE77A":"\uE718",()=>Flag(true,!item.Pinned)));
                row.Children.Add(Command(item.Locked?L("解锁","Unlock"):L("锁定","Lock"),item.Locked?"\uE785":"\uE72E",()=>Flag(false,!item.Locked)));
                var recent=e.Books.SmartChanges(item.Id,limit:1).FirstOrDefault();
                if(recent!=null){
                    if(item.Source=="learned"&&recent.Expires>0)meta.Text+=recent.Expires<DateTimeOffset.Now.ToUnixTimeSeconds()?L("  ·  已过期","  ·  Expired"):
                        L("  ·  截止 ","  ·  Until ")+DateTimeOffset.FromUnixTimeSeconds(recent.Expires).ToLocalTime().ToString("g");
                    if(recent.Kind=="update"&&!recent.Undone&&recent.Before!="")meta.Text+="\n"+L("上次  ","Previous  ")+Data.Short(recent.Before,48);
                    row.Children.Add(Command(L("查看来源与修改","Source & changes"),"\uE81C",()=>{if(CanLeave())MemoryChanges091(item.Id);},"auxBtn",true));
                }
                row.Children.Add(Command(L("复制","Copy"),"\uE8C8",()=>ChatCopy.Text(editor.Text,t=>Notice082(Words.T(t))),"auxBtn",true));
            }
            Fit();Enable();Flash(details);
        }
        void Refresh(long? keep=null,bool create=false){
            refreshing=true;
            try {
                var rows=e.Books.MemoryItems(search.Text,filter.SelectedIndex);
                int total=int.Parse(e.Books.Read("select count(*) from mem",e.Books.Mem)[0][0]);
                appliedSearch=search.Text;appliedFilter=filter.SelectedIndex;
                summary=rows.Count==total?total.ToString():rows.Count+" / "+total;
                title.ToolTip=L("长期记忆","Memories")+"  "+summary;Title();
                list.ItemsSource=rows;list.SelectedItem=create?null:rows.FirstOrDefault(x=>x.Id==keep)??rows.FirstOrDefault();
                if(list.SelectedItem!=null)list.ScrollIntoView(list.SelectedItem);
                empty.Visibility=rows.Count==0?Visibility.Visible:Visibility.Collapsed;
                blank.Text=total==0?L("还没有保存的记忆","No memories yet"):L("没有匹配的记忆","No matches");
                tip.Text=total==0?L("右键点击聊天消息，选择「让 MIU 记住这句话」。","Right-click a message and choose “Remember this”."):L("试试其他关键词或切换到全部记忆。","Try other keywords or show all memories.");
                clear.IsEnabled=total>0||e.Books.Read("select 1 from memory_changes limit 1",e.Books.Mem).Count>0;
                Inspect(list.SelectedItem as MemoryItem);
            }finally{refreshing=false;}
        }
        void Commit()=>Guard(()=>{
            if(!save.IsEnabled)return;
            var id=e.Books.SaveMemory(editor.Text,current?.Id,expected:current?.Body);
            if(id==null){Notice082(L("已经有相同的记忆了。","That memory is already saved."));return;}
            refreshing=true;search.Clear();filter.SelectedIndex=0;Refresh(id);
            Notice082(L("我记住啦","I'll remember that"));
        });
        save.Click+=(_,_)=>Commit();
        editor.TextChanged+=(_,_)=>Enable();
        editor.PreviewKeyDown+=(_,args)=>{if(args.Key==Key.S&&Keyboard.Modifiers==ModifierKeys.Control){args.Handled=true;Commit();}};
        remove.Click+=(_,_)=>Guard(()=>{
            if(current!=null&&!current.Locked&&e.Ask(L("忘记这条记忆？","Forget this memory?"),L("此条的变更记录也会永久删除。原聊天和旧备份保留。","Change history will also be erased. Chats and prior backups remain."))){
                e.Books.ForgetMemory(current.Id,current.Body);editing=false;Refresh();
            }
        });
        clear.Click+=(_,_)=>Guard(()=>{
            if(CanLeave()&&e.Ask(L("清空未锁定记忆？","Clear unlocked memories?"),L("永久删除未锁定记忆及其变更记录。锁定记忆、原聊天和旧备份保留。","Unlocked memories and their history will be erased. Locked memories, chats and older backups remain."))){
                e.Books.ForgetUnlocked();Refresh();
            }
        });
        import.Click+=(_,_)=>{if(CanLeave())ImportAiPage082(()=>{refreshing=true;search.Clear();filter.SelectedIndex=0;Refresh();});};
        add.Click+=(_,_)=>{if(!CanLeave())return;editing=true;Refresh(create:true);editor.Focus();};
        list.PreviewMouseLeftButtonUp+=(_,_)=>{if(grid.ActualWidth<520&&list.SelectedItem!=null){editing=true;Fit();}};
        list.PreviewKeyDown+=(_,k)=>{if(k.Key==Key.Enter&&grid.ActualWidth<520&&list.SelectedItem!=null){editing=true;Fit();editor.Focus();k.Handled=true;}};
        list.SelectionChanged+=(_,_)=>{
            if(refreshing)return;
            if(CanLeave())Inspect(list.SelectedItem as MemoryItem);
            else {refreshing=true;list.SelectedItem=current;refreshing=false;}
        };
        void FilterChanged(){
            timer.Stop();
            if(!refreshing&&CanLeave())Guard(()=>Refresh(current?.Id));
        }
        timer.Tick+=(_,_)=>FilterChanged();
        search.TextChanged+=(_,_)=>{timer.Stop();if(!refreshing)timer.Start();};
        filter.SelectionChanged+=(_,_)=>FilterChanged();
        grid.Unloaded+=(_,_)=>timer.Stop();
        editing=adding;Refresh(create:adding);if(adding)editor.Focus();
    }
}
