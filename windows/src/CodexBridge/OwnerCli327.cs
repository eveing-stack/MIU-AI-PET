using System;using System.IO;using System.Linq;using System.Diagnostics;using System.Text;using System.Threading;using System.Threading.Tasks;using System.Text.Json.Nodes;using System.Windows;using System.Windows.Controls;using System.Windows.Automation;
using static Miu.WorkView;
namespace Miu;
internal sealed class OwnerCli327:IDisposable {
 readonly Engine engine;readonly object gate=new();CancellationTokenSource stop;Process owned;long generation;public bool Busy{get;private set;}public string Status{get;private set;}="尚未提交任务";public string Result{get;private set;}="";public string ThreadId{get;private set;}="";public event Action Changed;public OwnerCli327(Engine e){engine=e;}
 static string Clip(string t)=>t.Length<=64000?t:t[..64000]+"…";
 void Notify(){var app=Application.Current;if(app!=null&&!app.Dispatcher.HasShutdownStarted)app.Dispatcher.BeginInvoke(new Action(()=>Changed?.Invoke()));}
 internal async Task Execute(string root,string prompt,bool ephemeral=false){if(string.IsNullOrWhiteSpace(prompt)||prompt.Length>16000)throw new ArgumentException("请填写 1–16000 字的任务。");root=FileTools.Root(root);var cli=Computer.Cli()??throw new IOException("未发现本机官方 Codex CLI");var info=new ProcessStartInfo(cli){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=root,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardInputEncoding=new UTF8Encoding(false),StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};foreach(var a in new[]{"-a","never","exec","--sandbox","read-only","--json","--skip-git-repo-check","-C",root})info.ArgumentList.Add(a);if(ephemeral)info.ArgumentList.Add("--ephemeral");info.ArgumentList.Add("-");foreach(var name in new[]{"CODEX_THREAD_ID","CODEX_PARENT_THREAD_ID","CODEX_TURN_ID"})info.Environment.Remove(name);using var cts=new CancellationTokenSource(TimeSpan.FromMinutes(ephemeral?2:15));using var process=new Process{StartInfo=info};lock(gate){if(Busy)throw new InvalidOperationException("已有本机 CLI 任务正在运行");Busy=true;owned=process;stop=cts;Result=ThreadId="";Status="启动官方 Codex CLI…";generation++;}Notify();var errors=new StringBuilder();try{if(!process.Start())throw new IOException("官方 CLI 未启动");using var cancel=cts.Token.Register(()=>{try{if(!process.HasExited)process.Kill(true);}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}});await process.StandardInput.WriteLineAsync(prompt);process.StandardInput.Close();var err=Task.Run(async()=>{while(await process.StandardError.ReadLineAsync() is string l){lock(errors){if(errors.Length>2000)errors.Remove(0,1000);errors.AppendLine(Data.Short(U.Safe(l),240));}}});while(await process.StandardOutput.ReadLineAsync(cts.Token) is string ln){if(ln.Length>2*1024*1024)continue;JsonNode j;try{j=JsonNode.Parse(ln);}catch{continue;}string k=U.S(j,"type");if(k=="thread.started")ThreadId=U.S(j,"thread_id");var item=j?["item"];if(k is "item.completed" or "item.updated"){string type=U.S(item,"type");if(type=="agent_message")Result=Clip(U.Safe(U.S(item,"text")));Status=type switch{"command_execution"=>L("执行记录：","Command · ")+Data.Short(U.Safe(U.S(item,"command")),150),"agent_message"=>"已收到 Codex 回复",_=>L("Codex 事件：","Codex event · ")+type};}else if(k=="error"||k=="turn.failed")Status=Data.Short(U.Safe(U.S(j?["error"],"message",U.S(j,"message",k))),260);else if(k=="turn.started")Status="Codex 正在处理";Notify();}await process.WaitForExitAsync(cts.Token);await err;if(process.ExitCode!=0||string.IsNullOrWhiteSpace(Result))throw new IOException("本机 Codex 未完成。"+Data.Short(Status,360));Status="已完成（官方 CLI 返回文本）";engine.S.Audit("codex_exec_readonly",root,"已完成；线程 "+ThreadId);}catch(Exception ex){Status=cts.IsCancellationRequested?"任务已中断或超时":U.Safe(ex.Message);throw;}finally{lock(gate){Busy=false;owned=null;stop=null;}Notify();}}
 internal void Interrupt(){lock(gate){stop?.Cancel();}}public void Dispose()=>Interrupt();
}
sealed partial class Engine {
    internal OwnerCli327 LocalCodex;
    internal void OpenLocalCodex(){
        var page=new StackPanel{Margin=new Thickness(21,5,21,20)};
        var w=new Window{
            Title=L("本机 Codex · 只读任务","Local Codex · Read-only task"),Width=692,Height=594,MinWidth=476,MinHeight=410,
            Owner=Desk.IsVisible?Desk:null,Resources=Desk.Resources,FontFamily=Desk.FontFamily,FontSize=14,
            WindowStartupLocation=Desk.IsVisible?WindowStartupLocation.CenterOwner:WindowStartupLocation.CenterScreen
        };
        Miu.Desk.StickerWindow(w,new ScrollViewer{Content=page,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        var task=new StackPanel();page.Children.Add(Pane(task,18));
        var label=Text(L("使用当前登录的 Codex","Use your Codex sign-in"),18);
        task.Children.Add(label);
        var explain=Text(L("在选定目录里执行独立的只读任务，沿用本机 Codex 的配置与项目规则。需要修改文件时，请返回工作空间使用交互任务。",
            "Run a separate read-only task with your local Codex settings and project rules. Use an interactive task in Workspace to edit files."),13,"secondary",true);
        explain.Margin=new Thickness(0,6,0,14);task.Children.Add(explain);
        string dir=PC.Root;
        var row=new DockPanel();task.Children.Add(row);
        var path=Text(string.IsNullOrWhiteSpace(dir)?L("尚未选择项目","No project selected"):dir,13,"secondary");
        path.Margin=new Thickness(9,0,0,0);path.ToolTip=dir;path.VerticalAlignment=VerticalAlignment.Center;
        var title=L("只读任务","Read-only task");
        var editor=Input(title,L("想了解这个项目的哪些内容？","What would you like to know about this project?"));
        editor.AcceptsReturn=true;editor.TextWrapping=TextWrapping.Wrap;editor.MinHeight=118;editor.MaxHeight=196;
        editor.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;editor.VerticalContentAlignment=VerticalAlignment.Top;
        editor.Padding=new Thickness(8);editor.Margin=new Thickness(0,14,0,12);
        var events=Text("",13,"secondary",true);events.Margin=new Thickness(0,6,0,10);
        var reply=Input(L("任务回复","Task response"));reply.MinHeight=130;reply.MaxHeight=265;reply.IsReadOnly=true;
        reply.TextWrapping=TextWrapping.Wrap;reply.VerticalContentAlignment=VerticalAlignment.Top;reply.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
        var tools=new DockPanel();
        var submit=Command(L("提交独立任务","Run task"),"\uE72A",null,"primaryBtn");
        var cancel=Command(L("中断本次任务","Stop"),"\uE71A",LocalCodex.Interrupt,"uiButton");
        var state=Text("",12,"secondary",true);state.VerticalAlignment=VerticalAlignment.Center;
        foreach(var b in new[]{submit,cancel}){DockPanel.SetDock(b,Dock.Right);tools.Children.Add(b);}
        tools.Children.Add(state);
        Button choose=null;
        choose=Command(L("选择任务目录","Choose folder"),"\uE8B7",()=>{
            var dlg=new Microsoft.Win32.OpenFolderDialog();
            if(dlg.ShowDialog(w)!=true)return;
            try{dir=FileTools.Root(dlg.FolderName);path.Text=dir;path.ToolTip=dir;Update();}
            catch(Exception ex){events.Text=U.Safe(ex.Message);}
        },"uiButton");
        row.Children.Add(choose);row.Children.Add(path);task.Children.Add(editor);task.Children.Add(tools);
        page.Children.Add(events);page.Children.Add(reply);
        submit.Click+=async(_,_)=>{
            try{
                if(string.IsNullOrWhiteSpace(dir)||string.IsNullOrWhiteSpace(editor.Text))return;
                if(S.Get("grantLevel")!="高级 Agent")throw new UnauthorizedAccessException(L("「设置 › 高级」中已限制独立开发任务。","Independent tasks are disabled in Settings › Advanced."));
                await LocalCodex.Execute(dir,editor.Text);
            }catch(Exception ex){Event(ex.Message);events.Text=U.Safe(ex.Message);}
        };
        void Update(){
            bool busy=LocalCodex.Busy;
            submit.Visibility=busy?System.Windows.Visibility.Collapsed:System.Windows.Visibility.Visible;cancel.Visibility=busy?System.Windows.Visibility.Visible:System.Windows.Visibility.Collapsed;
            choose.IsEnabled=editor.IsEnabled=!busy;
            submit.IsEnabled=!busy&&!string.IsNullOrWhiteSpace(dir)&&!string.IsNullOrWhiteSpace(editor.Text);
            state.Text=string.IsNullOrWhiteSpace(dir)?L("请先选择项目目录。","Choose a project folder first."):
                S.Get("grantLevel")=="高级 Agent"?L("只读模式","Read-only"):L("独立任务已停用","Independent tasks are disabled");
            events.Text=Words.T(LocalCodex.Status);events.ToolTip=LocalCodex.ThreadId;
            reply.Text=LocalCodex.Result;reply.Visibility=reply.Text.Length>0?System.Windows.Visibility.Visible:System.Windows.Visibility.Collapsed;
        }
        editor.TextChanged+=(_,_)=>Update();
        LocalCodex.Changed+=Update;w.Closed+=(_,_)=>LocalCodex.Changed-=Update;
        Update();w.Show();
    }
}
