using System;using System.IO;using System.Linq;using System.Text.Json.Nodes;using System.Collections.Generic;using System.Windows;using System.Windows.Input;using System.Windows.Controls;using System.Windows.Controls.Primitives;using System.Windows.Interop;using System.Windows.Media;using System.Windows.Media.Animation;using System.Windows.Media.Imaging;using System.Windows.Automation;using System.Diagnostics;using System.Runtime.InteropServices;using System.Reflection;
namespace Miu {sealed partial class Desk {
 ChoiceTrack railTrack,tabTrack;string tabGroup;bool tabEnglish;
 StackPanel rTabs;Border rTabBand;TextBlock rSideName,rMeta,rStatus,rModel;Dictionary<string,Button> railB=new();TextBox homeDraft;StackPanel recentChatR,recentRunR;string recentSignature="";string lastStatus="";DateTime nextHome;bool compactRail;readonly static string[] sectionsR={"首页","聊天","工作空间","角色","活动","设置"};readonly static string[] navIcons={"E80F","E8F2","E8B7","E77B","E9D9","E713"};static readonly Dictionary<string,string[]> subpages=new(){["工作空间"]=new[]{"Codex","执行日志","电脑操作","屏幕视觉","文件","浏览器","附件分析","创作与提示词","视频分析"},["角色"]=new[]{"人设","人格调节","记忆","动画","外观工作室","声音","表情包","主动互动"},["设置"]=new[]{"设置","渲染与画质","模型","反推指令","用量与预算","快捷键","存储","迁移","高级","关于"}};
 static readonly Dictionary<string,string> displayR=new(){["首页"]="首页",["聊天"]="聊天",["工作空间"]="工作空间",["角色"]="角色",["模型"]="模型与连接",["设置"]="外观",["文件"]="本地文件",["人设"]="人设",["动画"]="形态与动画",["声音"]="语音",["迁移"]="备份与换机",["存储"]="数据与存储",["高级"]="高级",["关于"]="关于"};static string DisplayR(string n)=>displayR.GetValueOrDefault(n,n);static string Major(string n){if(n is "首页" or "聊天" or "活动")return n;foreach(var pair in subpages)if(pair.Value.Contains(n)||pair.Key==n)return pair.Key;return "设置";}
 static JsonObject tokensR;void LoadRColours(){Material.Apply(Resources,dark,0);using var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("design-tokens.json");tokensR??=JsonNode.Parse(stream??throw new IOException("缺少设计变量"))!.AsObject();foreach(var it in tokensR["palette"]!.AsObject())Resources[it.Key]=Material.B(it.Value![dark?1:0]!.ToString());foreach(var (k,other) in new[]{("rail","railGlass"),("well","field"),("edge","hair"),("accent","brand"),("rim","separator"),("panel","content"),("button","surface2"),("feed","content"),("overview","surface2"),("hover","surface2"),("tint","select"),("thumb","off")})Resources[k]=Resources[other];Resources["clear"]=Brushes.Transparent;Material.SelectionColors(Resources,dark);}
 void MontageShell(){UseLayoutRounding=true;SnapsToDevicePixels=true;TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);var scene=glassScene=new Grid();scene.Children.Add(Material.Art(dark));scene.SetResourceReference(Grid.BackgroundProperty,"backdrop");Content=scene;root=new Grid();root.ColumnDefinitions.Add(new(){Width=new GridLength(212)});root.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});scene.Children.Add(root);try{Icon=BitmapFrame.Create(new Uri(Path.Combine(U.App,"assets/icons/miu.ico")));}catch(IOException){}
 var rail=new DockPanel{Margin=new Thickness(13,19,13,14)};var railBg=new Border{Child=rail,CornerRadius=new CornerRadius(19),Margin=new Thickness(10,10,6,10),BorderThickness=new Thickness(1)};railBg.SetResourceReference(Border.BackgroundProperty,"floatingRail");railBg.SetResourceReference(Border.BorderBrushProperty,"glint");root.Children.Add(railBg);
 var top=new StackPanel();DockPanel.SetDock(top,Dock.Top);rail.Children.Add(top);var brand=new DockPanel{Margin=new Thickness(2,2,0,22)};var avatar=new Image{Source=Mascot(),Width=44,Height=44,Stretch=Stretch.Uniform};DockPanel.SetDock(avatar,Dock.Left);brand.Children.Add(avatar);var bname=new StackPanel{Margin=new Thickness(6,0,0,0)};rSideName=Ink("MIU",20,"ink",true);bname.Children.Add(rSideName);
 var presence=new StackPanel{Orientation=Orientation.Horizontal};
 statusDot=new System.Windows.Shapes.Ellipse{Width=6,Height=6,Margin=new Thickness(0,1,4,0)};
 presence.Children.Add(statusDot);rStatus=Ink("",11.5,"muted");rStatus.TextWrapping=TextWrapping.NoWrap;
 presence.Children.Add(rStatus);bname.Children.Add(presence);
 brand.Children.Add(bname);top.Children.Add(brand);
 var search=findAction=Btn("",PaletteR);
 search.Style=(Style)FindResource("auxBtn");search.Padding=new Thickness(11,0,11,1);search.Height=38;
 search.SetResourceReference(BackgroundProperty,"choiceHover");
 var searchLabel=new DockPanel();
 var lens=Glyph("E721",14);lens.Margin=new Thickness(0,0,7,0);DockPanel.SetDock(lens,Dock.Left);searchLabel.Children.Add(lens);
 var key=Ink("Ctrl K",11,"muted");key.Margin=new Thickness(0,0,0,2);DockPanel.SetDock(key,Dock.Right);searchLabel.Children.Add(key);
 searchCaption=Ink("查找功能",13,"secondary");searchCaption.Margin=new Thickness(0,0,0,2);searchCaption.TextWrapping=TextWrapping.NoWrap;
 searchLabel.Children.Add(searchCaption);search.Content=searchLabel;search.HorizontalContentAlignment=HorizontalAlignment.Stretch;
 search.Margin=new Thickness(0,0,0,12);top.Children.Add(search);
 nav=new StackPanel();for(int i=0;i<sectionsR.Length;i++){var n=sectionsR[i];var row=new DockPanel();var icon=Glyph(navIcons[i],17);icon.Width=24;icon.Margin=new Thickness(0,0,9,0);DockPanel.SetDock(icon,Dock.Left);row.Children.Add(icon);
 var title=Ink(n,14);title.TextWrapping=TextWrapping.NoWrap;title.Margin=new Thickness(0,0,0,3);row.Children.Add(title);var button=Btn("",()=>Select(n=="工作空间"?"Codex":n=="角色"?"人设":n));button.Content=row;button.HorizontalContentAlignment=HorizontalAlignment.Stretch;button.Padding=new Thickness(10,4,10,4);button.Height=42;button.Margin=new Thickness(0,2,0,2);button.Style=(Style)FindResource("choiceBtn");button.ToolTip=n;AutomationProperties.SetName(button,n);railB[n]=button;nav.Children.Add(button);}
 var foot=new Grid{Margin=new Thickness(0,12,0,0)};
 DockPanel.SetDock(foot,Dock.Bottom);rail.Children.Add(foot);
 foot.ColumnDefinitions.Add(new());foot.ColumnDefinitions.Add(new());
 Button FooterButton(string key,string command,int column){
    var b=Btn(key,()=>e.Dispatch(command));b.Style=(Style)FindResource("auxBtn");
    b.FontSize=12.5;b.Margin=new Thickness(0);b.Padding=new Thickness(1,0,1,2);b.Height=34;
    Grid.SetColumn(b,column);foot.Children.Add(b);return b;
 }
 stopAction=FooterButton("紧急停止","stop",0);stopAction.SetResourceReference(Control.ForegroundProperty,"danger");
 exitAction=FooterButton("退出","quit",1);
 var hair=new Border{Width=1,Height=13,IsHitTestVisible=false};hair.SetResourceReference(Border.BackgroundProperty,"hair");
 Grid.SetColumnSpan(hair,2);foot.Children.Add(hair);
 AddUpdateBadge(rail);
 railTrack=new ChoiceTrack(nav);
 var links=new ScrollViewer{Content=railTrack,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
     VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Focusable=false};
 rail.Children.Add(links);
 void FitRail(){
     bool small=ActualHeight<530+(updateBadge.IsVisible?42:0);
     header.Margin=small?new Thickness(0,0,0,3):new Thickness(0,5,0,10);
     rTabBand.Margin=small?new Thickness(0,0,0,5):new Thickness(0,2,0,10);
     rail.Margin=small?new Thickness(13,10,13,9):new Thickness(13,19,13,14);
     brand.Margin=new Thickness(4,2,0,small?7:22);
     brand.Visibility=ActualHeight<(updateBadge.IsVisible?440:390)?Visibility.Collapsed:Visibility.Visible;
     search.Height=small?34:38;
     search.Margin=new Thickness(0,0,0,small?6:12);
     foot.Margin=new Thickness(0,small?6:12,0,0);
 }
 SizeChanged+=(_,_)=>FitRail();
 updateBadge.IsVisibleChanged+=(_,_)=>FitRail();
 links.SizeChanged+=(_,_)=>{
     double step=Math.Clamp(Math.Floor(links.ActualHeight/sectionsR.Length),34,46);
     double gap=step<40?1:2;
     foreach(var link in railB.Values){
         link.MinHeight=32;link.Height=step-2*gap;
         link.Margin=new Thickness(0,gap,0,gap);
     }
 };
 RefreshLanguage();
 var surface=new Border{Padding=new Thickness(22,17,23,15)};root.SetResourceReference(Panel.BackgroundProperty,"content");Grid.SetColumn(surface,1);root.Children.Add(surface);var main=new DockPanel();surface.Child=main;var headings=new StackPanel();DockPanel.SetDock(headings,Dock.Top);main.Children.Add(headings);var tools=new DockPanel();WindowActions(tools);pill=Ink("",12,"muted");DockPanel.SetDock(pill,Dock.Right);tools.Children.Add(pill);sub=Ink("",12,"muted");header=Ink("",26,"ink",true);header.Margin=new Thickness(0,5,0,10);tools.Children.Add(header);headings.Children.Add(tools);desc=Ink("",13,"muted");headings.Children.Add(desc);rTabs=new StackPanel{Orientation=Orientation.Horizontal};tabTrack=new ChoiceTrack(rTabs);rTabBand=new Border{Child=new ScrollViewer{Content=tabTrack,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled},Margin=new Thickness(0,2,0,10),BorderThickness=new Thickness(0,0,0,1)};rTabBand.SetResourceReference(Border.BorderBrushProperty,"separator");headings.Children.Add(rTabBand);
 rTabBand.SizeChanged+=(_,e)=>{if(e.WidthChanged)FitTabs();};
 footer=Ink("",12,"muted");footer.Margin=new Thickness(0,5,0,0);footer.TextTrimming=TextTrimming.CharacterEllipsis;footer.TextWrapping=TextWrapping.NoWrap;DockPanel.SetDock(footer,Dock.Bottom);main.Children.Add(footer);scroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Focusable=false};main.Children.Add(scroll);SizeChanged+=(o,k)=>{var w=ActualWidth;if(page=="首页"&&homeDraft!=null)homeDraft.MaxLines=HomeLines();root.ColumnDefinitions[0].Width=new GridLength(w<1120?190:220);surface.Padding=w<1100?new Thickness(15,14,17,13):new Thickness(22,17,23,15);};PreviewKeyDown+=(o,k)=>{if(welcome==null&&k.Key==Key.K&&Keyboard.Modifiers==ModifierKeys.Control){k.Handled=true;PaletteR();}};SourceInitialized+=(o,k)=>{SetCaptionR();HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)?.AddHook(ThemeMessage);};}
 [DllImport("dwmapi.dll")]static extern int DwmExtendFrameIntoClientArea(IntPtr h,int[] margins);
 void SetCaptionR(){if(SystemParameters.HighContrast){Resources["ink"]=SystemColors.WindowTextBrush;Resources["content"]=SystemColors.WindowBrush;Resources["backdrop"]=SystemColors.WindowBrush;Resources["muted"]=SystemColors.WindowTextBrush;Resources["focus"]=SystemColors.HighlightBrush;}var h=new WindowInteropHelper(this).Handle;if(h==IntPtr.Zero)return;int d=dark?1:0,t=2,round=2;DwmSetWindowAttribute(h,20,ref d,4);DwmSetWindowAttribute(h,33,ref round,4);if(DwmSetWindowAttribute(h,38,ref t,4)==0&&!SystemParameters.HighContrast&&RenderCapability.Tier>0){
    var margins=new[]{-1,-1,-1,-1};
    if(DwmExtendFrameIntoClientArea(h,margins)==0){
        var src=HwndSource.FromHwnd(h);
        if(src?.CompositionTarget!=null)src.CompositionTarget.BackgroundColor=Colors.Transparent;
        Background=Brushes.Transparent;
        Resources["backdrop"]=Material.B(dark?"#C0101625":"#A8E4EDFF");
    }
 }int border=SystemParameters.HighContrast?-1:-2;DwmSetWindowAttribute(h,34,ref border,4);}
 TextBlock searchCaption;
 System.Windows.Shapes.Ellipse statusDot;
 void UpdatePresence(){
    string state=e.Voice.Recording?"正在录音":e.Busy?"正在回复":"本机运行";
    if(rStatus.Text==Words.T(state))return;
    rStatus.Text=Words.T(state);
    statusDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty,e.Voice.Recording?"danger":e.Busy?"brand":"success");
 }
 Button stopAction,exitAction,findAction;
 void RefreshLanguage(){
    WindowLabels();RefreshBadge();
    if(e.Pet!=null)e.Pet.Title=Words.T("MIU AI PET · 悬浮伙伴");
    UpdatePresence();footer?.SetCurrentValue(TextBlock.TextProperty,PageStatus());searchCaption.Text=Words.T("查找功能");
    findAction.ToolTip=Words.T("查找功能")+"  (Ctrl+K)";AutomationProperties.SetName(findAction,Words.T("查找功能"));
    stopAction.Content=Words.T("紧急停止");exitAction.Content=Words.T("退出");
    foreach(var (key,button) in railB){
        ((TextBlock)((DockPanel)button.Content).Children[1]).Text=Words.T(key);
        button.ToolTip=Words.T(key);AutomationProperties.SetName(button,Words.T(key));
    }
 }
 void HeaderR(string n){header.Visibility=Visibility.Visible;string major=Major(n);header.Text=Words.T(n=="首页"?"伙伴空间":n=="模型"?"模型与连接":n=="设置"?"应用设置":n=="聊天"?"对话":major==n?major:DisplayR(n));sub.Text=major==n?"MIU AI PET":major;pill.Text=n=="模型"?s.Get("base")==""?"尚未配置服务":"已保存服务配置":"";pill.Text=Words.T(pill.Text);desc.Visibility=Visibility.Collapsed;foreach(var x in railB){foreach(TextBlock label in ((DockPanel)x.Value.Content).Children){
 label.SetResourceReference(TextBlock.ForegroundProperty,x.Key==major?"navInk":"secondary");
 if(label.FontSize==14)label.FontWeight=x.Key==major?FontWeights.SemiBold:FontWeights.Normal;
 }
 }
 railTrack.Select(railB[major]);
 if(subpages.TryGetValue(major,out var subn)){
    rTabBand.Visibility=Visibility.Visible;
    if(tabGroup!=major||tabEnglish!=Words.English){
        tabTrack.Select(null);rTabs.Children.Clear();
        tabGroup=major;tabEnglish=Words.English;
        foreach(var child in subn){
            var tab=Btn(DisplayR(child),()=>Select(child));
            tab.Style=(Style)FindResource("sectionTab");
            if(Words.English&&major=="设置")tab.Padding=new Thickness(7,0,7,2);
            tab.ClearValue(MarginProperty);
            AutomationProperties.SetName(tab,Words.T(DisplayR(child)));
            rTabs.Children.Add(tab);
        }
    }
    FitTabs();
    for(int i=0;i<subn.Length;i++){
        var tab=(Button)rTabs.Children[i];
        tab.SetResourceReference(Control.ForegroundProperty,subn[i]==n?"brand":"muted");
        if(subn[i]==n)tabTrack.Select(tab);
    }
 }else {
    tabTrack.Select(null);rTabBand.Visibility=Visibility.Collapsed;tabGroup=null;
 }
 homeState=null;homeUsage=null;recentChatR=null;recentRunR=null;rModel=null;capStatus=null;modelCards=null;modelGrid=null;}
 void FitTabs(){
    if(rTabBand.ActualWidth<1||rTabs.Children.Count==0)return;
    var tabs=rTabs.Children.OfType<Button>().ToArray();
    bool tight=rTabBand.ActualWidth<465;
    double padding=Words.English&&tabGroup=="设置"?7:10;
    double width=0;
    foreach(var tab in tabs){
        if(tight){
            tab.Margin=new Thickness(1,3,1,5);
            tab.FontSize=12.5;
        }else{
            tab.ClearValue(MarginProperty);
            tab.ClearValue(FontSizeProperty);
        }
        tab.Padding=new Thickness(padding,0,padding,2);
        tab.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
        width+=tab.DesiredSize.Width;
    }
    if(width<=rTabBand.ActualWidth)return;
    padding=Math.Max(tight?3:4,padding-Math.Ceiling((width-rTabBand.ActualWidth+4)/(tabs.Length*2)));
    foreach(var tab in tabs)tab.Padding=new Thickness(padding,0,padding,2);
 }
 void FreshR(string n,bool keepDraft=false){if(!ready||TransferActive082)return;
 bool reactions=n=="桌宠随机表情";if(reactions)n="设置";
 if(n=="工作空间")n="Codex";if(n=="角色")n="人设";if(!sectionsR.Contains(n)&&!subpages.Values.Any(a=>a.Contains(n)))return;
 if(canLeaveMemory082?.Invoke()==false)return;
 if(page=="外观工作室"&&page!=n&&studio!=null&&!studio.CanLeave(keepDraft,()=>FreshR(reactions?"桌宠随机表情":n,true)))return;
 canLeaveMemory082=null;dismissOverlay?.Invoke();
 if(page!=n){CloseNotice082();showStatus=false;footer.Text="";}
 // Carry the home invitation into chat. Repainting a page must not choose a new one.
 if(page!=n&&(n=="首页"||n=="聊天"&&page!="首页"))NextHint();
 page=n;welcomePortrait=null;transcript=input=stream=activity=null;dynamicStatus=null;scroll.VerticalScrollBarVisibility=n is "聊天" or "外观工作室"?ScrollBarVisibility.Disabled:ScrollBarVisibility.Auto;scroll.HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;canvas=new StackPanel{Margin=new Thickness(1,6,8,6)};body=canvas;scroll.Content=canvas;scroll.ScrollToHome();HeaderR(n);switch(Major(n)){case "首页":HomeR();break;case "聊天":ChatV4();break;case "工作空间":if(n=="执行日志")Logs327();else if(n=="附件分析")AttachmentInspector326();else if(n=="创作与提示词")Creative326();else if(n=="视频分析")VideoPage326();else WorkspaceR(n);break;case "角色":RoleR(n);break;case "活动":ActivityR();break;default:SettingsR(n,reactions);break;}Enter((UIElement)scroll.Content);}
 StackPanel SegmentR(Panel host,string title,string hint=""){var block=new StackPanel{Margin=new Thickness(0,7,0,13)};if(title!=""){var t=Ink(title,17,"ink",true);t.FontWeight=FontWeights.Medium;t.Margin=new Thickness(0,1,0,hint==""?7:2);block.Children.Add(t);}if(hint!=""){var t=Ink(hint,12,"muted");t.Margin=new Thickness(0,0,0,8);block.Children.Add(t);}host.Children.Add(block);var part=new StackPanel();block.Children.Add(part);return part;}
 void RuleR(Panel target){var line=new Border{Height=1,Margin=new Thickness(0,9,0,9)};line.SetResourceReference(Border.BackgroundProperty,"separator");target.Children.Add(line);}Button LinkR(string text,Action a){var x=Btn(text,a);x.Style=(Style)FindResource("auxBtn");x.SetResourceReference(Control.ForegroundProperty,"brand");x.HorizontalAlignment=HorizontalAlignment.Left;x.Padding=new Thickness(2,3,7,3);return x;}
 static readonly string[] hints={"今天想做点什么呢？","今天想聊点什么呢？","有什么新想法吗？","想从哪件事开始？","有件事想和我说吗？","一起把想法理一理吧。"};
 int lastHint=Random.Shared.Next(hints.Length);
 internal string ComposerHint=>Words.T(hints[lastHint]);
 int HomeLines()=>ActualHeight switch { <700=>6,<810=>8,_=>10 };
 void NextHint(){
    lastHint=(lastHint+Random.Shared.Next(1,hints.Length))%hints.Length;
    e.bubble?.UpdateHint();
 }
 void HomeR(){
    header.Visibility=Visibility.Collapsed;
    var intro=new StackPanel{Margin=new Thickness(0,4,0,23),HorizontalAlignment=HorizontalAlignment.Center};
    var pet=welcomePortrait=new Image{Width=185,Height=165,Stretch=Stretch.Uniform};e.Visibility.Mirror(pet);
    intro.Children.Add(pet);
    var title=Ink("见到你真好",29,"ink",true);
    title.HorizontalAlignment=HorizontalAlignment.Center;title.Margin=new Thickness(0,8,0,5);
    intro.Children.Add(title);homeState=Ink("",13,"muted");homeState.HorizontalAlignment=HorizontalAlignment.Center;
    intro.Children.Add(homeState);canvas.Children.Add(intro);
    var center=new StackPanel{MaxWidth=740,Margin=new Thickness(12,0,12,0)};
    canvas.Children.Add(center);
    var compose=new Grid();
    compose.RowDefinitions.Add(new(){Height=GridLength.Auto});compose.RowDefinitions.Add(new(){Height=GridLength.Auto});
    var previous=homeDraft;
    homeDraft=new TextBox{Style=(Style)FindResource("homeEditor"),Tag=ComposerHint,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,
        FontSize=16,MinLines=3,MaxLines=HomeLines(),Margin=new Thickness(5,3,3,12),
        VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
    AutomationProperties.SetName(homeDraft,Words.T("写消息"));
    homeDraft.AddHandler(ScrollViewer.ScrollChangedEvent,new ScrollChangedEventHandler((o,k)=>{
        var box=(TextBox)o;
        if((k.ViewportHeightChange==0&&k.ViewportWidthChange==0)||box.CaretIndex!=box.Text.Length)return;
        var oldHeight=k.ViewportHeight-k.ViewportHeightChange;
        var oldBottom=k.VerticalOffset-k.VerticalChange+oldHeight;
        if(oldHeight>0&&oldBottom>=k.ExtentHeight-k.ExtentHeightChange-1)box.ScrollToEnd();
    }));
    if(previous!=null&&previous.Text.Length>0){
        homeDraft.Text=previous.Text;
        homeDraft.Select(previous.SelectionStart,previous.SelectionLength);
        double y=previous.VerticalOffset;
        homeDraft.Loaded+=(o,_)=>((TextBox)o).ScrollToVerticalOffset(y);
    }
    ChatKeys326.Bind(homeDraft,s,HomeSubmit326,()=>ChatKeys326.Recent(e));compose.Children.Add(homeDraft);
    compose.RowDefinitions.Add(new(){Height=GridLength.Auto});
    var files=new StackPanel{Margin=new Thickness(0,0,0,6),Visibility=Visibility.Collapsed};
    Grid.SetRow(files,1);compose.Children.Add(files);
    BindShared326(homeDraft,compose,files);
    var bar=new DockPanel();Grid.SetRow(bar,2);compose.Children.Add(bar);
    var send=Btn("",HomeSubmit326);send.Style=(Style)FindResource("primaryBtn");send.MinHeight=36;
    var labelSend=new StackPanel{Orientation=Orientation.Horizontal};
    var sendText=Ink("开始对话",13,"onBrand");sendText.Margin=new Thickness(0,0,8,2);
    var arrow=Glyph("E74A",14);arrow.SetResourceReference(TextBlock.ForegroundProperty,"onBrand");arrow.Margin=new Thickness(0);
    labelSend.Children.Add(sendText);labelSend.Children.Add(arrow);send.Content=labelSend;
    AutomationProperties.SetName(send,Words.T("开始对话"));
    DockPanel.SetDock(send,Dock.Right);bar.Children.Add(send);
    var shortcuts=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(6,0,8,0)};
    DockPanel.SetDock(shortcuts,Dock.Right);bar.Children.Add(shortcuts);
    void Shortcut(string text,string symbol,Action click){
        var button=Btn("",click);button.Style=(Style)FindResource("auxBtn");
        button.Width=button.Height=36;button.Padding=new Thickness(0);button.Margin=new Thickness(1,0,1,0);
        var icon=Glyph(symbol,17);icon.SetResourceReference(TextBlock.ForegroundProperty,"secondary");icon.Margin=new Thickness(0);
        button.Content=icon;button.ToolTip=Words.T(text);AutomationProperties.SetName(button,Words.T(text));
        shortcuts.Children.Add(button);
    }
    Shortcut("选择附件并预览","E723",()=>SharedAttachments326.Pick(e));
    Shortcut("表情与贴纸","E899",()=>StickerPicker.Open(e,homeDraft));
    var editModel=Btn("",()=>Select("模型"));editModel.Style=(Style)FindResource("auxBtn");
    editModel.HorizontalAlignment=HorizontalAlignment.Left;editModel.Padding=new Thickness(6,2,8,2);editModel.Margin=new Thickness(0);
    var selector=new DockPanel();var iconModel=Glyph("E968",15);iconModel.Margin=new Thickness(0,0,7,0);
    DockPanel.SetDock(iconModel,Dock.Left);selector.Children.Add(iconModel);
    var chevron=Glyph("E76C",10);chevron.Margin=new Thickness(7,0,0,0);DockPanel.SetDock(chevron,Dock.Right);selector.Children.Add(chevron);
    rModel=Ink("",13,"secondary");rModel.Margin=new Thickness(0,0,0,2);
    rModel.TextWrapping=TextWrapping.NoWrap;rModel.TextTrimming=TextTrimming.CharacterEllipsis;selector.Children.Add(rModel);
    editModel.Content=selector;editModel.ToolTip=Words.T("模型设置");AutomationProperties.SetName(editModel,Words.T("模型设置"));bar.Children.Add(editModel);
    var well=Glass(compose,"homeGlass",18,13);well.BorderThickness=new Thickness(0);
    var surface=ComposerSurface(well);
    var focus=new Border{CornerRadius=well.CornerRadius,BorderThickness=new Thickness(1.3),Opacity=0,IsHitTestVisible=false};
    focus.SetResourceReference(Border.BorderBrushProperty,"homeEdge");
    surface.Children.Add(focus);center.Children.Add(surface);
    homeDraft.IsKeyboardFocusWithinChanged+=(o,k)=>Material.Glide(focus,OpacityProperty,(bool)k.NewValue?1:0,160);
    var links=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,14,0,24)};
    foreach(var (t,n,icon) in new[]{("选择素材","文件","E8B7"),("分析屏幕","屏幕视觉","E7F4"),("查看 Codex","Codex","E756")}){
        var action=Btn("",()=>Select(n));action.Style=(Style)FindResource("auxBtn");
        var label=new StackPanel{Orientation=Orientation.Horizontal};var g=Glyph(icon,15);g.Margin=new Thickness(0,0,7,0);
        label.Children.Add(g);var caption=Ink(t,13,"secondary");caption.Margin=new Thickness(0,0,0,2);label.Children.Add(caption);action.Content=label;
        AutomationProperties.SetName(action,Words.T(t));links.Children.Add(action);
    }
    center.Children.Add(links);RuleR(center);
    var columns=new Grid();columns.ColumnDefinitions.Add(new(){Width=new GridLength(1.15,GridUnitType.Star)});columns.ColumnDefinitions.Add(new(){Width=new GridLength(28)});columns.ColumnDefinitions.Add(new());center.Children.Add(columns);var a=new StackPanel();var b=new StackPanel();Grid.SetColumn(b,2);columns.Children.Add(a);columns.Children.Add(b);recentChatR=SegmentR(a,"最近对话");recentRunR=SegmentR(b,"最近工作");recentSignature="!";nextHome=DateTime.MinValue;HomeTickR();}
 Button RecentLink(string name,Action action,string color){
    var link=LinkR("",action);
    var title=Ink("",13,color);title.Text=name.Split('\r','\n')[0];title.TextWrapping=TextWrapping.NoWrap;
    title.TextTrimming=TextTrimming.CharacterEllipsis;title.Margin=new Thickness(0);
    link.Content=title;link.HorizontalContentAlignment=HorizontalAlignment.Stretch;
    AutomationProperties.SetName(link,title.Text);return link;
 }
 void HomeTickR(){if(homeState==null||recentChatR==null||DateTime.UtcNow<nextHome)return;nextHome=DateTime.UtcNow.AddSeconds(4);homeState.Text=Words.T(e.Pet?.State switch{"Working"=>"MIU 正在工作","Sleep"=>"MIU 正在休息","Thinking"=>"MIU 正在思考",_=>"MIU 在桌面上"});rModel.Text=string.IsNullOrWhiteSpace(s.Get("chat"))?Words.T("选择模型"):s.Get("chat")+"  ·  "+Words.T(s.Get("provider"));rModel.ToolTip=rModel.Text;var hist=e.Books.History("").Take(4).ToArray();var tasks=e.Monitor.Catalog.Where(x=>!x.Archived).Take(4).ToArray();var sig=string.Join(";",hist.Select(x=>x[0]+x[1]+x[2]+x[3]))+string.Join(";",tasks.Select(x=>x.Id+x.StateText));if(sig==recentSignature)return;recentSignature=sig;recentChatR.Children.Clear();recentRunR.Children.Clear();if(hist.Length==0){recentChatR.Children.Add(Ink("还没有保存的对话",14,"secondary"));recentChatR.Children.Add(LinkR("新建对话",()=>Select("聊天")));}foreach(var h in hist){var b=RecentLink(string.IsNullOrWhiteSpace(h[1])?Words.T("未命名会话"):h[1],()=>{e.Books.Session=h[0];Select("聊天");},"brand");b.ToolTip=new TextBlock{Text=h[1],TextWrapping=TextWrapping.Wrap,MaxWidth=420};recentChatR.Children.Add(b);}if(tasks.Length==0){recentRunR.Children.Add(Ink("尚未发现 Codex 工作记录",14,"secondary"));recentRunR.Children.Add(LinkR("选择日志目录",()=>Select("Codex")));}foreach(var t in tasks){var b=RecentLink(t.Name,()=>{e.Monitor.Follow=false;e.Monitor.Select(t.Id);Select("Codex");},"ink");b.ToolTip=new TextBlock{Text=t.Name+" · "+t.StateText,TextWrapping=TextWrapping.Wrap,MaxWidth=420};var line=new DockPanel();var state=Ink(t.StateText,12,"muted");state.Margin=new Thickness(9,0,0,0);DockPanel.SetDock(state,Dock.Right);line.Children.Add(state);line.Children.Add(b);recentRunR.Children.Add(line);}}
 bool showStatus=true;
 string PageStatus()=>showStatus?Words.Activity(Data.Short(e.Activity,110)):"";
 public void NewStatus(){showStatus=true;RefreshR();}
 void RefreshR(){if(!IsVisible)return;footer.Text=PageStatus();UpdatePresence();if(page=="首页"){HomeTickR();}if(page=="活动")RefreshActivityR();if(dynamicStatus!=null){var f=e.Monitor.Latest;dynamicStatus.Text=page=="动画"? $"{e.Pet.State} · WPF {e.Pet.FPS:0.0} /s · {WorkView.L("提交","Submit")} {e.Pet.PoseFPS:0.0} /s\n"+e.Health.Snapshot:e.PC.Status;}}
}}

