using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Net.Sockets;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Miu;

// Optional STA fixture. Pass a fresh Engine with Store.Root inside an isolated QA directory.
// This fixture only approves its own synthetic prompts and uses one ephemeral loopback server.
internal static class ChatRenderV4Checks
{
    static void Check(bool ok, string label) { if (!ok) throw new InvalidOperationException("Chat QA: " + label); }
    static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    { if (root is T t) yield return t; for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++) foreach (var child in Descendants<T>(VisualTreeHelper.GetChild(root, i))) yield return child; }
    static Button Button(DependencyObject root, string name) => Descendants<Button>(root).First(b => b.IsVisible && Equals(b.Content, name));
    static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
    static async Task Until(Func<bool> predicate) { for (int i = 0; i < 160 && !predicate(); i++) await Task.Delay(35); Check(predicate(), "timed out waiting for UI state"); }
    static void Review(Desk desk, string trigger, string title, string result) => Review(desk, () => Click(Button(desk, trigger)), title, result);
    static void Review(Desk desk, Action trigger, string title, string result)
    {
        bool closed = false; var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(35) }; int attempts = 0;
        timer.Tick += (_, _) => { var w = Application.Current.Windows.OfType<Window>().FirstOrDefault(x => x.Owner == desk && x.Title == title);
            if (w != null) { w.UpdateLayout(); var action = Button(w, result); timer.Stop(); closed = true; Click(action); }
            else if (++attempts > 100) timer.Stop(); }; timer.Start(); try { trigger(); } finally { timer.Stop(); } Check(closed, "missing preview: " + title);
    }
    delegate bool InspectWindow(IntPtr hwnd,IntPtr arg);
    [DllImport("user32.dll")] static extern bool EnumThreadWindows(uint thread,InspectWindow visit,IntPtr arg);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h,uint command);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder name, int max);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint message, IntPtr wParam, IntPtr lParam);
    static void CheckEmptyShortcut(Desk desk)
    {
        bool sawPicker = false; IntPtr owner = new System.Windows.Interop.WindowInteropHelper(desk).Handle;
        var thread=GetWindowThreadProcessId(owner,out var pid);
        Check(pid==Environment.ProcessId,"wrong picker owner");
        // A background QA window may never become the last active pop-up.
        using var watcher = new System.Threading.Timer(_ => EnumThreadWindows(thread,(h,arg)=>{
            if(GetWindow(h,4)!=owner)return true;
            var cls=new StringBuilder(80);GetClassName(h,cls,cls.Capacity);
            if(cls.ToString()!="#32770")return true;
            sawPicker=true;PostMessage(h,0x0010,IntPtr.Zero,IntPtr.Zero);return false;
        },IntPtr.Zero),null,50,40);
        Click(Button(desk, "选择附件并预览")); Check(sawPicker, "empty state did not open local file picker");
    }
    public static async Task Run(Engine engine, string dir)
    {
        string expected = Path.GetFullPath(dir).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        Check(engine.S.Root.StartsWith(expected, StringComparison.OrdinalIgnoreCase) && engine.Books.History("").Count == 0 && engine.S.Get("base") == "", "requires a fresh isolated store");
        var md = MarkdownV4.Parse("# 标题\n> 第一行\n> 第二行\n\n| 项 | 值 |\n|:---|---:|\n| a\\|b | 2 |\n````cs\n  first();\n```\nlast();\n````").ToArray();
        Check(md.Length == 4 && md[1].Kind == "quote" && md[1].Text.Contains('\n') && md[2].Rows[1][0] == "a|b" && md[3].Text == "  first();\n```\nlast();", "Markdown structures and exact fenced content");
        var fence = MarkdownV4.Parse("```c\nraw <Xaml/>\n").Single(); Check(fence.Text == "raw <Xaml/>\n", "unclosed fence");
        using var server = new TcpListener(IPAddress.Loopback, 0); server.Start(); using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(22));
        var requests = new List<string>(); var arrived = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously); var finish = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously); var stop = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var serve = Task.Run(async () => { for (int i = 0; i < 3; i++) { using var client = await server.AcceptTcpClientAsync(timeout.Token); using var st = client.GetStream(); var bytes = new List<byte>(); var one = new byte[1];
            while (bytes.Count < 16000) { await st.ReadExactlyAsync(one, timeout.Token); bytes.Add(one[0]); if (bytes.Count >= 4 && bytes[^4] == 13 && bytes[^3] == 10 && bytes[^2] == 13 && bytes[^1] == 10) break; }
            var head = Encoding.ASCII.GetString(bytes.ToArray()); var len = int.Parse(head.Split("\r\n").Single(x => x.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)).Split(':')[1]); var body = new byte[len]; await st.ReadExactlyAsync(body, timeout.Token); requests.Add(Encoding.UTF8.GetString(body));
            async Task Write(string x) { await st.WriteAsync(Encoding.UTF8.GetBytes(x), timeout.Token); await st.FlushAsync(timeout.Token); }
            await Write("HTTP/1.1 200 OK\r\nContent-Type: text/event-stream\r\nConnection: close\r\n\r\ndata: {\"choices\":[{\"delta\":{\"content\":\"ROUND" + i + "\"}}]}\n\n");
            if (i == 0) { arrived.TrySetResult(true); await finish.Task.WaitAsync(timeout.Token); } if (i == 2) await stop.Task.WaitAsync(timeout.Token); else await Write("data: [DONE]\n\n"); } }, timeout.Token);
        var s = engine.S; s.S["base"] = "http://127.0.0.1:" + ((IPEndPoint)server.LocalEndpoint).Port + "/v1"; s.S["chat"] = "qa-local"; s.S["maxOut"]=0;s.S["streamUsage"]=true; s.S["api"] = "Chat Completions"; s.S["mute"] = true;
        engine.AI.Access.Prompt = q => Uri.TryCreate(q.Scope.Base,UriKind.Absolute,out var targ)&&targ.IsLoopback&&targ.Port==((IPEndPoint)server.LocalEndpoint).Port?Trust.Once:Trust.Cancel;var books = engine.Books; string other; other = books.Session; books.Add("user", "UNRELATED-PRIVATE-HISTORY"); string sid = books.Session = U.Id();
        for (int i = 0; i < 19; i++) books.Add("user", $"line-{i:D2}"); books.Add("assistant", "# 检查\n> 引文\n|项|值|\n|---|---|\n|a|b|\n```cs\nConsole.WriteLine(1);\n```");
        var desk = engine.Desk; engine.Open("聊天"); desk.UpdateLayout(); void Layout() => desk.UpdateLayout();
        string empty = books.Session = U.Id(); desk.Select("聊天"); Layout();
        Check(Descendants<TextBlock>(desk).Any(x => x.Text == "新对话 · 消息保存在本机" && x.FontSize == 13), "small empty state");
        var emptySend = Button(desk, "发送 ↑"); var emptyEditor = Descendants<TextBox>(desk).Single(x => AutomationProperties.GetName(x) == "消息草稿");
        Check(!emptySend.IsEnabled && Button(desk, "语音").IsEnabled, "empty draft must disable only preview, not voice");
        emptyEditor.Text = "  \n\t "; Check(!emptySend.IsEnabled, "whitespace enabled send"); emptyEditor.Clear();
        desk.StageChatTextPreview(empty, "fixture-preview.txt", "QA attachment, local only"); Layout();
        Check(emptySend.IsEnabled && emptyEditor.Text == "", "staged attachment enables send without a permission dialog");
        Review(desk, "预览：fixture-preview.txt", "本机附件预览", "关闭");
        Check(emptySend.IsEnabled && !server.Pending(), "reading a local preview changed the draft or sent data");
        Click(Button(desk, "移除")); Check(!emptySend.IsEnabled, "removing only attachment did not disable preview");
        desk.ComposeV4("语音识别草稿"); Check(emptySend.IsEnabled && !server.Pending(), "composed draft not enabled or auto-sent"); emptyEditor.Clear(); Check(!emptySend.IsEnabled, "cleared draft still enabled");
        await Until(() => Descendants<ListBox>(desk).Any(x => AutomationProperties.GetName(x) == "历史会话" && x.Items.Count == 2)); Layout();
        desk.Snapshot(Path.Combine(dir, "chat-empty.png")); CheckEmptyShortcut(desk); Check(!engine.Busy && books.Messages().Count == 0 && !server.Pending(), "cancelled picker sent data");
        books.Session = sid; desk.Select("聊天"); Layout();
        var editor = Descendants<TextBox>(desk).Single(x => AutomationProperties.GetName(x) == "消息草稿"); desk.ComposeV4("fixture-question"); desk.AcknowledgeV4("fixture-question"); Check(editor.Text == "fixture-question", "foreign acknowledgement consumed draft");
        Click(Button(desk, "‹ 更早的消息")); Layout(); Check(Descendants<MessageReader>(desk).Any(x=>new System.Windows.Documents.TextRange(x.Document.ContentStart,x.Document.ContentEnd).Text.Trim()=="line-00"), "older page"); Click(Button(desk, "较新的消息 ›")); Layout();
        Check(Descendants<Button>(desk).Any(x=>Equals(x.Content,"复制代码")) && Descendants<Button>(desk).Count(x => Equals(x.Content,"复制") || Equals(x.Content,"复制回复")) == 16, "bounded page / copy button");
        Check(editor.Text == "fixture-question" && !engine.Busy && !server.Pending(), "cancel sent or erased draft");
        Click(Button(desk, "发送 ↑")); await arrived.Task.WaitAsync(timeout.Token); await Until(() => Descendants<RichTextBox>(desk).Any(x => new System.Windows.Documents.TextRange(x.Document.ContentStart,x.Document.ContentEnd).Text.Trim()=="ROUND0")); Check(engine.Busy && editor.Text == "", "stream/ack");
        Layout();
        var history = Descendants<ListBox>(desk).Single(x => AutomationProperties.GetName(x) == "历史会话");
        Check(!history.IsEnabled && !Descendants<Border>(history).Any(x => x.Background is System.Windows.Media.SolidColorBrush b && b.Color == System.Windows.Media.Colors.White), "history surface changed while sending");
        books.Session = other; desk.Select("聊天"); Check(books.Session == sid, "foreign navigation changed active stream ownership"); finish.TrySetResult(true); await Until(() => !engine.Busy); Layout();
        desk.ComposeV4("UNSENT-DRAFT"); Click(Button(desk, "重新生成")); await Until(() => !engine.Busy); Check(books.Session == sid, "retry stays in current conversation");
        foreach (string request in requests) { var envelope=JsonNode.Parse(request); Check(envelope["max_tokens"]==null&&envelope["max_output_tokens"]==null&&envelope["stream_options"]?["include_usage"]?.GetValue<bool>()==true,"unlimited output or usage flag missing");var m = envelope["messages"].AsArray(); Check(m.Last()["content"].ToString() == "fixture-question" && !m.ToJsonString().Contains("UNRELATED-PRIVATE-HISTORY"), "wrong history"); }
        Check(requests.Count == 2 && !requests[1].Contains("ROUND0") && !requests[1].Contains("UNSENT-DRAFT"), "retry included obsolete response or draft");
        books.Session = sid; desk.Select("聊天"); Layout(); Check(Descendants<TextBox>(desk).Any(x => x.Text == "UNSENT-DRAFT"), "original draft lost after retry");
        string output = Path.Combine(dir, "isolated-export.md"); Desk.ExportSession(books, sid, output); string data = File.ReadAllText(output); Check(data.Contains("line-00") && data.Contains("ROUND0") && !data.Contains("UNRELATED-PRIVATE-HISTORY") && data.Contains("ROUND1"), "session-scoped export");
        await Until(() => Descendants<ListBox>(desk).Any(x => AutomationProperties.GetName(x) == "历史会话" && x.Items.Count > 0)); Layout(); desk.Snapshot(Path.Combine(dir, "chat-light.png")); desk.Width = 960; desk.Height = 640; s.S["theme"] = "深色"; desk.ApplyThemeTest(); await Task.Delay(300); Layout(); desk.Snapshot(Path.Combine(dir, "chat-compact-dark.png"));
        Click(Button(desk, "发送 ↑")); await Until(() => Descendants<MessageReader>(desk).Any(x=>new System.Windows.Documents.TextRange(x.Document.ContentStart,x.Document.ContentEnd).Text.Trim()=="ROUND2"));
        var stopButton = Button(desk, "停止 ■"); Check(stopButton.IsEnabled, "empty editor disabled Stop"); Click(stopButton); await Until(() => !engine.Busy); stop.TrySetResult(true); await serve.WaitAsync(timeout.Token); Layout();
        Check(!Button(desk, "发送 ↑").IsEnabled && Button(desk, "语音").IsEnabled && engine.Partial.Contains("已停止"), "controls after cancellation");
    }
}



