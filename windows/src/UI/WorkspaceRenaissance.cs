using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using static Miu.WorkView;

namespace Miu;

sealed partial class Desk
{
    // Capture only during construction. Buttons and fields remain the original instances;
    // their confirmation, cancellation, validation and async result handlers stay attached.
    List<UIElement> SliceSections(string firstTitle, Action build)
    {
        var host = canvas;
        var previous = body;
        var staging = new StackPanel();
        try
        {
            canvas = staging;
            body = SegmentR(staging, firstTitle);
            build();
            var sections = staging.Children.Cast<UIElement>().ToList();
            staging.Children.Clear();
            return sections;
        }
        finally { canvas = host; body = previous; }
    }

    // Content width, not window width: this also works when the outer navigation changes size.
    Grid SliceSplit(UIElement main, UIElement inspector, double share = 1.55, double threshold = 680)
    {
        var grid = new Grid();
        var side = new Border { Child = inspector };
        side.SetResourceReference(Border.BorderBrushProperty, "separator");
        grid.Children.Add(main); grid.Children.Add(side);
        bool? last = null;
        void Arrange(double width)
        {
            bool wide = width >= threshold;
            if (wide == last) return;
            last = wide;
            grid.ColumnDefinitions.Clear(); grid.RowDefinitions.Clear();
            grid.ColumnDefinitions.Add(new() { Width = new GridLength(share, GridUnitType.Star) });
            grid.RowDefinitions.Add(new() { Height = GridLength.Auto });
            if (wide) grid.ColumnDefinitions.Add(new());
            else grid.RowDefinitions.Add(new() { Height = GridLength.Auto });
            Grid.SetColumn(side, wide ? 1 : 0); Grid.SetRow(side, wide ? 0 : 1);
            side.Margin = wide ? new Thickness(20,0,0,0) : new Thickness(0,10,0,0);
            side.Padding = wide ? new Thickness(18,0,0,0) : new Thickness(0,9,0,0);
            side.BorderThickness = wide ? new Thickness(1,0,0,0) : new Thickness(0,1,0,0);
        }
        Arrange(scroll.ViewportWidth);
        grid.SizeChanged += (_, a) => Arrange(a.NewSize.Width);
        return grid;
    }

    static IEnumerable<T> SliceChildren<T>(Panel root) where T : UIElement
    {
        foreach (UIElement child in root.Children)
        {
            if (child is T value) yield return value;
            if (child is Panel panel)
                foreach (var nested in SliceChildren<T>(panel)) yield return nested;
        }
    }

    static T SliceMove<T>(T element) where T : FrameworkElement
    {
        if (element.Parent is Panel panel) panel.Children.Remove(element);
        return element;
    }

    static WrapPanel SliceActions(Panel from, params string[] labels)
    {
        var row = new WrapPanel { Margin = new Thickness(0,4,0,6) };
        foreach (var btn in SliceChildren<Button>(from).Where(b => labels.Contains(b.Content as string)).ToArray())
            row.Children.Add(SliceMove(btn));
        return row;
    }

    internal void WorkspaceR(string sub)
    {
        switch (sub)
        {
            case "Codex": SliceCodex(); break;
            case "电脑操作": ComputerPage(); break;
            case "屏幕视觉": SliceScreen(); break;
            case "文件": SliceFiles(); break;
            case "浏览器": SliceBrowser(); break;
            default: throw new ArgumentOutOfRangeException(nameof(sub), sub, "未知的工作空间页");
        }
    }

    void SliceCodex()
    {
        var taskPane=new StackPanel{Margin=new Thickness(0,6,0,0)};
        var task=new StackPanel();taskPane.Children.Add(Pane(task,18));
        var title=new DockPanel();task.Children.Add(title);
        var terminal=Text("Codex CLI",12,"muted");DockPanel.SetDock(terminal,Dock.Right);title.Children.Add(terminal);
        title.Children.Add(Text(L("独立开发任务","New coding task"),19));
        var intro=Text(L("在选定的项目中启动独立终端，由 Codex 确认需要审批的操作。","Run in a separate terminal inside your project. Codex handles its own approvals."),13,"secondary",true);
        intro.Margin=new Thickness(0,5,0,16);task.Children.Add(intro);
        var project=new DockPanel();task.Children.Add(project);
        var root=Text("",13,"secondary");root.Margin=new Thickness(9,0,0,0);
        void ShowProject(){
            root.Text=string.IsNullOrEmpty(e.PC.Root)?L("尚未选择文件夹","No folder selected"):e.PC.Root;
            root.ToolTip=e.PC.Root;
        }
        var browse=Command(L("选择项目","Choose project"),"\uE8B7",()=>{
            try{PickRoot();ShowProject();}catch(Exception ex){Note(WorkError(ex));}
        },"uiButton");
        project.Children.Add(browse);project.Children.Add(root);ShowProject();
        var editor=Input(L("独立任务草稿","Task draft"),L("描述需要完成的改动和验收要求…","Describe the changes and how to verify them…"));
        editor.AcceptsReturn=true;editor.TextWrapping=TextWrapping.Wrap;editor.VerticalContentAlignment=VerticalAlignment.Top;
        editor.MinHeight=126;editor.MaxHeight=236;editor.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
        editor.Margin=new Thickness(0,12,0,12);task.Children.Add(editor);
        var footerBar=new DockPanel();task.Children.Add(footerBar);
        var submit=Command(L("提交给 Codex","Send to Codex"),"\uE74A",()=>{
            if(string.IsNullOrWhiteSpace(editor.Text))return;
            if(s.Get("grantLevel")!="高级 Agent"){Note(L("「设置 › 高级」中已限制独立开发任务。","Independent tasks are disabled in Settings › Advanced."));return;}
            try{
                if(string.IsNullOrEmpty(e.PC.Root)){PickRoot();ShowProject();if(string.IsNullOrEmpty(e.PC.Root))return;}
                e.Agent=e.PC.StartCodex(editor.Text);
                Note(L("已启动独立终端","Started a separate terminal")+"  ·  PID "+e.Agent.Id);
            }catch(OperationCanceledException){Note(L("已取消","Cancelled"));}catch(Exception ex){Note(WorkError(ex));}
        },"primaryBtn");
        var stop=Command(L("停止任务","Stop task"),"\uE71A",()=>e.Dispatch("stop"),"uiButton");
        foreach(var b in new[]{submit,stop}){DockPanel.SetDock(b,Dock.Right);footerBar.Children.Add(b);}
        footerBar.Children.Add(Text(L("在独立终端中运行","Runs in a separate terminal"),12,"muted"));
        BindTask326(editor,submit);
        void ButtonsState(){
            bool running=e.Agent is {HasExited:false};
            submit.IsEnabled=!running&&!string.IsNullOrWhiteSpace(editor.Text);
            stop.Visibility=running?Visibility.Visible:Visibility.Collapsed;
            submit.Visibility=running?Visibility.Collapsed:Visibility.Visible;
        }
        editor.TextChanged+=(_,_)=>ButtonsState();
        var other=SegmentR(taskPane,"");
        void Shortcut(string name,string help,string glyph,Action open){
            var row=new DockPanel{Margin=new Thickness(0,5,0,5)};
            var icon=WorkView.Icon(glyph,19,"brand");icon.Margin=new Thickness(4,0,14,0);row.Children.Add(icon);
            var arrow=WorkView.Icon("\uE76C",12,"muted");DockPanel.SetDock(arrow,Dock.Right);row.Children.Add(arrow);
            var copy=new StackPanel();copy.Children.Add(Text(name,14));copy.Children.Add(Text(help,12,"muted",true));row.Children.Add(copy);
            var button=Btn("",open);button.Content=row;button.Style=(Style)FindResource("auxBtn");
            button.HorizontalContentAlignment=HorizontalAlignment.Stretch;button.Margin=new Thickness(0,3,0,0);
            AutomationProperties.SetName(button,name);other.Children.Add(button);
        }
        Shortcut(L("本机只读任务","Read-only task"),L("使用本机 Codex 登录，查看项目或询问代码。","Use your local Codex sign-in to explore a project."),"\uE8A1",e.OpenLocalCodex);
        Shortcut(L("任务与成果","Tasks and results"),L("管理独立任务，查看执行记录和生成的文件。","Manage tasks, review logs and open output files."),"\uE8B7",()=>e.OpenTask326("",false));
        var inspector=new StackPanel();
        var pane=SegmentR(inspector,L("本机会话","Local sessions"));
        var notice=Text("",13,"secondary",true);pane.Children.Add(notice);
        var choice=new WorkspaceSessionChoice();var pick=choice.Box;
        pick.SelectionChanged+=(_,_)=>pick.ToolTip=choice.Description;
        AutomationProperties.SetName(pick,L("绑定会话","Select session"));pane.Children.Add(pick);
        var commands=new WrapPanel{Margin=new Thickness(0,7,0,8)};pane.Children.Add(commands);
        var bind=Btn("绑定",()=>choice.Bind(id=>{e.Monitor.Follow=false;e.Monitor.Select(id);}));
        commands.Children.Add(bind);
        commands.Children.Add(Btn("自动跟随",()=>{e.Monitor.Follow=true;e.Monitor.Refresh();}));
        commands.Children.Add(Btn("查看执行日志",()=>e.Dispatch("monitor")));
        pane.Children.Add(LinkR(L("选择日志文件夹  ›","Choose logs folder  ›"),()=>{var path=Folder();if(path!=null)e.SetSource(path);}));
        var snapshot=Text("",13,"secondary",true);snapshot.MaxHeight=148;snapshot.TextTrimming=TextTrimming.CharacterEllipsis;pane.Children.Add(snapshot);
        RuleR(inspector);
        var feed=SegmentR(inspector,"最近事件");
        var latest=Text("",13,"secondary",true);feed.Children.Add(latest);
        feed.Children.Add(LinkR("查看活动与详情  ›",()=>Select("活动")));
        Session[] seenCatalog=null;Frame seenFrame=null;Monitor seenMonitor=null;
        void Update()
        {
            ButtonsState();
            var monitor=e.Monitor;var frame=monitor.Latest;var catalog=monitor.Catalog;
            bool changed=seenMonitor!=monitor;
            if(!pick.IsDropDownOpen&&(changed||seenCatalog!=catalog)){
                choice.Load(catalog,frame?.Pick?.Id,keepSelection:!changed);seenCatalog=catalog;
                bind.Visibility=pick.Visibility=catalog.Length==0?Visibility.Collapsed:Visibility.Visible;
                notice.Text=catalog.Length==0?L("还没有找到会话。打开 Codex 后，MIU 会在这里显示本机进度。","No sessions yet. Start Codex to see local progress here."):"";
            }
            if(catalog.Length>0)notice.Text=Words.English?(monitor.Follow?"Auto-follow":"Manual")+"  ·  "+catalog.Length+" local sessions":(monitor.Follow?"自动跟随":"手动绑定")+"  ·  "+catalog.Length+" 个本机会话";
            if(!changed&&seenFrame==frame)return;
            seenMonitor=monitor;seenFrame=frame;
            snapshot.Visibility=frame?.Pick==null?Visibility.Collapsed:Visibility.Visible;
            snapshot.Text=frame?.Pick==null?"":frame.Pick.Name+"\n"+string.Join("   ·   ",new[]{Words.T(frame.Phase),frame.Model}.Where(x=>!string.IsNullOrWhiteSpace(x)))+"\n"+frame.Cwd;
            if(frame?.Pick!=null&&!string.IsNullOrWhiteSpace(frame.Current))snapshot.Text+="\n"+Data.Short(frame.Current,100);
            if(frame?.Pick!=null&&frame.Tok)snapshot.Text+=Words.English?$"\nInput {frame.I:N0}  /  Output {frame.O:N0}  /  Cached {frame.C:N0}":$"\n输入 {frame.I:N0}  /  输出 {frame.O:N0}  /  缓存 {frame.C:N0}";
            if(frame?.Pick!=null&&!string.IsNullOrEmpty(frame.Db))snapshot.Text+="\n"+frame.Db;
            snapshot.ToolTip=snapshot.Text;
            latest.Text=frame?.Rows?.Length>0?string.Join("\n",frame.Rows.TakeLast(5).Reverse().Select(x=>x.Clock+"   "+Data.Short(x.Title,54)+(string.IsNullOrWhiteSpace(x.Body)?"":"\n"+Data.Short(x.Body,88)))):L("会话开始后，这里会显示最近的操作。","Recent actions will appear here when a session starts.");
        }
        var split=SliceSplit(taskPane,inspector,1.55,720);
        var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
        timer.Tick+=(_,_)=>Update();
        split.IsVisibleChanged+=(_,_)=>{if(split.IsVisible){Update();timer.Start();}else timer.Stop();};
        split.Unloaded+=(_,_)=>timer.Stop();
        Update();canvas.Children.Add(split);
    }

    TextBlock PreviewDestination(bool image){
        string host;
        try{host=e.AI.Base().Host+"  ·  "+s.Model(image?"vision":"files");}
        catch{host=L("请先设置模型","Choose a model first");}
        var note=Text((image?L("发送当前预览图至  ","Sends the preview image to  "):L("发送预览文字（最多 6,000 字符）至  ","Sends up to 6,000 preview characters to  "))+host,12,"muted",true);
        note.Margin=new Thickness(2,4,0,5);return note;
    }

    void SliceScreen()
    {
        var parts = SliceSections("捕获范围", Screen);
        var scope = (Panel)parts[0]; var tools = (Panel)parts[1];
        var img = SliceMove(SliceChildren<Image>(scope).Single());
        img.Height = 255; img.Stretch = Stretch.Uniform;
        var face = new StackPanel(); var stage = SegmentR(face,"画面预览");
        var well = new Grid(); var empty = Ink("尚无画面。捕获屏幕，或选择一张设计稿。",13,"muted");
        empty.HorizontalAlignment = HorizontalAlignment.Center; well.Children.Add(empty); well.Children.Add(img);
        well.SetResourceReference(Panel.BackgroundProperty,"surface2"); stage.Children.Add(well);
        void ShowEmpty() => empty.Visibility = img.Source == null ? Visibility.Visible : Visibility.Collapsed;
        // Screen() retains shot across navigation; put the exact same bytes back in view before send.
        if (shot != null) { using var ms = new MemoryStream(shot); var b = BitmapFrame.Create(ms,BitmapCreateOptions.None,BitmapCacheOption.OnLoad); b.Freeze(); img.Source = b; }
        ShowEmpty();
        var commands = SliceActions(tools,"本地捕获","选择设计稿","清除预览");
        commands.AddHandler(Button.ClickEvent,new RoutedEventHandler((_,_)=>ShowEmpty())); stage.Children.Add(commands);
        tools.Children.Add(PreviewDestination(true));
        var rail = new StackPanel(); rail.Children.Add(scope); rail.Children.Add(tools);
        canvas.Children.Add(SliceSplit(face,rail,1.5));
    }

    void SliceFiles()
    {
        var parts = SliceSections("在所选目录中查找", FilePage);
        var search = (Panel)parts[0]; var operations = (Panel)parts[1];
        var found = SliceChildren<TextBox>(operations).FirstOrDefault(t=>t.IsReadOnly);
        search.Children.Add(SliceActions(operations,"搜索 / 统计","重复素材"));
        if (found != null)
        {
            // Keep the original result control: single-file tools and batch planning have separate outputs.
            var parent = (Panel)found.Parent; int index = parent.Children.IndexOf(found);
            if (index > 0 && parent.Children[index-1] is TextBlock label) search.Children.Add(SliceMove(label));
            search.Children.Add(SliceMove(found));
            search.Children.Add(SliceActions(operations,"分析已预览文字"));
            search.Children.Add(PreviewDestination(false));
        }
        canvas.Children.Add(SliceSplit(search,operations,1.35));
        foreach (var rest in parts.Skip(2)) { RuleR(canvas); canvas.Children.Add(rest); }
    }

    void SliceBrowser()
    {
        var pane=new StackPanel{Margin=new Thickness(0,6,0,0)};
        var start=new StackPanel();pane.Children.Add(Pane(start,20));
        var title=new DockPanel();var globe=WorkView.Icon("\uE774",21,"brand");globe.Margin=new Thickness(0,0,10,0);title.Children.Add(globe);
        title.Children.Add(Text(L("独立浏览器","Separate browser"),19));start.Children.Add(title);
        var hint=Text(L("访问网站、搜索内容，或读取当前网页的文字。","Browse the web, search or read the text of a page."),13,"secondary",true);
        hint.Margin=new Thickness(0,8,0,15);start.Children.Add(hint);
        var url=Input(L("网址或搜索词","Web address or search"),L("输入网址或搜索内容","Search or enter an address"));
        url.Height=41;start.Children.Add(url);
        void Visit()=>new Browser(e,url.Text).Show();
        url.KeyDown+=(_,k)=>{if(k.Key==System.Windows.Input.Key.Enter){k.Handled=true;Visit();}};
        var open=Command(L("打开独立浏览器","Open browser"),"\uE8A7",Visit,"primaryBtn");
        open.Margin=new Thickness(0,14,0,0);open.HorizontalAlignment=HorizontalAlignment.Right;start.Children.Add(open);
        var info=new StackPanel();var profile=SegmentR(info,L("浏览资料","Your browser profile"));
        profile.Children.Add(Text(L("网页和登录状态保存在 MIU 的独立目录。下载时可选择保存位置。","Browsing data and sign-ins stay in a separate MIU profile. Choose where to save downloads."),13,"secondary",true));
        RuleR(info);var keys=SegmentR(info,L("快捷键","Shortcuts"));
        foreach(var item in new[]{("Ctrl + L",L("定位地址栏","Focus address bar")),("Ctrl + T",L("新建标签页","New tab")),("Ctrl + W",L("关闭标签页","Close tab")),("F5",L("重新加载","Reload"))}){
            var row=new DockPanel{Margin=new Thickness(0,3,0,3)};
            var shortcut=Text(item.Item1,12,"muted");DockPanel.SetDock(shortcut,Dock.Right);row.Children.Add(shortcut);
            row.Children.Add(Text(item.Item2,13,"secondary"));keys.Children.Add(row);
        }
        canvas.Children.Add(SliceSplit(pane,info));
    }
}

// WPF must receive actual strings: the shell's collapsed and popup templates may differ.
// Bind against the exact immutable menu snapshot, never an index in Monitor.Catalog after a refresh.
sealed class WorkspaceSessionChoice
{
    internal readonly ComboBox Box = new(){ Margin=new Thickness(0,8,0,4) };
    Session[] displayed=Array.Empty<Session>();
    string SelectedId => Box.SelectedIndex >= 0 && Box.SelectedIndex < displayed.Length ? displayed[Box.SelectedIndex].Id : null;
    internal string Description => SelectedId is string id ? displayed[Box.SelectedIndex].Name + "\n" + id : L("暂无可绑定会话","No available sessions");
    static string ShortId(string id) => id.Length<=8?id:id[^8..];
    static string Caption(Session x) => string.IsNullOrWhiteSpace(x.Title) ? L("未命名会话","Untitled session") : Data.Short(x.Title,15);
    internal void Load(Session[] catalog,string activeId,bool keepSelection)
    {
        string previous=keepSelection?SelectedId:null;
        displayed=catalog;
        var labels=catalog.Select(x=>Caption(x)+"  ·  "+ShortId(x.Id)).ToArray();
        foreach(var group in Enumerable.Range(0,labels.Length).GroupBy(i=>labels[i]).Where(g=>g.Count()>1).ToArray())
            foreach(var i in group)labels[i]=Caption(catalog[i])+"  ·  "+catalog[i].Id;
        Box.ItemsSource=labels;
        int index=Array.FindIndex(catalog,x=>x.Id==previous);
        if(index<0)index=Array.FindIndex(catalog,x=>x.Id==activeId);
        Box.SelectedIndex=index>=0?index:catalog.Length==0?-1:0;
    }
    internal void Bind(Action<string> select){if(SelectedId is string id)select(id);}
}