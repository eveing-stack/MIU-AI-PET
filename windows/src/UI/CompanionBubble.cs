using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
using RectPx=System.Drawing.Rectangle;

namespace Miu;

sealed partial class CompanionBubble : Window
{
    readonly Engine engine;
    readonly Grid layout=new();
    readonly Border frame=new();
    readonly TextBox compose;
    readonly Grid strip=new(){Visibility=Visibility.Collapsed};
    readonly Desk.ChatScroll reading;
    readonly TextBlock status, hint, name;
    readonly Button send, mic, more, attach, expand, close, stickerButton;
    
    readonly ChatKeys326 keys;
    readonly DispatcherTimer paintClock;
    Pet anchorPet;
    bool followingDrag,restoreEditor;
    bool expanded, following=true, dirty=true, formatted, pendingPlace, submitting;
    string last="我在。想聊聊，还是一起看看正在做的项目？", pendingText;
    Size small=new(404,298), large=new(500,446);
    internal string ReplyText=>last;
    internal ScrollViewer Reply=>reading;
    internal TextBox Draft=>compose;
    internal Grid Client=>layout;
    internal Button[] Actions=>new[]{attach,mic,more,send};
    internal Button Primary=>send;
    internal Button ExpandButton=>expand;
    internal bool Expanded=>expanded;
    internal ChatKeys326 Keys=>keys;
    const uint PlaceFlags=0x0014; // don't activate or change z-order while tracking the pet
    [DllImport("user32",SetLastError=true)]static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
    static readonly FontFamily Icons=new("Segoe Fluent Icons, Segoe MDL2 Assets");

    public CompanionBubble(Engine e)
    {
        engine=e;e.WatchInput(this);Title=Words.T("MIU · 聊天气泡");FontFamily=e.Desk.FontFamily;FontSize=13;Resources=e.Desk.Resources;
        WindowStyle=WindowStyle.None;AllowsTransparency=true;Background=Brushes.Transparent;ResizeMode=ResizeMode.NoResize;
        ShowInTaskbar=false;WindowStartupLocation=WindowStartupLocation.Manual;Topmost=e.S.Bool("top");UseLayoutRounding=true;
        MinWidth=304;MinHeight=204;Width=small.Width;Height=small.Height;
        var outer=new Grid();Content=outer;frame.CornerRadius=new CornerRadius(22);frame.Padding=new Thickness(15,12,15,11);
        frame.BorderThickness=new Thickness(1);frame.SetResourceReference(Border.BorderBrushProperty,"glint");InitSurface(outer);frame.Child=layout;
        for(int i=0;i<3;i++)layout.RowDefinitions.Add(new(){Height=i==1?new GridLength(1,GridUnitType.Star):GridLength.Auto});
        void Row(UIElement el,int n){Grid.SetRow(el,n);layout.Children.Add(el);}
        var header=new DockPanel{LastChildFill=true};Row(header,0);
        close=Icon("\uE711","关闭气泡",Dismiss);DockPanel.SetDock(close,Dock.Right);header.Children.Add(close);
        expand=Icon("\uE740","展开气泡",ToggleSize);DockPanel.SetDock(expand,Dock.Right);header.Children.Add(expand);
        jump=Icon("\uE74B","回到最新消息",()=>{reading.Stop();following=true;reading.ScrollToEnd();jump.Visibility=Visibility.Collapsed;});jump.Visibility=Visibility.Collapsed;DockPanel.SetDock(jump,Dock.Right);header.Children.Add(jump);var face=new Image{Width=42,Height=42,Margin=new Thickness(0,0,8,0),Stretch=Stretch.Uniform};
        e.Visibility.Mirror(face);
        RenderOptions.SetBitmapScalingMode(face,BitmapScalingMode.HighQuality);
        DockPanel.SetDock(face,Dock.Left);header.Children.Add(face);var identity=new StackPanel{VerticalAlignment=VerticalAlignment.Center};header.Children.Add(identity);
        name=Label(U.S(e.S.P,"name","MIU"),15,"ink");name.FontWeight=FontWeights.SemiBold;identity.Children.Add(name);status=Label("",11,"muted");identity.Children.Add(status);
        reading=new Desk.ChatScroll{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Padding=new Thickness(2,2,4,0),Margin=new Thickness(0,8,0,8),Focusable=true};
        AutomationProperties.SetName(reading,"会话历史，滚动查看更早消息");Row(reading,1);InitTimeline();
        reading.ScrollChanged+=(_,a)=>{if(a.OriginalSource==reading&&!resetting&&a.ExtentHeightChange==0&&a.ViewportHeightChange==0&&a.VerticalChange!=0){following=reading.ScrollableHeight-reading.VerticalOffset<4;if(jump!=null)jump.Visibility=following?Visibility.Collapsed:Visibility.Visible;}};
        var editorPanel=new StackPanel();
        editorPanel.Children.Add(strip);
        compose=new TextBox{Style=(Style)FindResource("homeEditor"),Tag=e.Desk.ComposerHint,FontSize=14,TextWrapping=TextWrapping.Wrap,
            AcceptsReturn=true,MaxLength=32000,MinHeight=26,MaxHeight=64,Margin=new Thickness(5,3,5,0),VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        AutomationProperties.SetName(compose,Words.T("气泡草稿"));editorPanel.Children.Add(compose);
        var well=new Border{VerticalAlignment=VerticalAlignment.Bottom,Child=editorPanel,CornerRadius=new CornerRadius(15),Padding=new Thickness(7,6,7,6),BorderThickness=new Thickness(1)};
        strip.IsVisibleChanged+=(_,_)=>Dispatcher.BeginInvoke(new Action(()=>{
            well.InvalidateMeasure();SizeToMedia();
        }),DispatcherPriority.Loaded);
        well.SetResourceReference(Border.BackgroundProperty,"homeGlass");well.SetResourceReference(Border.BorderBrushProperty,"separator");
        editorPanel.IsKeyboardFocusWithinChanged+=(_,_)=>well.SetResourceReference(Border.BorderBrushProperty,editorPanel.IsKeyboardFocusWithin?"dewEdge":"separator");
        var bar=new DockPanel{LastChildFill=true,Margin=new Thickness(0,5,0,0)};editorPanel.Children.Add(bar);
        send=Icon("\uE724","发送消息",()=>{if(e.Busy||e.Voice.Recording)Stop();else Submit();},true);send.Width=74;DockPanel.SetDock(send,Dock.Right);bar.Children.Add(send);
        attach=Icon("\uE723","选择附件并预览",()=>SharedAttachments326.Pick(e,false));mic=Icon("\uE720","开始录音",()=>{e.Dispatch("record");Sync();});more=Icon("\uE712","更多操作",Menu);
        stickerButton=Icon("\uE899","表情与贴纸",()=>StickerPicker.Open(e,compose));foreach(var b in new[]{attach,stickerButton,mic,more}){DockPanel.SetDock(b,Dock.Left);bar.Children.Add(b);}hint=Label("Enter 发送",11,"muted");hint.TextAlignment=TextAlignment.Right;hint.Margin=new Thickness(4,0,8,0);hint.VerticalAlignment=VerticalAlignment.Center;bar.Children.Add(hint);
        BuildInteractions(outer,header);
        Row(well,2);
        engine.Desk.BindShared326(compose,outer,strip);
        keys=ChatKeys326.Bind(compose,e.S,Submit,()=>ChatKeys326.Recent(e),Stop);compose.Text=engine.Desk.SavedDraft082();compose.TextChanged+=(_,a)=>{engine.Desk.SetDraft082(engine.Books.Session,compose.Text,compose,a);UpdateSend();};
        paintClock=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(80)};paintClock.Tick+=(_,_)=>{paintClock.Stop();PaintReply();};
        PreviewKeyDown+=(_,k)=>{if(k.Key==Key.Escape && !keys.OwnsEscape && Keyboard.Modifiers==ModifierKeys.None){k.Handled=true;Dismiss();}};
        IsVisibleChanged+=(_,_)=>{PetChanged();if(!IsVisible){paintClock.Stop();FinishMotion();}else{engine.Desk.SyncEditors082();ApplySurface();Present();PaintReply();}};
        Closing+=(_,k)=>{if(!e.Shutting && !Dispatcher.HasShutdownStarted){k.Cancel=true;Hide();}};Closed+=(_,_)=>{Watch(null);paintClock.Stop();FinishMotion();};
        SizeChanged+=(_,_)=>{hint.Visibility=ActualWidth>=365?Visibility.Visible:Visibility.Collapsed;
            bool compact=ActualHeight<251;
            frame.Padding=compact?new Thickness(11,5,11,5):new Thickness(13,8,13,9);
            compose.MaxHeight=compact?43:64;
            face.Width=face.Height=compact?31:38;
            if(IsVisible)PointToPet();};
        ApplySurface();Sync();
    }
    void ApplySurface(){frame.SetResourceReference(Border.BackgroundProperty,SystemParameters.HighContrast||RenderCapability.Tier==0?"content":"bubble");}
    static TextBlock Label(string text,double size,string tone){var t=new TextBlock{Text=text,FontSize=size,TextTrimming=TextTrimming.CharacterEllipsis};t.SetResourceReference(TextBlock.ForegroundProperty,tone);return t;}
    static void Glyph(Button b,string icon,string label,bool text=false){var p=new StackPanel{Orientation=Orientation.Horizontal};p.Children.Add(new TextBlock{FontFamily=Icons,Text=icon,FontSize=15,VerticalAlignment=VerticalAlignment.Center});if(text)p.Children.Add(new TextBlock{Text=Words.T(label),FontSize=12,Margin=new Thickness(4,0,1,1.5)});foreach(TextBlock t in p.Children)t.SetBinding(TextBlock.ForegroundProperty,new System.Windows.Data.Binding("Foreground"){Source=b});b.Content=p;b.ToolTip=Words.T(label);AutomationProperties.SetName(b,Words.T(label));}
    Button Icon(string icon,string label,Action go,bool primary=false){var b=new Button{Width=32,Height=30,MinHeight=28,Margin=new Thickness(0),Padding=new Thickness(0),HorizontalContentAlignment=HorizontalAlignment.Center,Style=(Style)FindResource(primary?"primaryBtn":"auxBtn")};Glyph(b,icon,label);b.Click+=(_,_)=>go();return b;}
    void SizeToMedia(){
        double min=recentMedia?398:strip.IsVisible?324:204;
        if(MinHeight==min)return;
        MinHeight=min;if(IsVisible)SchedulePlace();
    }
    void ToggleSize(){if(expanded)large=RenderSize;else small=RenderSize;expanded=!expanded;var s=expanded?large:small;Width=s.Width;Height=s.Height;Glyph(expand,expanded?"\uE73F":"\uE740",expanded?"收起气泡":"展开气泡");Place();PersistGeometry();compose.Focus();if(!Dismissing)Present(true);}
    void Menu(){var m=new ContextMenu{PlacementTarget=more,Placement=PlacementMode.Top,Resources=Resources,FontFamily=FontFamily};void Item(string text,Action a){var i=new MenuItem{Header=Words.T(text)};i.Click+=(_,_)=>a();m.Items.Add(i);}if(customOffset)Item("恢复默认停靠位置",FollowPetAgain);Item("选择图片…",()=>SharedAttachments326.Pick(engine,true));Item("附件库",()=>SharedAttachments326.Open(engine));Item("在聊天中继续",()=>Transfer("聊天"));Item("对话历史",()=>Transfer("历史"));Item("转为任务草稿",()=>Transfer("Codex"));Item("复制最新回复",()=>Copy(lastRole=="assistant"&&!engine.Busy?lastBody:last));Item("复制会话",()=>ChatCopy.Session(engine.Books,CopyNotice));m.Items.Add(new Separator());engine.Desk.MemoryMenu091(m);m.Items.Add(new Separator());var ctrl=new MenuItem{Header=Words.English?"Send with Ctrl+Enter":"Ctrl+Enter 也发送",IsCheckable=true,IsChecked=ChatKeys326.CtrlSends(engine.S)};ctrl.Click+=(_,_)=>{engine.S.S[ChatKeys326.Setting]=ctrl.IsChecked;engine.S.Save();};m.Items.Add(ctrl);m.IsOpen=true;}
    internal void Transfer(string target){string t=compose.Text;Hide();engine.Desk.FromBubble326(t,target);if(target=="Codex"&&compose.Text==t)compose.Clear();}
    void Stop(){if(engine.Voice.Recording)engine.CancelRecording();else if(engine.Busy)engine.ChatCancel.Cancel();Sync();}
    internal async void Submit(){string sid=engine.Books.Session,t=compose.Text;if(submitting||engine.Busy||engine.Voice.Recording||(!engine.Desk.HasShared326(sid)&&string.IsNullOrWhiteSpace(t)))return;submitting=true;
        try{engine.Mode="Chat";if(await engine.Desk.SendShared326(sid,t,()=>{if(engine.Books.Session==sid&&compose.Text==t)compose.Clear();}))return;
            if(engine.Books.Session!=sid||compose.Text!=t||string.IsNullOrWhiteSpace(t))return;pendingText=t;await engine.Chat(t,composerSend:true);}
        catch(Exception ex){SetReply("未完成："+U.Safe(ex.Message),true);}finally{pendingText=null;submitting=false;Sync();}}
    internal void Acknowledge(string t){if(engine.HandlingMedia326)engine.Desk.AcceptShared326(engine.Books.Session,t);if(pendingText==t && compose.Text==t)compose.Clear();pendingText=null;}
    internal void RefreshLanguage(){
        lastStop=lastRecording=null;
        Glyph(close,"\uE711","关闭气泡");Glyph(expand,expanded?"\uE73F":"\uE740",expanded?"收起气泡":"展开气泡");
        Glyph(jump,"\uE74B","回到最新消息");Glyph(attach,"\uE723","选择附件并预览");
        Glyph(stickerButton,"\uE899","表情与贴纸");Glyph(more,"\uE712","更多操作");
        older.Content=Words.T("查看更早消息 ↑");
        retryMedia.Content=WorkView.L("重试这条消息","Retry message");
        AutomationProperties.SetName(compose,Words.T("气泡草稿"));
        Title=Words.T("MIU · 聊天气泡");
        Sync();
        if(IsVisible)LoadTimeline(true);else timelineSid="";
    }
    internal void UpdateHint()=>compose.Tag=engine.Busy?Words.T("可以先写下一条…"):engine.Desk.ComposerHint;
    bool? lastStop,lastRecording;
    void UpdateSend()=>send.IsEnabled=engine.Voice.Recording||engine.Busy||(!submitting&&(!string.IsNullOrWhiteSpace(compose.Text)||engine.Desk.HasShared326(engine.Books.Session)));
    public void Sync(){if(keys==null)return;bool rec=engine.Voice.Recording,busy=engine.Busy,stoppable=rec||busy;if(lastStop!=stoppable){Glyph(send,stoppable?"\uE71A":"\uE724",stoppable?"停止":"发送",true);lastStop=stoppable;}if(lastRecording!=rec){Glyph(mic,"\uE720",rec?"结束录音":"开始录音");lastRecording=rec;}
        UpdateSend();mic.IsEnabled=!busy;attach.IsEnabled=!stoppable;
        status.Text=Words.T(rec?"正在录音":busy?"正在回复…":"桌面伙伴");UpdateHint();hint.Text=stoppable?"Ctrl + .":Words.T("Enter 发送");
        if(IsVisible && (engine.WaitingForReply||thinking.Visibility==Visibility.Visible||lastRole=="user"||interrupted082||retryMedia.Visibility==Visibility.Visible)){
            ShowPending();if(following)BottomLater();
        }
        if(!busy&&!formatted&&IsVisible){dirty=true;PaintReply();}}
    void Copy(string text)=>ChatCopy.Text(text,CopyNotice);
    int noticeId;
    async void CopyNotice(string message){
        int id=++noticeId;
        status.Text=Words.T(message);
        await Task.Delay(1600);
        if(id==noticeId&&IsVisible)Sync();
    }
    internal void SetReply(string text,bool newAnswer=false){if(string.IsNullOrWhiteSpace(text))return;if(newAnswer&&reading.ScrollableHeight-reading.VerticalOffset<6)following=true;if(text!=last||newAnswer){last=text;dirty=true;}if(IsVisible&&dirty){if(engine.Busy){if(!paintClock.IsEnabled)paintClock.Start();}else PaintReply();}}
    void PaintReply(){if(!dirty)return;dirty=false;formatted=!engine.Busy;ShowPending();if(following)BottomLater();}
    public void ShowNear(){Topmost=engine.S.Bool("top");name.Text=U.S(engine.S.P,"name","MIU");bool wasVisible=IsVisible;if(!wasVisible)Show();else if(Dismissing)Present();LoadTimeline(timelineSid!=engine.Books.Session);PetChanged();Activate();compose.Focus();Sync();}
    // Call after Engine replaces e.Pet. Hidden bubbles neither show themselves nor keep old windows alive.
    public void PetChanged(){Watch(IsVisible?engine.Pet:null);if(IsVisible)Place();}
    void Watch(Pet pet){
        if(anchorPet==pet)return;
        if(anchorPet!=null){
            anchorPet.DragChanged-=FollowDrag;
            anchorPet.LocationChanged-=PetMoved;anchorPet.SizeChanged-=PetResized;anchorPet.DpiChanged-=PetDpi;
            FollowDrag(false);
        }
        anchorPet=pet;
        if(pet!=null){
            pet.DragChanged+=FollowDrag;
            pet.LocationChanged+=PetMoved;pet.SizeChanged+=PetResized;pet.DpiChanged+=PetDpi;
        }
    }
    void FollowDrag(bool active){
        followingDrag=active;
        // Avoid tracking the system caret across every window move. Never interrupt IME preedit.
        if(active)restoreEditor=compose.IsKeyboardFocused&&!keys.OwnsEscape&&reading.Focus();
        else if(restoreEditor){
            restoreEditor=false;
            if(IsActive&&IsVisible&&!Dismissing&&reading.IsKeyboardFocused)compose.Focus();
        }
    }
    void PetMoved(object s,EventArgs a){if(followingDrag)Place();else SchedulePlace();}
    void PetResized(object s,SizeChangedEventArgs a)=>SchedulePlace();void PetDpi(object s,DpiChangedEventArgs a)=>SchedulePlace();
    void SchedulePlace(){if(pendingPlace)return;pendingPlace=true;Dispatcher.BeginInvoke(DispatcherPriority.Render,new Action(()=>{pendingPlace=false;if(IsVisible&&!dragActive)Place();}));}
    static RectPx Clamp(int x,int y,RectPx a,int w,int h){w=Math.Clamp(w,1,a.Width);h=Math.Clamp(h,1,a.Height);return new(Math.Clamp(x,a.Left,a.Right-w),Math.Clamp(y,a.Top,a.Bottom-h),w,h);}
    // Rank four candidates by overlap after clamping; ties prefer a side, then above/below.
    public static RectPx Anchor(RectPx pet,RectPx work,int width,int height,int gap){int w=Math.Clamp(width,1,work.Width),h=Math.Clamp(height,1,work.Height);int cy=pet.Top+(pet.Height-h)/2,cx=pet.Left+(pet.Width-w)/2;var reserved=RectPx.Inflate(pet,gap,gap);return new[]{(pet.Left-w-gap,cy),(pet.Right+gap,cy),(cx,pet.Top-h-gap),(cx,pet.Bottom+gap)}.Select(p=>Clamp(p.Item1,p.Item2,work,w,h)).OrderBy(r=>{var i=RectPx.Intersect(r,reserved);return (long)i.Width*i.Height;}).First();}
    void Place()=>PlaceFollowing();
    void Move(RectPx r){var h=new WindowInteropHelper(this).Handle;if(h!=IntPtr.Zero)SetWindowPos(h,IntPtr.Zero,r.X,r.Y,r.Width,r.Height,PlaceFlags);}
    internal void SavePreview(string path){UpdateLayout();var v=(FrameworkElement)Content;var dpi=VisualTreeHelper.GetDpi(v);var bmp=new RenderTargetBitmap(Math.Max(1,(int)Math.Ceiling(v.ActualWidth*dpi.DpiScaleX)),Math.Max(1,(int)Math.Ceiling(v.ActualHeight*dpi.DpiScaleY)),dpi.PixelsPerInchX,dpi.PixelsPerInchY,PixelFormats.Pbgra32);bmp.Render(v);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));using var f=File.Create(path);enc.Save(f);}
}
