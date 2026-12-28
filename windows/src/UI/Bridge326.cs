using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using static Miu.WorkView;

namespace Miu;
/// Engine can keep this view open across turns. Close releases UI subscriptions only.
public sealed class Bridge326 : Window
{
    readonly CodexBridge326 bridge;
    readonly ListBox tasks = new(), files = new(), picks = new();
    readonly TextBox filter = new(), prompt = new(), log = new();
    readonly ComboBox skills = new();
    readonly CheckBox creative = new()
    {
        Content = L("智能创作","Creative mode")
    };
    readonly TextBlock title = new(), state = new(), note = new(), scope = new(), skillHint = new(), resultLabel = new();
    readonly Image preview = new()
    {
        MaxHeight = 320,
        Stretch = Stretch.Uniform,
        StretchDirection = StretchDirection.DownOnly
    };
    readonly TabControl tabs = new();
    sealed record Pick(string Path, bool Folder = false);
    readonly List<Pick> selected = new();
    bool sendSnapshotImages;
    readonly DispatcherTimer timer;
    readonly List<Button> draftOnly = new();
    readonly Dictionary<string, string> drafts = new();
    readonly Button send, stop, refreshSkills;
    readonly StackPanel fileChanges = new() { Visibility=Visibility.Collapsed };
    BridgeApproval326 currentChange;
    string snapshotImage = null;
    string key = "", rendered = "", skillKey = "";
    bool busy, listSync;
    string filesFor = "";
    int dirty = 1;
    bool shut;
    static void Name(FrameworkElement v, string n)
    {
        AutomationProperties.SetName(v, n);
    }

    static TextBlock Label(string t, double size = 14)
    {
        var label = Text(t,size,size>=16?"ink":"secondary",true);
        label.Margin = new Thickness(0,4,0,8);
        return label;
    }

    static Button Btn(string t, Action click)
    {
        var b = new Button
        {
            Content = t,
            Padding = new Thickness(10, 5, 10, 5),
            Margin = new Thickness(0, 4, 6, 4),
            MinHeight = 32
        };
        b.SetResourceReference(StyleProperty,"uiButton");
        b.Click += (o, e) => click();
        Name(b, t);
        return b;
    }

    static ScrollViewer Scroll(UIElement content) => new()
    {
        Content = content,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        Padding = new Thickness(8)
    };
    public static Bridge326 Open(CodexBridge326 bridge, Window owner = null, string initialPrompt = null, bool creative = false) =>
        Open(bridge, owner, initialPrompt, creative, null);

    // The caller supplies only originals explicitly selected in the creative view, in selection order.
    public static Bridge326 Open(CodexBridge326 bridge, Window owner, string initialPrompt, bool creative, IReadOnlyList<string> selectedAttachmentPaths)
    {
        var w = new Bridge326(bridge, initialPrompt, creative, selectedAttachmentPaths);
        if (owner?.IsVisible == true)
            w.Owner = owner;
        w.Show();
        return w;
    }

    public Bridge326(CodexBridge326 bridge, string initialPrompt = null, bool creativeMode = false) : this(bridge, initialPrompt, creativeMode, null) { }

    public Bridge326(CodexBridge326 bridge, string initialPrompt, bool creativeMode, IReadOnlyList<string> selectedAttachmentPaths)
    {
        this.bridge = bridge ?? throw new ArgumentNullException(nameof(bridge));
        Title = L("MIU · Codex 任务","Codex tasks · MIU");
        if (Application.Current?.Windows.OfType<Desk>().FirstOrDefault() is {} desk) Resources = desk.Resources;
        Width = Math.Min(998,SystemParameters.WorkArea.Width-24);
        Height = Math.Min(754,SystemParameters.WorkArea.Height-24);
        MinWidth = 540;
        MinHeight = 480;
        FontFamily = new FontFamily("Segoe UI Variable Text, Microsoft YaHei UI, Segoe UI");
        FontSize = 14;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        var shell = new Grid();
        var railCol = new ColumnDefinition
        {
            Width = new GridLength(204)
        };
        shell.ColumnDefinitions.Add(railCol);
        shell.ColumnDefinitions.Add(new ColumnDefinition());
        shell.Margin = new Thickness(12,0,5,12);
        Desk.StickerWindow(this,shell);
        var sidebar = new DockPanel
        {
            LastChildFill = true
        };
        shell.Children.Add(Pane(sidebar,2));
        var top = new StackPanel
        {
            Margin = new Thickness(12, 16, 12, 8)
        };
        DockPanel.SetDock(top, Dock.Top);
        sidebar.Children.Add(top);
        top.Children.Add(Label(L("任务簿","Tasks"), 18));
        top.Children.Add(Btn(L("＋ 新任务","＋ New task"), () => Switch("")));
        Name(filter, L("查询任务","Find a task"));
        top.Children.Add(Label(L("查找任务或线程","Find task or thread"), 12));
        top.Children.Add(filter);
        filter.TextChanged += (o, e) => FillList();
        tasks.Margin = new Thickness(8);
        tasks.BorderThickness = new Thickness(0);
        foreach(var list in new[]{tasks,picks,files}){
            list.Background = Brushes.Transparent;
            list.BorderThickness = new Thickness(0);
            list.SetResourceReference(ForegroundProperty,"ink");
        }
        tasks.DisplayMemberPath = nameof(BridgeTask326.Title);
        filter.Tag = L("搜索任务","Search tasks");
        tasks.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        ScrollViewer.SetHorizontalScrollBarVisibility(tasks, ScrollBarVisibility.Disabled);
        Name(tasks, L("本地任务","Local tasks"));
        tasks.SelectionChanged += (o, e) =>
        {
            if (!listSync && tasks.SelectedItem is BridgeTask326 t && key != t.Key)
                Switch(t.Key);
        };
        sidebar.Children.Add(tasks);
        var right = new DockPanel
        {
            Margin = new Thickness(20, 16, 16, 12)
        };
        Grid.SetColumn(right, 1);
        shell.Children.Add(right);
        var heading = new StackPanel();
        DockPanel.SetDock(heading, Dock.Top);
        right.Children.Add(heading);
        title.FontSize = 24;
        title.FontWeight = FontWeights.SemiBold;
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        heading.Children.Add(title);
        state.SetResourceReference(TextBlock.ForegroundProperty,"secondary");
        state.Margin = new Thickness(0, 4, 0, 12);
        state.TextWrapping = TextWrapping.Wrap;
        heading.Children.Add(state);
        var foot = new StackPanel();
        DockPanel.SetDock(foot, Dock.Bottom);
        right.Children.Add(foot);
        note.TextWrapping = TextWrapping.Wrap;
        note.SetResourceReference(TextBlock.ForegroundProperty,"secondary");
        note.MaxHeight = 60;
        note.Margin = new Thickness(0, 8, 0, 0);
        Name(note, L("操作反馈","Status"));
        foot.Children.Add(fileChanges);
        foot.Children.Add(note);
        var bar = new WrapPanel();
        foot.Children.Add(bar);
        send = Btn(L("开始任务","Start task"), () => Run(Submit));
        send.SetResourceReference(StyleProperty,"primaryBtn");
        prompt.TextChanged += (_,_)=>UpdateSend();
        send.ToolTip = "Ctrl + Enter";
        bar.Children.Add(send);
        stop = Btn(L("中断本轮","Stop turn"), () => Run(() => bridge.InterruptAsync(key)));
        bar.Children.Add(stop);
        bar.Children.Add(Btn(L("刷新任务","Refresh"), () => Run(async () =>
        {
            await bridge.QueryAsync(filter.Text);
            if (key != "")
                await bridge.RefreshAsync(key);
            Paint();
        })));
        tabs.SetResourceReference(StyleProperty,"workTabs");
        right.Children.Add(tabs);
        var write = new StackPanel();
        tabs.Items.Add(new TabItem { Header = L("任务要求","Brief"), Content = Scroll(write) });
        write.Children.Add(Label(L("这次要完成什么？","What should Codex do?"), 18));
        prompt.AcceptsReturn = true;
        prompt.Tag = L("描述任务、要求和预期结果…","Describe the task and expected result…");
        prompt.VerticalContentAlignment = VerticalAlignment.Top;
        prompt.MinHeight = 105;
        prompt.MaxHeight = 180;
        prompt.TextWrapping = TextWrapping.Wrap;
        prompt.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        prompt.Padding = new Thickness(8);
        Name(prompt, L("任务要求","Brief"));
        write.Children.Add(prompt);
        creative.Margin = new Thickness(0, 10, 0, 2);
        write.Children.Add(creative);
        write.Children.Add(Label(L("创作可直接用文字描述，也可选择 Codex 当前发现的 Skill。","Describe the task in your own words, or choose a skill."), 12));
        var choose = new WrapPanel();
        write.Children.Add(choose);
        skills.MinWidth = 144;
        skills.MaxWidth = 250;
        skills.Margin = new Thickness(0, 4, 6, 4);
        Name(skills, L("选择 Skill","Select a skill"));
        choose.Children.Add(skills);
        skills.SelectionChanged += (o, e) => skillHint.Text = skills.SelectedItem is BridgeSkill326 sk ? sk.Description : L("由 Codex 按任务判断","Let Codex choose a skill");
        refreshSkills = Btn(L("发现 Skills","Find skills"), () => Run(Discover));
        choose.Children.Add(refreshSkills);
        skillHint.TextWrapping = TextWrapping.Wrap;
        skillHint.SetResourceReference(TextBlock.ForegroundProperty,"secondary");
        write.Children.Add(skillHint);
        write.Children.Add(Label(L("项目与素材","Project and files"), 17));
        scope.TextWrapping = TextWrapping.Wrap;
        scope.SetResourceReference(TextBlock.ForegroundProperty,"secondary");
        write.Children.Add(scope);
        var selectBar = new WrapPanel();
        write.Children.Add(selectBar);
        void SelectButton(string name, Action cb)
        {
            var b = Btn(name, cb);
            selectBar.Children.Add(b);
            draftOnly.Add(b);
        }

        SelectButton(L("选择文件","Choose files"), PickFiles);
        SelectButton(L("选择文件夹","Choose folder"), PickFolder);
        SelectButton(L("移除所选","Remove selected"), () =>
        {
            if (picks.SelectedIndex >= 0)
            {
                selected.RemoveAt(picks.SelectedIndex);
                ShowPicks();
            }
        });
        picks.MaxHeight = 90;
        Name(picks, L("所选素材","Selected files"));
        write.Children.Add(picks);
        write.Children.Add(Btn(L("附上参考图…","Attach reference…"), () => Run(async () =>
        {
            if (key == "")
            {
                var original = new OpenFileDialog { Title = L("添加参考图","Add reference image"), Filter = "图片|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff" };
                if (original.ShowDialog(this) == true) { selected.Add(new Pick(original.FileName)); ShowPicks(); }
                return;
            }
            string root = Path.Combine(bridge.Read(key).Workspace, "inputs");
            var dlg = new OpenFileDialog { InitialDirectory = root, Title = L("从快照选择本轮参考图","Choose an image from this snapshot"), Filter = "图片|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff" };
            if (dlg.ShowDialog(this) == true)
            {
                snapshotImage = BridgePaths326.FileIn(root, dlg.FileName) ?? throw new IOException(L("只能选择当前任务快照中的图片。","Select an image from the current task snapshot."));
                note.Text = L("本轮将附上：","Image for this turn · ") + Path.GetFileName(snapshotImage);
            }
            await Task.CompletedTask;
        })));
        var live = new DockPanel
        {
            Margin = new Thickness(8)
        };
        tabs.Items.Add(new TabItem { Header = L("运行记录","Activity"), Content = live });
        var help = Label(L("此处按轮次显示回复、命令和工具返回。","Responses, commands and tool results by turn."), 12);
        DockPanel.SetDock(help, Dock.Top);
        live.Children.Add(help);
        log.IsReadOnly = true;
        log.VerticalContentAlignment = VerticalAlignment.Top;
        log.Tag = L("任务运行后会在这里更新。","Updates will appear here when the task starts.");
        log.TextWrapping = TextWrapping.Wrap;
        log.AcceptsReturn = true;
        log.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        log.BorderThickness = new Thickness(0);
        Name(log, L("本任务运行记录","Activity for this task"));
        live.Children.Add(log);
        var res = new StackPanel();
        tabs.Items.Add(new TabItem { Header = L("成果","Results"), Content = Scroll(res) });
        resultLabel.TextWrapping = TextWrapping.Wrap;
        resultLabel.Text = L("开始任务后在这里查看实际写入的文件。","Files saved by this task will appear here.");
        res.Children.Add(resultLabel);
        var rb = new WrapPanel();
        res.Children.Add(rb);
        rb.Children.Add(Btn(L("读取成果","Refresh files"), () => Run(LoadFiles)));
        rb.Children.Add(Btn(L("打开成果目录","Open folder"), () => Run(() =>
        {
            if (key == "")
                throw new IOException(L("请先创建任务。","Create a task first."));
            var dir = BridgePaths326.Local(bridge.Read(key).Results);
            if (!Directory.Exists(dir))
                throw new IOException(L("成果目录不存在。","Results folder not found."));
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe")) { UseShellExecute = false, ArgumentList = { dir } });
            return Task.CompletedTask;
        })));
        files.MaxHeight = 150;
        Name(files, L("已存在的成果文件","Saved files"));
        res.Children.Add(files);
        files.SelectionChanged += (o, e) => Preview();
        res.Children.Add(preview);
        tabs.SelectionChanged += (o, e) =>
        {
            if (e.Source == tabs && tabs.SelectedIndex == 2 && !busy)
                Run(LoadFiles);
        };
        var conn = new StackPanel();
        tabs.Items.Add(new TabItem { Header = L("连接","Connection"), Content = Scroll(conn) });
        conn.Children.Add(Label(L("独立 Codex 环境","Dedicated Codex environment"), 18));
        conn.Children.Add(Label(L("首次使用可在官方 CLI 登录此工作台的独立账户环境。原有 Codex 会话不会被接入。连接失败时可打开交互终端，在相同素材快照中新建手动任务。","Sign in with the official CLI. Your existing conversations stay separate. If the connection fails, open a terminal to work with the same files.")));
        conn.Children.Add(Btn(L("选择本机 Skills 目录","Choose skills folder"), () => Run(async () =>
        {
            var dlg = new OpenFolderDialog
            {
                Title = L("选择允许 Codex 发现的 skills 目录","Choose the skills folder Codex can use")
            };
            if (dlg.ShowDialog(this) == true)
            {
                await bridge.SelectSkillLibraryAsync(dlg.FolderName);
                note.Text = L("目录已交给 Codex。返回任务要求，点击发现 Skills。","Folder added. Go to Brief and select Find skills.");
            }
        })));
        conn.Children.Add(Btn(L("打开官方登录","Sign in to Codex"), () => Run(() =>
        {
            bridge.OpenLogin();
            return Task.CompletedTask;
        })));
        conn.Children.Add(Btn(L("打开交互 CLI","Open terminal"), () => Run(async () =>
        {
            var list = selected.ToArray();
            await Prepare(list);
            if (shut) return;
            bridge.OpenCli(key);
            note.Text = L("已打开独立交互终端。请在终端内提交指令。","Terminal opened. Enter your instructions there.");
        })));
        timer = new DispatcherTimer(TimeSpan.FromMilliseconds(180), DispatcherPriority.Background, (o, e) =>
        {
            if (Interlocked.Exchange(ref dirty, 0) != 0)
                Paint();
        }, Dispatcher);
        bridge.Changed += Change;
        Closed += (o, e) =>
        {
            shut = true;
            timer.Stop();
            bridge.Changed -= Change;
            foreach (var t in bridge.Query())
                foreach (var a in bridge.Approvals(t.Key))
                    bridge.Decide(t.Key, a.RequestId, false);
        };
        SizeChanged += (o, e) =>
        {
            railCol.Width = new GridLength(ActualWidth < 710 ? 128 : 204);
            right.Margin = new Thickness(ActualWidth < 710 ? 10 : 20, 12, 12, 8);
        };
        PreviewKeyDown += (o, e) =>
        {
            if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control && send.IsEnabled)
            {
                e.Handled = true;
                Run(Submit);
            }
        };
        prompt.Text = initialPrompt ?? "";
        creative.IsChecked = creativeMode;
        Switch("");
        if (selectedAttachmentPaths != null)
        {
            // Copy the caller's list, never open/enumerate files while prefilling a draft.
            foreach (var path in selectedAttachmentPaths) selected.Add(new Pick(path));
            ShowPicks();
        }
    }

    void Change(string _) => Interlocked.Exchange(ref dirty, 1);
    void ShowPicks()
    {
        picks.ItemsSource = null;
        picks.ItemsSource = selected.Select((p, i) => $"{i+1:D2}   {p.Path ?? L("（路径缺失）","(Missing path)")}").ToArray();
        picks.Visibility = selected.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    void PickFiles()
    {
        var dlg = new OpenFileDialog
        {
            Multiselect = true,
            Title = L("选择要复制到任务的文件","Choose files to copy into this task")
        };
        if (dlg.ShowDialog(this) == true)
        {
            foreach (var f in dlg.FileNames)
                if (!selected.Any(p => StringComparer.OrdinalIgnoreCase.Equals(p.Path, f)))
                    selected.Add(new Pick(f));
            ShowPicks();
        }
    }

    void PickFolder()
    {
        var dlg = new OpenFolderDialog
        {
            Title = L("选择要复制到任务的项目文件夹","Choose a project folder to copy into this task")
        };
        if (dlg.ShowDialog(this) == true && !selected.Any(p => StringComparer.OrdinalIgnoreCase.Equals(p.Path, dlg.FolderName)))
        {
            selected.Add(new Pick(dlg.FolderName, true));
            ShowPicks();
        }
    }

    void FillList()
    {
        listSync = true;
        try
        {
            var all = bridge.Query(filter.Text ?? "", false).Reverse().ToArray();
            tasks.ItemsSource = all;
            tasks.SelectedItem = all.FirstOrDefault(s => s.Key == key);
        }
        finally
        {
            listSync = false;
        }
    }

    void Switch(string next)
    {
        if (busy)
            return;
        if (next == "" && key == "" && title.Text != "")
        {
            drafts.Remove("");
            prompt.Clear();
        }

        drafts[key] = prompt.Text;
        key = next;
        sendSnapshotImages = false;
        snapshotImage = null;
        prompt.Text = drafts.GetValueOrDefault(next, "");
        skills.Items.Clear();
        skills.Items.Add(L("自动路由","Automatic"));
        skills.SelectedIndex = 0;
        skillKey = "";
        selected.Clear();
        ShowPicks();
        rendered = "";
        log.Clear();
        files.Items.Clear();
        preview.Source = null;
        note.Text = "";
        tabs.SelectedIndex = 0;
        Paint();
        if (key != "" && bridge.Read(key).ThreadId != "" && bridge.Read(key).Entries.Length == 0)
            Run(() => bridge.RefreshAsync(key));
    }

    async void Run(Func<Task> work)
    {
        if (busy || shut)
            return;
        busy = true;
        Paint();
        try
        {
            await work();
        }
        catch (Exception e)
        {
            note.Text = e.Message;
            note.ToolTip = e.Message;
        }
        finally
        {
            busy = false;
            if (!shut)
                Paint();
        }
    }

    async Task Prepare(Pick[] list)
    {
        if (key != "")
            return;
        var text = prompt.Text.Trim();
        if (text == "")
            throw new ArgumentException(L("请先写下任务要求，再建立素材快照。","Enter a brief before creating a snapshot."));
        key = await bridge.PrepareSnapshotAsync(text, list.Select(p=>p.Path).ToArray(), list.Select(p=>p.Folder).ToArray());
        sendSnapshotImages = true;
        if (skillKey == "") skillKey = key;
        drafts.Remove("");
    }

    async Task Discover()
    {
        var found = await bridge.SkillsAsync(key);
        skills.Items.Clear();
        skills.Items.Add(L("自动路由","Automatic"));
        foreach (var sk in found)
            skills.Items.Add(sk);
        skills.SelectedIndex = 0;
        skillKey = key;
        note.Text = L($"Codex 返回 {found.Length} 个已启用的 Skill。",$"Available skills · {found.Length}");
    }

    async Task Submit()
    {
        if (string.IsNullOrWhiteSpace(prompt.Text))
            throw new ArgumentException(L("请先写下任务要求。","Enter the task brief first."));
        var list = selected.ToArray();
        string[] Images() {
            if (key == "") return Array.Empty<string>();
            var imgs = sendSnapshotImages ? bridge.SnapshotInputs(key).Where(p=>File.Exists(p) && BridgePaths326.IsImage(p)).ToList() : new List<string>();
            if (snapshotImage != null && !imgs.Contains(snapshotImage,StringComparer.OrdinalIgnoreCase)) imgs.Add(snapshotImage);
            return imgs.ToArray();
        }
        var images = Images();
        bool wasDraft = key == "";
        await Prepare(list);
        if (shut) return;
        await bridge.StartReviewedTurnAsync(key, prompt.Text, creative.IsChecked == true, skillKey == key ? skills.SelectedItem as BridgeSkill326 : null, wasDraft ? Images() : images);
        sendSnapshotImages = false;
        snapshotImage = null;
        prompt.Clear();
        drafts.Remove(key);
        tabs.SelectedIndex = 1;
        note.Text = L("已提交本轮指令。","Instructions submitted.");
    }

    Task LoadFiles()
    {
        files.Items.Clear();
        preview.Source = null;
        if (key == "")
        {
            resultLabel.Text = L("开始任务后在这里查看实际写入的文件。","Files saved by this task will appear here.");
            return Task.CompletedTask;
        }

        var s = bridge.Read(key);
        var all = bridge.ResultFiles(key);
        filesFor = key + "/" + s.State;
        resultLabel.Text = all.Length == 0 ? L("尚无成果文件。\n","No files yet.\n") + s.Results : L($"已找到 {all.Length} 个文件 · {s.Results}",$"Files · {all.Length} · {s.Results}");
        foreach (var p in all)
            files.Items.Add(Path.GetRelativePath(s.Results, p));
        return Task.CompletedTask;
    }

    void Preview()
    {
        preview.Source = null;
        if (key == "" || files.SelectedItem is not string relative)
            return;
        try
        {
            var root = bridge.Read(key).Results;
            var path = BridgePaths326.FileIn(root, relative);
            if (path == null)
            {
                note.Text = L("文件已移除或不在成果目录内。","The file is missing or outside the results folder.");
                return;
            }

            if (!BridgePaths326.IsImage(path))
            {
                note.Text = L("该文件可在成果目录中查看。","View this file in the results folder.");
                return;
            }

            using var stream = BridgePaths326.OpenVerified(path, 32L << 20);
            var dimensions = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames.First();
            if (dimensions.PixelWidth < 1 || dimensions.PixelHeight < 1 || (long)dimensions.PixelWidth * dimensions.PixelHeight > 50000000)
                throw new IOException(L("图片尺寸超过预览限制。","This image is too large to preview."));
            stream.Position = 0;
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            if (dimensions.PixelWidth >= dimensions.PixelHeight)
                bmp.DecodePixelWidth = Math.Min(640, dimensions.PixelWidth);
            else
                bmp.DecodePixelHeight = Math.Min(480, dimensions.PixelHeight);
            bmp.StreamSource = stream;
            bmp.EndInit();
            bmp.Freeze();
            preview.Source = bmp;
            note.Text = Path.GetFileName(path);
        }
        catch (Exception ex)
        {
            note.Text = L("无法预览：","Preview unavailable · ") + ex.Message;
        }
    }

    // A file change requested by an external Codex turn stays with its task.
    void ShowFileChange(BridgeApproval326 item)
    {
        if (item == currentChange) return;
        currentChange = item;
        fileChanges.Children.Clear();
        fileChanges.Visibility = item == null ? Visibility.Collapsed : Visibility.Visible;
        if (item == null) return;
        string task = key;
        fileChanges.Children.Add(Label(L("Codex 提出的文件变更","File change from Codex"),16));
        fileChanges.Children.Add(new TextBox { Text=item.Details,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,
            Height=88,VerticalContentAlignment=VerticalAlignment.Top,VerticalScrollBarVisibility=ScrollBarVisibility.Auto });
        void Resolve(bool apply)
        {
            note.Text = bridge.Decide(task,item.RequestId,apply) ? L("已回复 Codex。","Response sent to Codex.") : L("此变更已过期。","This change has expired.");
            Paint();
        }
        var buttons = new WrapPanel();
        buttons.Children.Add(Btn(L("保留原文件","Keep original"),()=>Resolve(false)));
        buttons.Children.Add(Btn(L("应用此变更","Apply this change"),()=>Resolve(true)));
        fileChanges.Children.Add(buttons);
    }

    bool canSubmit;
    void UpdateSend() => send.IsEnabled = canSubmit && !busy && !string.IsNullOrWhiteSpace(prompt.Text);

    void Paint()
    {
        FillList();
        var s = key == "" ? null : bridge.Read(key);
        title.ToolTip = s?.Title;
        title.Text = s?.Title ?? L("新任务","New task");
        state.Text = Words.T(bridge.Connection) + "    ·    " + Words.T(s?.State ?? L("草稿","Draft"));
        scope.Text = s == null ? L("启动时复制所选素材，单独选择的图片随任务发送。原件保留。","Starting copies your files and sends individually selected images. Originals stay intact.") : L("素材范围已固定。继续本任务会使用同一份快照。","This task will continue using the same files.");
        foreach (var b in draftOnly)
            b.IsEnabled = !busy && s == null;
        tasks.IsEnabled = !busy;
        send.Content = s?.ThreadId.Length > 0 ? L("继续任务","Continue") : L("开始任务","Start task");
        canSubmit = s == null || s.ActiveTurn == "";
        UpdateSend();
        Name(send,(string)send.Content);
        stop.IsEnabled = !busy && s != null && s.ActiveTurn != "";
        ShowFileChange(s==null?null:bridge.Approvals(key).FirstOrDefault());
        refreshSkills.IsEnabled = !busy;
        prompt.IsReadOnly = busy;
        if (s != null)
        {
            if (tabs.SelectedIndex == 2 && s.ActiveTurn == "" && filesFor != key + "/" + s.State && !busy)
            {
                filesFor = key + "/" + s.State;
                Run(LoadFiles);
            }

            var view = string.Join("\n\n", s.Entries.TakeLast(80).Select(x => "〔" + x.TurnId[..Math.Min(8, x.TurnId.Length)] + "〕 " + Kind(x.Kind) + "  ·  " + Phase(x.Status) + "\n" + BridgeJson326.Clip(x.Kind == "userMessage" && x.Text.StartsWith(CodexBridge326.CreativePrefix, StringComparison.Ordinal) ? x.Text[CodexBridge326.CreativePrefix.Length..] : x.Text, 10000) + (x.Files.Length == 0 ? "" : "\n" + string.Join("\n", x.Files))));
            if (view != rendered)
            {
                bool tail = log.VerticalOffset >= log.ExtentHeight - log.ViewportHeight - 12;
                log.Text = rendered = view;
                if (tail)
                    log.ScrollToEnd();
            }
        }
    }

    static string Phase(string s) => s switch
    {
        "completed" => L("已完成","Completed"),
        "inProgress" => L("进行中","In progress"),
        "failed" => L("失败","Failed"),
        "interrupted" => L("已中断","Stopped"),
        "declined" => L("已拒绝","Declined"),
        "retry" => L("重试中","Retrying"),
        _ => s
    };
    static string Kind(string s) => s switch
    {
        "userMessage" => L("你","You"),
        "agentMessage" => "Codex",
        "commandExecution" => L("命令","Command"),
        "fileChange" => L("文件变更","File changes"),
        "approval" => L("审批","Approval"),
        "error" => L("错误","Error"),
        "imageGeneration" => L("图片","Image"),
        "mcpToolCall" or "dynamicToolCall" => L("工具","Tool"),
        _ => s
    };
}
