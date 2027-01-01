using System.Windows.Input;
using System;using System.IO;using System.Linq;using System.Collections.Generic;using System.Windows;using System.Windows.Controls;using System.Windows.Media;using System.Windows.Media.Imaging;using System.Windows.Threading;using System.Windows.Automation;using Forms=System.Windows.Forms;
namespace Miu {sealed partial class Desk {
 static readonly Dictionary<string,string> feeling326=new(){["Idle"]="待机",["Wink"]="眨眼",["Thinking"]="思考",["Sleep"]="睡眠",["Surprised"]="惊讶",["Angry"]="生气",["Sad"]="失落",["Speaking"]="说话",["Happy"]="开心",["Excited"]="兴奋",["Listening"]="聆听",["Greeting"]="问候",["Working"]="工作",["Waiting"]="等待",["WakeUp"]="苏醒",["Confused"]="疑惑",["Success"]="成功",["Failed"]="失败",["Curious"]="好奇",["Relaxed"]="放松",["Seeing"]="观察",["Searching"]="搜索"};
 string actionId="Idle",actionSearch="";
 double actionOffset,actionBeforeFilter;
 int actionGroup;
 internal void Animation326(){
    var c=e.Visibility;
    var stage=new DockPanel();
    var inspector=new StackPanel();
    var plate=new CloudView(e,scroll){Margin=new Thickness(0,3,0,5)};
    var diag=Ink("",12,"muted");diag.TextWrapping=TextWrapping.NoWrap;diag.TextTrimming=TextTrimming.CharacterEllipsis;
    void DockChild(UIElement item,Dock edge=Dock.Top){DockPanel.SetDock(item,edge);stage.Children.Add(item);}
    DockChild(plate);
    var lookActions=new DockPanel();
    var quality=LinkR("渲染与画质",()=>Select("渲染与画质"));
    DockPanel.SetDock(quality,Dock.Right);lookActions.Children.Add(quality);
    diag.VerticalAlignment=VerticalAlignment.Center;lookActions.Children.Add(diag);DockChild(lookActions);
    var groups=new[]{"全部","动作","日常","心情","工作","陪伴"};
    var categories=new ComboBox{ItemsSource=Words.English?new[]{"All","Actions","Everyday","Mood","Work","Care"}:groups,SelectedIndex=actionGroup,Width=105};
    var query=new TextBox{Tag=WorkView.L("搜索动作与表情","Find an action"),Text=actionSearch,Margin=new Thickness(7,0,0,0),VerticalContentAlignment=VerticalAlignment.Center};
    var clear=LinkR(WorkView.L("清除","Clear"),()=>{query.Clear();categories.SelectedIndex=0;});
    AutomationProperties.SetName(query,(string)query.Tag);AutomationProperties.SetName(categories,WorkView.L("筛选分类","Category"));
    var title=Ink(WorkView.L("动作与表情","Actions & expressions"),17,"ink",true);
    title.Margin=new Thickness(0,4,0,7);DockChild(title);
    var filters=new DockPanel{Margin=new Thickness(0,0,0,6)};
    DockPanel.SetDock(clear,Dock.Right);filters.Children.Add(clear);filters.Children.Add(categories);filters.Children.Add(query);DockChild(filters);
    var all=feeling326.Select(p=>(id:p.Key,label:Words.English?p.Key:p.Value,group:1,tags:p.Value+" "+p.Key))
        .Concat(StickerEngine.Builtins.Skip(16).Select(t=>(id:t.Id,label:Words.T(t.Name),group:Array.IndexOf(groups,t.Category),tags:t.Name+" "+t.Tags+" "+Words.T(t.Name)))).ToArray();
    var moods=new ComboBox{ItemsSource=all.Select(t=>t.label).ToArray(),SelectedIndex=Array.FindIndex(all,t=>t.id==actionId),MinWidth=90};
    AutomationProperties.SetName(moods,WorkView.L("选中动作","Selected action"));
    var footerBar=new DockPanel{Margin=new Thickness(0,6,0,0)};
    var showPet=LinkR(WorkView.L("桌宠演示","Play on desktop"),()=>{e.Pet.Set("preview",actionId,12,3.5);e.Pet.Sounds.Play(actionId);});
    var replay=LinkR(WorkView.L("重播","Replay"),()=>{plate.Play(actionId);e.Pet.Sounds.Play(actionId);});
    foreach(var link in new[]{showPet,replay}){DockPanel.SetDock(link,Dock.Right);link.Margin=new Thickness(7,0,0,0);footerBar.Children.Add(link);}
    footerBar.Children.Add(moods);DockChild(footerBar,Dock.Bottom);
    var shelf=new System.Windows.Controls.Primitives.UniformGrid{Columns=4,Background=Brushes.Transparent};
    var list=new ScrollViewer{Content=shelf,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Background=Brushes.Transparent,Focusable=false};
    AutomationProperties.SetName(list,title.Text);
    var empty=Ink(WorkView.L("没有匹配项，清除筛选后重试。","No matches. Clear the filters to try again."),13,"muted");
    empty.Margin=new Thickness(0,12,0,0);empty.IsHitTestVisible=false;
    stage.Children.Add(new Grid{Children={list,empty}});
    var tiles=new Dictionary<string,(Button button,MoodChoice choice,Image image)>();
    void Play(){
        if(moods.SelectedIndex<0)return;
        actionId=all[moods.SelectedIndex].id;plate.Play(actionId);e.Pet.Sounds.Play(actionId);
        foreach(var t in tiles)t.Value.choice.Mark(t.Key==actionId);
        if(tiles.TryGetValue(actionId,out var selected))selected.button.BringIntoView();
    }
    moods.SelectionChanged+=(_,_)=>Play();
    void SelectAction(string id){
        int i=Array.FindIndex(all,a=>a.id==id);
        if(i==moods.SelectedIndex)Play();else moods.SelectedIndex=i;
    }
    void Thumbnails(){
        if(!list.IsLoaded||!list.IsVisible)return;
        foreach(var t in tiles){
            var (button,_,image)=t.Value;
            if(image.Source!=null||button.ActualHeight==0)continue;
            double y=button.TranslatePoint(new Point(),list).Y;
            if(y+button.ActualHeight>0&&y<list.ViewportHeight)image.Source=Portraits.Action(t.Key);
        }
    }
    bool restoring=true;
    void Populate(bool initial=false){
        bool wasFiltered=actionSearch!=""||actionGroup!=0;
        actionSearch=query.Text.Trim();actionGroup=categories.SelectedIndex;
        bool filtered=actionSearch!=""||actionGroup!=0;
        if(!wasFiltered&&filtered)actionBeforeFilter=actionOffset;
        double target=initial?actionOffset:filtered?0:actionBeforeFilter;
        clear.Visibility=filtered?Visibility.Visible:Visibility.Collapsed;
        restoring=true;tiles.Clear();shelf.Children.Clear();
        foreach(var entry in all.Where(t=>(actionGroup==0||t.group==actionGroup)&&t.tags.Contains(actionSearch,StringComparison.OrdinalIgnoreCase))){
            var button=Btn("",()=>SelectAction(entry.id));
            button.Style=(Style)FindResource("moodBtn");button.Padding=new Thickness(2,1,2,3);button.Margin=new Thickness(2,1,2,1);
            var image=new Image{Width=58,Height=58,Stretch=Stretch.Uniform};
            RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
            var label=Ink(entry.label,12,"secondary");label.HorizontalAlignment=HorizontalAlignment.Center;
            label.TextWrapping=TextWrapping.NoWrap;label.TextTrimming=TextTrimming.CharacterEllipsis;
            AutomationProperties.SetName(button,entry.label);button.ToolTip=entry.label;button.Tag=entry.id;
            var choice=new MoodChoice(button,image,label);choice.Mark(entry.id==actionId);
            tiles[entry.id]=(button,choice,image);shelf.Children.Add(button);
            button.GotKeyboardFocus+=(_,_)=>{button.BringIntoView();plate.Play(entry.id);};
            button.MouseEnter+=(_,_)=>{if(!restoring&&Mouse.LeftButton==MouseButtonState.Released)plate.Play(entry.id);};
        }
        empty.Visibility=tiles.Count==0?Visibility.Visible:Visibility.Collapsed;
        list.Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{
            if(!list.IsLoaded)return;
            list.ScrollToVerticalOffset(target);list.UpdateLayout();restoring=false;Remember();Thumbnails();
        }));
    }
    void Remember(){
        actionOffset=list.ScrollableHeight>0&&list.VerticalOffset>=list.ScrollableHeight-2?double.PositiveInfinity:list.VerticalOffset;
    }
    list.ScrollChanged+=(_,change)=>{
        if(!restoring&&list.IsLoaded&&list.IsVisible){
            if(double.IsPositiveInfinity(actionOffset)&&(change.ExtentHeightChange!=0||change.ViewportHeightChange!=0))
                list.ScrollToBottom();
            else Remember();
        }
        Thumbnails();
    };
    list.SizeChanged+=(_,_)=>{
        int columns=Math.Max(2,(int)((list.ActualWidth-12)/(Words.English?120:90)));
        if(shelf.Columns==columns)return;
        int rows=(tiles.Count+shelf.Columns-1)/shelf.Columns;
        double rowHeight=rows>0?shelf.ActualHeight/rows:0;
        int first=rowHeight>0?(int)(list.VerticalOffset/rowHeight)*shelf.Columns:0;
        shelf.Columns=columns;
        if(!restoring)list.ScrollToVerticalOffset(double.IsPositiveInfinity(actionOffset)?actionOffset:first/columns*rowHeight);
    };
    stage.PreviewMouseWheel+=(_,a)=>{
        if(categories.IsDropDownOpen||moods.IsDropDownOpen)return;
        list.ScrollToVerticalOffset(list.VerticalOffset-a.Delta*.6);a.Handled=true;
    };
    shelf.PreviewKeyDown+=(_,a)=>{
        if(a.OriginalSource is not Button b)return;
        int index=shelf.Children.IndexOf(b),columns=shelf.Columns;
        int step=columns*Math.Max(1,(int)(list.ViewportHeight/Math.Max(1,b.ActualHeight)));
        int next=a.Key switch{
            Key.End=>tiles.Count-1,Key.Home=>0,Key.Down=>index+columns,Key.Up=>index-columns,
            Key.Left=>index-1,Key.Right=>index+1,Key.PageDown=>index+step,Key.PageUp=>index-step,_=>int.MinValue
        };
        if(next==int.MinValue)return;
        a.Handled=true;
        var item=(Button)shelf.Children[Math.Clamp(next,0,tiles.Count-1)];
        item.Focus();item.BringIntoView();SelectAction((string)item.Tag);
    };
    query.TextChanged+=(_,_)=>Populate();categories.SelectionChanged+=(_,_)=>Populate();
    stage.Loaded+=(_,_)=>Populate(true);
    scroll.VerticalScrollBarVisibility=ScrollBarVisibility.Disabled;
    var host=new Grid();
    var preferences=new ScrollViewer{Content=inspector,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Margin=new Thickness(18,0,0,0)};
    host.ColumnDefinitions.Add(new(){Width=new GridLength(1.25,GridUnitType.Star)});host.ColumnDefinitions.Add(new());
    Grid.SetColumn(preferences,1);host.Children.Add(stage);host.Children.Add(preferences);
    var opts=LinkR(WorkView.L("窗口设置","Window"),()=>{stage.Visibility=Visibility.Collapsed;preferences.Visibility=Visibility.Visible;});
    DockPanel.SetDock(opts,Dock.Right);lookActions.Children.Insert(0,opts);
    var back=LinkR(WorkView.L("返回动作","Back to actions"),()=>{stage.Visibility=Visibility.Visible;preferences.Visibility=Visibility.Collapsed;});
    inspector.Children.Add(back);
    bool? wide=null;
    host.SizeChanged+=(_,args)=>{
        var two=args.NewSize.Width>=680;
        plate.ResizeFor(args.NewSize.Height);
        if(two==wide)return;
        wide=two;stage.Visibility=Visibility.Visible;preferences.Visibility=two?Visibility.Visible:Visibility.Collapsed;
        Grid.SetColumn(preferences,two?1:0);host.ColumnDefinitions[1].Width=two?new GridLength(1,GridUnitType.Star):new GridLength(0);
        back.Visibility=opts.Visibility=two?Visibility.Collapsed:Visibility.Visible;
    };
    scroll.Content=host;

 var side=SegmentR(inspector,"伙伴窗口");var state=Ink("",14,"ink",true);side.Children.Add(state);var bar=new WrapPanel{Margin=new Thickness(0,6,0,4)};side.Children.Add(bar);Button show=null,hide=null;show=Btn("显示",()=>{c.Show();State();});hide=Btn("隐藏",()=>{c.Hide();State();});bar.Children.Add(show);bar.Children.Add(hide);bar.Children.Add(Btn("定位到主屏幕",()=>{c.Locate();State();}));bar.Children.Add(Btn("重新加载",()=>{c.Reload();State();}));var screens=Forms.Screen.AllScreens;var display=new ComboBox{ItemsSource=screens.Select((x,i)=>(Words.English?"Display ":"显示器 ")+$"{i+1}  ·  {x.Bounds.Width} × {x.Bounds.Height}"+(x.Primary?(Words.English?"  ·  Primary":"  ·  主屏"):"")).ToArray(),SelectedIndex=0,MinHeight=36};side.Children.Add(display);side.Children.Add(LinkR("移到所选显示器",()=>{c.MoveMonitor(display.SelectedIndex);State();}));var mode=SegmentR(inspector,"运行模式");var type=new ComboBox{ItemTemplate=Words.English?Words.Options():null,ItemsSource=new[]{"独立智能伙伴","Codex 原生宠物"},SelectedIndex=c.Native?1:0,MinHeight=36};mode.Children.Add(type);mode.Children.Add(Ink("原生宠物的显示由 Codex 的宠物选择器控制。这里不会改动官方设置。",12,"muted"));type.SelectionChanged+=(o,k)=>{c.SetMode(type.SelectedIndex==1);State();};var prior=body;body=SegmentR(inspector,WorkView.L("动作与尺寸","Motion & size"));try{Check("followPointer","靠近时跟随指针");Check("top","桌面置顶",()=>{e.Pet.Topmost=s.Bool("top");});var pass=new CheckBox{Content=Words.T("鼠标穿透 · 可从托盘恢复"),IsChecked=e.Pet.Pass,Margin=new Thickness(2,4,0,4)};pass.Click+=(o,k)=>{if(c.Actual)e.Pet.Through(pass.IsChecked==true);};body.Children.Add(pass);var size=Field("尺寸百分比（40–500）",s.Get("size"));var amplitude=Field("悬浮幅度（0–10 DIP）",s.Get("hoverAmplitude","3"));var speed=Field("播放速度百分比",s.Get("speed"));var sleep=Field("空闲休眠分钟数",s.Get("sleep"));Buttons(("应用偏好",()=>{
    bool Number(TextBox field,int min,int max,out int value){
        if(int.TryParse(field.Text.Trim().TrimEnd('%','％'),out value)&&value>=min&&value<=max)return true;
        field.Focus();field.SelectAll();Note(Words.English?$"Enter a whole number from {min} to {max}.":$"请填写 {min} 到 {max} 之间的整数。");return false;
    }
    if(!Number(size,40,500,out int sz)||!Number(amplitude,0,10,out int amp)||
       !Number(speed,25,200,out int sp)||!Number(sleep,1,240,out int sl))return;
    s.S["size"]=sz;s.S["hoverAmplitude"]=amp;s.S["speed"]=sp;s.S["sleep"]=sl;e.Pet.ApplySize();s.Save();Note("角色偏好已更新");}));}finally{body=prior;}
 void State(){state.Text=Words.T(c.Status);show.IsEnabled=!c.Native&&!c.Actual;hide.IsEnabled=!c.Native&&c.Actual;plate.Sync();
    var desktop=$"{(e.Pet.Accelerated?e.Pet.Mode:e.Pet.StaticLabel())}   ·   {e.Pet.State}   ·   {e.Pet.PoseFPS:0.0} fps"+(e.Pet.Accelerated?$"   ·   {e.Pet.Resolution} px":"")+(e.Pet.DisplayHz>1?$"   ·   {e.Pet.DisplayHz} Hz":"");
    diag.ToolTip=desktop;
    diag.Text=plate.StillPreview is string id?(plate.BasicSample?WorkView.L("基础示例","Sample pose"):WorkView.L("静态预览","Still preview"))+"   ·   "+all.First(t=>t.id==id).label:
        plate.Live?(Words.English?"Cloud Observatory":"云端观景舱")+"   ·   Direct3D 11   ·   "+plate.Resolution+(plate.Fps>0?$"   ·   {plate.Fps:0.0} fps":""):desktop;
 }var clock=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(90)};clock.Tick+=(o,k)=>{if(host.IsVisible)State();};host.Loaded+=(o,k)=>{State();clock.Start();};host.Unloaded+=(o,k)=>clock.Stop();State();}
 internal void Shortcuts326(){body=SegmentR(canvas,"全局快捷键","Ctrl + Alt 加一个按键。留空可禁用单项，隐藏伙伴时仍会监听。");Check("hotkeys","启用全局快捷键",e.Register);Check("ctrlEnter","允许 Ctrl + Enter 兼容发送");var fields=new Dictionary<string,TextBox>();foreach(var a in ShortcutHub.Spec){fields[a.Key]=Field(a.Label,s.Get(a.Key,a.Default));if(e.Keys.Errors.TryGetValue(a.Key,out var reason))body.Children.Add(Ink(Words.English?"Unavailable · "+(reason.Contains("1409")?"Shortcut already in use":reason):"未注册："+reason,12,"warn"));}Buttons(("保存按键",()=>{foreach(var a in ShortcutHub.Spec)s.S[a.Key]=fields[a.Key].Text.Trim();s.Save();e.Register();Select("快捷键");Note(string.IsNullOrWhiteSpace(e.HotErrors)?"快捷键已重新注册":e.HotErrors);}),("恢复默认按键",()=>{if(!e.Ask("恢复快捷键默认值","仅重置七个全局组合键，不影响其他偏好。"))return;foreach(var a in ShortcutHub.Spec)s.S[a.Key]=a.Default;s.Save();e.Register();Select("快捷键");}));}
}}

