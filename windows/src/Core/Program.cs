using System;

using System.Diagnostics;

using System.IO;

using System.IO.Pipes;

using System.Linq;

using System.Reflection;

using System.Runtime.InteropServices;

using System.Security.Cryptography;

using System.Text;

using System.Text.Json;

using System.Threading;

using System.Threading.Tasks;

using System.Windows;

using Forms = System.Windows.Forms;



[assembly: AssemblyTitle("MIU AI PET")]

[assembly: AssemblyProduct("MIU AI PET")]
[assembly: AssemblyCompany("EVEING")]
[assembly: AssemblyCopyright("© 2026 EVEING")]

[assembly: AssemblyVersion("0.9.2.0")]

[assembly: AssemblyFileVersion("0.9.2.0")]

namespace Miu {

static class Program {

    internal const string Version = "0.9.2";

    const string Edition = "Living Companion";

    const string Help = "MIU AI PET " + Version + " · " + Edition + "\n--home --show --hide --bubble --chat --settings --monitor --quit\n--portable --diagnose --version --help --backup [--out path] --export-native [--out path] --import backup.zip\n--open-package file.miu\n--self-test DIR --storage326-test DIR --qa DIR --renaissance-qa DIR --bubble-qa DIR\n退出码：0 完成/请求已接收；1 错误；2 用户取消。";

    static readonly string[] Routes = { "home", "show", "hide", "reload", "locate", "toggle", "storage", "tasks", "bubble", "chat", "settings", "advanced", "monitor", "quit" };

    [DllImport("user32")] static extern IntPtr GetShellWindow();
    [DllImport("kernel32")] static extern bool AttachConsole(int pid);

    static void Output(string text, string path) {

        if (path != null) { U.Atomic(Path.GetFullPath(path), text); return; }

        AttachConsole(-1);

        try { using var w = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)); w.WriteLine(text); } catch (IOException) { }

    }

    public static string Diagnose(Store s) => JsonSerializer.Serialize(new { version=Version, edition=Edition, os=RuntimeInformation.OSDescription, arch=RuntimeInformation.OSArchitecture.ToString(), runtime=RuntimeInformation.FrameworkDescription, processors=Environment.ProcessorCount, displays=Forms.Screen.AllScreens.Select(x=>new{x.DeviceName,width=x.Bounds.Width,height=x.Bounds.Height,x.Primary}),codexCli=Computer.Cli(),codexHome=s.Home,sessions=Directory.Exists(Path.Combine(s.Home,"sessions")),pets=Directory.Exists(Path.Combine(s.Home,"pets","miu-ai-pet")),portable=s.Portable,assets=Directory.Exists(Path.Combine(U.App,"assets")),config=s.Config,db=s.DbDir }, U.Opt);

    static async Task Listen(string name, Application app, Engine eng, CancellationToken token) {

        while (!token.IsCancellationRequested) {

            try {

                using var pipe=new NamedPipeServerStream(name, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

                await pipe.WaitForConnectionAsync(token).ConfigureAwait(false);

                using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);

                timeout.CancelAfter(2500);

                using var sr=new StreamReader(pipe);

                var buf=new char[PackageRoute082.Limit]; int count=0;

                while(count<buf.Length) {

                    var n=await sr.ReadAsync(buf.AsMemory(count), timeout.Token).ConfigureAwait(false);

                    count+=n;

                    if(n==0 || Array.IndexOf(buf,'\n',0,count)>=0) break;

                }

                var route=new string(buf,0,count).TrimEnd('\r','\n');

                if(count<buf.Length&&(Routes.Contains(route)||PackageRoute082.Decode(route)!=null))
                    _=app.Dispatcher.BeginInvoke(new Action(()=>PackageRoute082.Dispatch(eng,route)));

            } catch(OperationCanceledException) { if(token.IsCancellationRequested) return; } catch(IOException) { }

        }

    }

    static Task RunQA(Engine eng,string dir,bool bubble,bool requireRenaissance) {

        if (bubble) return BubbleChecks.Run(eng,dir);

        return requireRenaissance ? RenaissanceQA.Run(eng,dir) : Checks.UI(eng,dir);

    }

    [STAThread] public static int Main(string[] args) {

        bool Has(string key)=>Array.IndexOf(args,key)>=0;

        string Value(string key,bool optional=false) {

            int i=Array.IndexOf(args,key); if(i<0)return null;

            if(i+1<args.Length && !args[i+1].StartsWith("--") && !string.IsNullOrWhiteSpace(args[i+1])) return args[i+1];

            return optional?null:throw new ArgumentException("缺少参数："+key);

        }

        string output=null,report=null;

        try {

            output=Value("--out");

            bool portable=Has("--portable")||File.Exists(Path.Combine(U.App,"portable.flag"));
            if(Has("--prepare-stills")){
                using var log=new StreamWriter(Console.OpenStandardOutput(),new UTF8Encoding(false)){AutoFlush=true};
                var timer=Stopwatch.StartNew();
                return MiuStudio.StillCache.Prepare(output!=null?Path.GetFullPath(output):portable?U.App:U.Local,n=>{
                    if(n==0||n==MiuStudio.WardrobeStills.Count||timer.ElapsedMilliseconds>=150){
                        log.WriteLine(n+"/"+MiuStudio.WardrobeStills.Count);
                        timer.Restart();
                    }
                });
            }

            if(Has("--version")||Has("--help")){Output(Has("--version")?Version:Help,output);return 0;}

            if(int.TryParse(Value("--restart-after"),out int pid)) try {using var p=Process.GetProcessById(pid);p.WaitForExit(6500);}catch(ArgumentException){}

            if(Value("--storage326-test") is string storageDir) return Storage326Checks.Run(Path.GetFullPath(storageDir));

            report=Value("--self-test");if(report!=null)return Checks.Run(report);

            if(Value("--verify-task-bridge") is string bridgeTest)return Logs327Checks.Bridge(Path.GetFullPath(bridgeTest)).GetAwaiter().GetResult();report=Value("--release082-qa")??Value("--idle-qa")??Value("--glass-qa")??Value("--living-qa")??Value("--local-codex-qa")??Value("--logs327-qa")??Value("--usage-window-qa")??Value("--ui327-qa")??Value("--direct-qa")??Value("--media-qa")??Value("--companion-qa")??Value("--bubble-qa")??Value("--renaissance-qa")??Value("--qa");

            if(report!=null)report=Path.GetFullPath(report);

            bool headless=Has("--verify-image-results")||Has("--verify-messages")||Has("--disable-local-budget")||Has("--verify-catalog-inference")||Has("--check-provider")||Has("--diagnose")||Has("--backup")||Has("--export-native")||Has("--import");

            var isolated=report==null?null:Path.Combine(report,"isolated");

            // Resolve the same config identity as Store without creating or saving it in a forwarding client.

            var config=isolated!=null?Path.Combine(isolated,"config"):portable?Path.Combine(U.App,"config"):U.Roam;

            var name="MIU-AI-PET-"+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(config.ToUpperInvariant())))[..18];

            var path=Value("--open-package");
            if(path==null&&args.Length==1&&args[0].EndsWith(".miu",StringComparison.OrdinalIgnoreCase))path=args[0];
            var route=path!=null?PackageRoute082.Encode(path):Routes.FirstOrDefault(r=>Has("--"+r))??"home";
            WelcomeStart.Initialize(!portable&&!headless&&report==null);

            bool first=true;

            using var mutex=headless?null:new Mutex(true,"Local\\"+name,out first);

            if(!first){if(Has("--login"))return 0;if(path==null&&!Routes.Any(r=>Has("--"+r))&&!WelcomeStart.Pending)route="show";

                if(report!=null)throw new IOException("该配置已在使用；不能将 QA 转发给其他实例。");

                using var pipe=new NamedPipeClientStream(".",name,PipeDirection.Out);pipe.Connect(2500);using var wr=new StreamWriter(pipe);wr.WriteLine(route);return 0;

            }

            if(!headless && route=="quit" && report==null)return 0;

            if(Has("--login")){
                // Explorer and monitor enumeration may still be settling after sign-in.
                for(int i=0;i<20 && (GetShellWindow()==IntPtr.Zero || Forms.Screen.PrimaryScreen==null);i++)Thread.Sleep(500);
                route="show";
            }
            var st=new Store(isolated,portable);

            if(Value("--verify-image-results") is string imageResults)return ImageResultVerifier.Run(st,Path.GetFullPath(imageResults)).GetAwaiter().GetResult();if(Value("--verify-messages") is string messagesFile)return MessagesVerifier.Run(st,Path.GetFullPath(messagesFile)).GetAwaiter().GetResult();if(Has("--disable-local-budget")){st.S["dailyLimitsEnabled"]=false;st.S["maxOut"]=0;st.S["streamUsage"]=true;st.Save();Output("本机每日预算已关闭；使用量继续记录。",output);return 0;}if(Value("--verify-catalog-inference") is string auditFile){return ModelSweep.Run(st,Path.GetFullPath(auditFile)).GetAwaiter().GetResult();}if(Value("--check-provider") is string provider)return ProviderCheck.Run(st,Path.GetFullPath(provider),Has("--test-chat")).GetAwaiter().GetResult();

            if(Has("--diagnose")){Output(Diagnose(st),output);return 0;}

            if(Has("--backup")||Has("--export-native")||Has("--import")){

                var vault=new Vault(st,new Books(st));

                if(Has("--import")){var src=Path.GetFullPath(Value("--import"));if(MessageBox.Show("合并导入 "+src+"？重要数据不会默认覆盖。请先关闭运行中的宠物。","MIU",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return 2;vault.Restore(src,"完整",false,CancellationToken.None);return 0;}

                var dest=Path.GetFullPath(output??Path.Combine(st.Backups,"MIU-AI-PET-"+(Has("--backup")?"Backup-":"Native-")+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".zip"));

                if(Has("--backup"))vault.Create("完整",dest,CancellationToken.None);else vault.Native(dest);Output(dest,null);return 0;

            }

            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};

            using var quit=new CancellationTokenSource();
            if(report==null)MiuStudio.StillCache.Start(portable?U.App:U.Local,quit.Token);
            Brand326.Register();Material.InstallMotion();Words.English=st.Get("language")=="en-US";using var eng=new Engine(st);

            var listener=Task.Run(()=>Listen(name,app,eng,quit.Token));

            app.Exit+=(o,e)=>{eng.Shutting=true;quit.Cancel();};

            if(report!=null)app.Dispatcher.BeginInvoke(new Action(async()=>{

                try {if(Has("--release082-qa"))await Release082Checks.Run(eng,report);else if(Has("--idle-qa"))await GlassChecks.SleepCycle(eng,report);else if(Has("--glass-qa"))await GlassChecks.Run(eng,report);else if(Has("--living-qa"))await Living328Checks.Run(eng,report);else if(Has("--local-codex-qa"))await Logs327Checks.OwnerCli(eng,report);else if(Has("--logs327-qa"))await Logs327Checks.Run(eng,report);else if(Has("--usage-window-qa"))await UsageWindowChecks.Run(eng,report);else if(Has("--ui327-qa"))await Release327Checks.Run(eng,report);else if(Has("--direct-qa"))await DirectChecks.Run(eng,report);else if(Has("--media-qa"))await MultimodalChecks326.Run(eng,report);else if(Has("--companion-qa"))await CompanionChecks326.Run(eng,report);else await RunQA(eng,report,Has("--bubble-qa"),Has("--renaissance-qa"));}

                catch(Exception ex){File.WriteAllText(Path.Combine(report,"fatal.txt"),ex.GetBaseException().ToString());Environment.ExitCode=1;}

                finally {eng.Shutting=true;if(!app.Dispatcher.HasShutdownStarted)app.Shutdown(Environment.ExitCode);}

            })); else app.Dispatcher.BeginInvoke(new Action(()=>{PackageRoute082.Dispatch(eng,route);eng.Desk.CheckAfterStartup();}));

            int exit=app.Run();quit.Cancel();listener.GetAwaiter().GetResult();return exit;

        } catch(Exception ex){

            if(report!=null){Directory.CreateDirectory(report);File.WriteAllText(Path.Combine(report,"fatal.txt"),ex.ToString());}

            else if(Has("--login")){
                try{U.Atomic(Path.Combine(U.Local,"login-error.txt"),DateTimeOffset.Now+" "+ex.GetType().Name+" "+U.Safe(ex.Message));}catch(IOException){}
            }
            else if(output!=null||args.Length>0)Output(U.Safe(ex.Message),null);

            else MessageBox.Show(U.Safe(ex.Message),"MIU AI PET · 未完成");return 1;

        }

    }

}}



