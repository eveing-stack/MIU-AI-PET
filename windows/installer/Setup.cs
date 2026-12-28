using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Win32;

[assembly: AssemblyTitle("MIU AI PET Setup")]
[assembly: AssemblyCompany("EVEING")]
[assembly: AssemblyVersion("0.8.2.0")]
[assembly: AssemblyFileVersion("0.8.2.0")]
[assembly: AssemblyCopyright("Copyright©EVEING 2026")]

sealed class Setup
{
    const string GitHubRepository = "eveing-stack/MIU-AI-PET";
    readonly string root=AppDomain.CurrentDomain.BaseDirectory;
    readonly DispatcherTimer timer=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(90) };
    readonly Window window;
    readonly bool remove,upgrade,web;
    readonly Process parent;
    readonly List<KeyValuePair<string,long>> files=new List<KeyValuePair<string,long>>();
    readonly TextBox folder;
    readonly Companion miu;
    bool english=CultureInfo.CurrentUICulture.TwoLetterISOLanguageName!="zh", working, completed;
    int phase, result, current, longest;
    long total,written;
    double progress;
    string location;

    [STAThread] static int Main()
    {
        try {
            var app=new Application {ShutdownMode=ShutdownMode.OnMainWindowClose};
            var setup=new Setup();
            app.Run(setup.window);
            return setup.result;
        } catch(Exception) {return 3;}
    }
    T Get<T>(string id) where T:class {return (T)window.FindName(id);}
    Button Btn(string name){return Get<Button>(name);}
    CheckBox Switch(string name){return Get<CheckBox>(name);}
    void Text(string id,string value){Get<TextBlock>(id).Text=value;}
    string L(string zh,string en){return english?en:zh;}
    void Hint(string name,string value)
    {
        var c=Get<FrameworkElement>(name);
        c.ToolTip=value;
        AutomationProperties.SetName(c,value);
    }
    public Setup()
    {
        string[] config=File.ReadAllLines(Path.Combine(root,"boot.txt"));
        remove=config[0]=="remove";web=config[3]=="1";upgrade=!remove&&config[4]=="1";
        parent=Process.GetProcessById(Int32.Parse(config[5]));
        using(var list=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("Payload.txt"))){
            string line;
            while((line=list.ReadLine())!=null){
                int n=line.IndexOf('\t');long bytes=Int64.Parse(line.Substring(0,n));
                var path=line.Substring(n+1);
                files.Add(new KeyValuePair<string,long>(path,bytes));
                longest=Math.Max(longest,path.Length);
                total+=bytes;
            }
        }
        using(var xaml=Assembly.GetExecutingAssembly().GetManifestResourceStream("Setup.xaml"))
            window=(Window)XamlReader.Load(xaml);
        var area=SystemParameters.WorkArea;
        double scale=Math.Min(1,Math.Min((area.Width-20)/window.Width,(area.Height-20)/window.Height));
        window.Width*=scale;window.Height*=scale;
        Paint(Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1))==0);
        folder=Get<TextBox>("Folder");
        folder.Text=config[1];
        folder.IsReadOnly=upgrade;
        if(upgrade)Btn("Browse").Visibility=Visibility.Collapsed;
        Switch("AutoRun").IsChecked=config[2]=="1";
        foreach(var option in new[]{"AutoRun","Native","Launch"}){
            Switch(option).Checked+=Slide;
            Switch(option).Unchecked+=Slide;
        }
        if(remove){
            Get<Grid>("InstallFields").Visibility=Visibility.Collapsed;
            Get<TextBlock>("RemoveDetails").Visibility=Visibility.Visible;
            Btn("Start").IsDefault=false;
        }
        folder.TextChanged+=delegate{Validate();};
        folder.GotKeyboardFocus+=delegate{FieldFocus(true);folder.SelectAll();};
        folder.LostKeyboardFocus+=delegate{FieldFocus(false);folder.ScrollToHome();};
        Btn("Browse").Click+=delegate{
            var value=FolderPicker.Choose(new WindowInteropHelper(window).Handle,L("选择安装位置","Choose installation folder"),location);
            if(value!=null)folder.Text=value;
        };
        Btn("Minimize").Click+=delegate{window.WindowState=WindowState.Minimized;};
        Btn("Close").Click+=delegate{window.Close();};
        Btn("Language").Click+=delegate{english=!english;Labels();};
        Btn("Git").Click+=delegate{
            try{ Process.Start(new ProcessStartInfo("https://github.com/"+GitHubRepository){UseShellExecute=true}); }
            catch(Exception){ Text("Repository","github.com/"+GitHubRepository); }
        };
        Btn("Start").Click+=delegate{Start();};
        Btn("Finish").Click+=delegate{
            result=completed&&!remove&&Switch("Launch").IsChecked==true?42:0;
            window.Close();
        };
        window.MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e){
            if(e.GetPosition(Get<Grid>("Stage")).Y<=56&&e.ButtonState==MouseButtonState.Pressed)window.DragMove();
        };
        window.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){if(e.Key==Key.Escape&&!working)window.Close();};
        window.Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs e){if(working)e.Cancel=true;};
        window.Closed+=delegate{timer.Stop();miu.Dispose();parent.Dispose();};
        timer.Tick+=delegate{Poll();};
        Labels();
        miu=new Companion(window);
        timer.Start();
    }
    void Slide(object sender,RoutedEventArgs e)
    {
        var box=(CheckBox)sender;
        if(!SystemParameters.ClientAreaAnimation||box.Template==null)return;
        var pin=box.Template.FindName("pin",box) as FrameworkElement;
        if(pin==null)return;
        var slide=new TranslateTransform();pin.RenderTransform=slide;
        double to=box.IsChecked==true?16:0;
        slide.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(16-to,to,TimeSpan.FromMilliseconds(180)){
            EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});
    }
    void FieldFocus(bool selected)
    {
        folder.Opacity=selected?1:0;
        Get<TextBlock>("PathLabel").Visibility=selected?Visibility.Collapsed:Visibility.Visible;
        Get<Border>("PathField").SetResourceReference(Border.BorderBrushProperty,selected?"Accent":"Edge");
    }
    static Color C(string hex){return (Color)ColorConverter.ConvertFromString("#"+hex);}
    void Paint(bool dark)
    {
        var res=window.Resources;
        Action<string,string,string> brush=(name,day,night)=>res[name]=new SolidColorBrush(C(dark?night:day));
        brush("Ground","F5F8FE","131B2C");brush("Ink","182135","EEF3FF");brush("Sub","344766","D6E3FC");
        brush("Muted","526580","B3C3E0");brush("Field","DAFFFFFF","B8182237");brush("Edge","BCD0DEEF","784F6181");
        brush("GlassEdge","EEFFFFFF","55C3D8FF");brush("Hover","92FFFFFF","24C2DCFF");
        brush("Track","98A9C2","637693");brush("SwitchOn","2869ED","4787FB");
        brush("Accent","225FE0","95C3FF");brush("OnAccent","FFFFFF","0F2344");brush("Line","DCEBFF","334566");
        brush("OrbitLine","A6FFFFFF","424EE4FC");brush("Glow","CBFFFFFF","AB96DCFF");
        brush("Flare","8B6BA3F9","BB8CE9FF");brush("Warning","B4344A","FFA2AA");
        Action<string,string,string> pool=(name,day,night)=>{
            var c=C(dark?night:day);var end=c;end.A=0;
            var mid=c;mid.A=(byte)(c.A*.45);
            var wash=new RadialGradientBrush(c,end);wash.GradientStops.Insert(1,new GradientStop(mid,.56));res[name]=wash;
        };
        pool("VioletPool","B9B8A6FF","BE443F91");pool("BluePool","B478C9FF","B0205B92");
        pool("SkyPool","98A1EFFF","8133728B");pool("HaloBrush","D4FFFFFF","88466C96");
        res["Card"]=new LinearGradientBrush(C(dark?"D92A3853":"EFFFFFFF"),C(dark?"DA202C44":"BCF9FBFF"),80);
        res["Main"]=new LinearGradientBrush(C(dark?"B2DFFF":"428AFD"),C(dark?"83B2FF":"2155D9"),90);
    }
    void Labels()
    {
        window.Title=remove?L("卸载 MIU AI PET","Uninstall MIU AI PET"):L("安装 MIU AI PET","Install MIU AI PET");
        Text("Version","V"+Assembly.GetExecutingAssembly().GetName().Version.ToString(3));
        Btn("Language").Content=english?"中文":"EN";
        Hint("Language",english?"简体中文":"English");Hint("Minimize",L("最小化","Minimize"));Hint("Close",L("关闭","Close"));
        Text("Platform",web||remove?L("Windows x64   ·   已内置 .NET","Windows x64   ·   .NET included"):L("浏览器功能需要 WebView2 运行库","Browser features need WebView2 Runtime"));
        Text("Repository","GitHub  ·  "+GitHubRepository);
        Hint("Git",L("访问 GitHub 项目主页","Open the project on GitHub")+" · github.com/"+GitHubRepository);
        Text("Title",remove?L("卸载 MIU","Uninstall MIU"):upgrade?L("更新 MIU","Update MIU"):L("欢迎使用 MIU","Welcome to MIU"));
        Text("Subtitle",remove?L("确定要从这台电脑移除 MIU AI PET 吗？","Remove MIU AI PET from this computer?"):
            upgrade?L("安装前会先备份你的设置和对话。","Your settings and chats will be backed up first."):
            L("独立安装，保留旧版应用和数据。","Your previous app and its data will stay intact."));
        Text("Location",L("安装位置","Install location"));Hint("Folder",L("安装位置","Install location"));Hint("Browse",L("选择文件夹","Choose folder"));
        Switch("AutoRun").Content=L("登录 Windows 时启动","Launch at Windows sign-in");
        Switch("Native").Content=L("添加到 Codex 宠物库","Add to the Codex pet library");
        Hint("Native",L("相同版本会跳过。同名旧宠物会先备份到 pet-backups。","Identical pets are skipped. Older copies go to pet-backups."));
        Text("Action",remove?L("确认卸载","Uninstall"):upgrade?L("安装更新","Install update"):L("开始安装","Install MIU"));
        Text("RemoveDetails",L("将移除应用、快捷方式和登录启动项。你的聊天记录、偏好设置和备份会保留在本机。","The app, shortcuts and login entry will be removed. Chats, preferences and backups will remain on your device."));
        Text("WorkingTitle",remove?L("正在卸载 MIU","Removing MIU"):upgrade?L("正在更新 MIU","Updating MIU"):L("正在安装 MIU","Installing MIU"));
        Text("Wait",L("请稍候，完成后会自动进入下一步。","This page will update when everything is ready."));
        Switch("Launch").Content=L("完成后启动 MIU AI PET","Launch MIU AI PET when finished");
        Validate();
        if(phase>=100)Finish();else if(working)Status();
    }
    bool Validate()
    {
        if(remove)return true;
        var shown=folder.Text;
        if(shown.Length>40&&shown.Length>3&&shown[1]==':'){
            int index=shown.IndexOf('\\',shown.Length-33);
            if(index>3)shown=shown.Substring(0,3)+"…"+shown.Substring(index);
        }
        Text("PathLabel",shown);
        string error=null,help="";
        try {
            var input=Environment.ExpandEnvironmentVariables(folder.Text.Trim());
            if(!Path.IsPathRooted(input)||input.Length<3||input.Contains("\"")||input.Contains("|")||input.Contains("*")||input.Contains("?")||
               (input[1]==':'&&input[2]!='\\'&&input[2]!='/')||(input[1]!=':'&&!input.StartsWith("\\\\")))throw new ArgumentException();
            location=Path.GetFullPath(input).TrimEnd('\\');
            var drive=Path.GetPathRoot(location);
            if(string.IsNullOrEmpty(drive)||location.Length<=drive.Length||File.Exists(location))throw new ArgumentException();
            folder.ToolTip=location;
            if(location.Length+5+longest>=260)error=L("路径过长，请选择更短的位置。","Choose a shorter path.");
            if(!upgrade&&(File.Exists(Path.Combine(location,"app","MIU-AI-PET.exe"))||File.Exists(Path.Combine(location,"MIU-AI-PET.exe"))||File.Exists(Path.Combine(location,"uninstall.exe"))))
                error=L("此位置已有应用，请选择独立的文件夹。","Another app exists here. Choose a separate folder.");
            help=L("需要 ","Requires ")+Math.Ceiling(total/1048576.0).ToString("N0")+" MB";
            if(drive.Length==3){
                long bytes=new DriveInfo(drive).AvailableFreeSpace;
                help+="    ·    "+L("可用 ","")+ (bytes/1073741824.0).ToString("N1")+" GB"+L(""," free");
                if(bytes<total)error=L("空间不足，请选择其他磁盘。","Not enough disk space. Choose another drive.");
            }
        } catch(Exception) {error=L("请输入有效的安装路径。","Enter a valid installation folder.");}
        Text("Space",error??help);
        Get<TextBlock>("Space").SetResourceReference(TextBlock.ForegroundProperty,error==null?"Muted":"Warning");
        Btn("Start").IsEnabled=error==null;
        return error==null;
    }
    void Page(string name)
    {
        foreach(var id in new[]{"Choose","Busy","Done"})Get<Grid>(id).Visibility=id==name?Visibility.Visible:Visibility.Collapsed;
        if(!SystemParameters.ClientAreaAnimation)return;
        var body=Get<Grid>("Body");var duration=TimeSpan.FromMilliseconds(270);
        body.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(0,1,duration));
        var slide=new DoubleAnimation(9,0,duration){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}};
        body.RenderTransform.BeginAnimation(TranslateTransform.YProperty,slide);
    }
    void Start()
    {
        if(working||!Validate())return;
        var plan="[Setup]\r\nFolder="+location+"\r\nLogin="+(Switch("AutoRun").IsChecked==true?"1":"0")+
            "\r\nNative="+(Switch("Native").IsChecked==true?"1":"0")+"\r\n";
        var file=Path.Combine(root,"request.ini");
        try {
            File.WriteAllText(file+".new",plan,Encoding.Unicode);
            File.Move(file+".new",file);
        }catch(IOException){phase=109;Finish();return;}
        working=true;miu.Working=true;
        Btn("Close").IsEnabled=false;Btn("Start").IsDefault=false;
        Page("Busy");Status();
    }
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
    static extern int GetPrivateProfileInt(string section,string name,int fallback,string file);
    void Poll()
    {
        if(parent.HasExited){if(!working)window.Close();else{phase=109;Finish();}return;}
        if(!working)return;
        int step=GetPrivateProfileInt("Work","Stage",phase,Path.Combine(root,"progress.ini"));
        if(step!=phase){
            phase=step;
            if(phase>=100){Finish();return;}
            Status();
        }
        double next=phase==0?0:phase==1?.025:phase==2?.055:phase==3?.96:.985;
        if(phase==2&&!remove){
            // Read only the current file; advance the cursor in the same order as NSIS.
            long bytes=written;
            while(current<files.Count){
                var item=files[current];
                try{
                    var info=new FileInfo(Path.Combine(location,"app",item.Key));
                    if(!info.Exists)break;
                    long n=Math.Min(info.Length,item.Value);bytes=written+n;
                    if(n<item.Value)break;
                    written=bytes;current++;
                }catch(IOException){break;}catch(UnauthorizedAccessException){break;}
            }
            if(total>0)next+=.89*bytes/total;
        }
        if(remove)next=phase==1?.28:phase==2?.71:next;
        progress=Math.Max(progress,next);
        Text("Percent",Math.Floor(progress*100)+"%");
        var fill=Get<Border>("Fill");
        double width=progress*Get<Grid>("Busy").ActualWidth;
        if(!SystemParameters.ClientAreaAnimation)fill.Width=width;
        else fill.BeginAnimation(FrameworkElement.WidthProperty,new DoubleAnimation(width,TimeSpan.FromMilliseconds(140)));
    }
    void Status()
    {
        Text("Step",phase==0?L("正在准备…","Preparing…"):
            phase==1?remove?L("正在退出应用…","Closing the app…"):L("正在备份设置和对话…","Backing up settings and chats…"):
            phase==2?remove?L("正在移除应用文件…","Removing app files…"):L("正在写入应用和角色资源…","Copying the app and character assets…"):
            phase==3?L("正在配置快捷方式…","Setting up shortcuts…"):L("正在添加 Codex 宠物…","Adding the Codex pet…"));
    }
    void Finish()
    {
        timer.Stop();working=miu.Working=false;
        completed=miu.Happy=phase==100;
        Btn("Close").IsEnabled=true;Btn("Finish").IsDefault=true;
        Switch("Launch").Visibility=completed&&!remove?Visibility.Visible:Visibility.Collapsed;
        Btn("Finish").Content=completed?L("完成","Finish"):L("关闭","Close");
        if(completed){
            Text("DoneTitle",remove?L("已卸载 MIU","MIU was removed"):L("一切就绪","You're all set"));
            Text("Summary",remove?L("聊天记录、偏好设置和备份仍保留在本机。","Chats, preferences and backups are still on this device."):
                Switch("Native").IsChecked==true?L("在 Codex 的宠物选择器中选择 MIU AI PET 即可使用。","Select MIU AI PET in the Codex pet picker to use it."):
                L("MIU AI PET 已安装到这台电脑。","MIU AI PET is installed on this computer."));
        }else{
            var mark=Get<System.Windows.Shapes.Path>("Tick");
            mark.Data=Geometry.Parse("M0,0 L22,22 M22,0 L0,22");
            mark.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty,"Warning");
            Text("DoneTitle",remove?L("卸载未完成","Uninstall incomplete"):phase==105?L("MIU 已安装","MIU is installed"):L("安装未完成","Setup incomplete"));
            Text("Summary",phase==101?L("此目录已有应用，请选择独立的安装位置。","Choose a separate folder for MIU."):
                phase==102?L("升级前备份失败，已保留原程序。","Backup failed. Your current app is intact."):
                phase==103?L("安装目录正在使用，请退出 MIU 后重试。","Close MIU, then try again."):
                phase==104?L("写入失败，请检查磁盘空间和目录权限。","Check disk space and folder permissions, then try again."):
                phase==105?L("未能添加可选的 Codex 宠物。桌面应用可以正常使用。","The optional Codex pet could not be added. You can still use MIU."):
                L("无法继续，请重新打开安装程序。","Please reopen the installer to continue."));
        }
        Page("Done");
    }
}

static class FolderPicker
{
    [ComImport,Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")]
    class Dialog {}
    [ComImport,Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IItem {
        void Bind(); void Parent();
        void GetDisplayName(uint type,[MarshalAs(UnmanagedType.LPWStr)] out string name);
    }
    [ComImport,Guid("42F85136-DB7E-439C-85F1-E4075D135FC8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDialog {
        [PreserveSig] int Show(IntPtr owner);
        void SetTypes(); void SetIndex(); void GetIndex(); void Advise(); void Unadvise();
        void SetOptions(uint flags); void GetOptions(out uint flags); void SetDefault(IItem item); void SetFolder(IItem item);
        void GetFolder(); void GetSelected(); void SetName(); void GetName();
        void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string name);
        void SetOK(); void SetLabel(); void GetResult(out IItem result);
    }
    [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int SHCreateItemFromParsingName(string path,IntPtr context,ref Guid iid,out IItem item);
    public static string Choose(IntPtr owner,string title,string path)
    {
        var dialog=(IDialog)new Dialog();
        try {
            uint options;dialog.GetOptions(out options);dialog.SetOptions(options|0x20|0x40|0x02000000);
            dialog.SetTitle(title);
            IItem item;Guid iid=typeof(IItem).GUID;
            while(!String.IsNullOrEmpty(path)&&!Directory.Exists(path))path=Path.GetDirectoryName(path);
            if(path!=null&&SHCreateItemFromParsingName(path,IntPtr.Zero,ref iid,out item)==0)dialog.SetFolder(item);
            if(dialog.Show(owner)!=0)return null;
            dialog.GetResult(out item);
            string selected;item.GetDisplayName(0x80058000,out selected);return selected;
        } finally {Marshal.ReleaseComObject(dialog);}
    }
}
