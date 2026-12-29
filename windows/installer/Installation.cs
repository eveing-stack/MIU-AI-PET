using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Microsoft.Win32;

// Runs in the extracted setup process. No application state is loaded when probing a new copy.
static class Installation
{
    internal static readonly string Version=Assembly.GetExecutingAssembly().GetName().Version.ToString(3);
    const string Name="EVEING.MIU.AIPet", Program=@"app\MIU-AI-PET.exe", Uninstall="uninstall.exe";
#if MIU_LAB
    const string Product=Lab.Key+@"\Product", RunKey=Lab.Key+@"\Login", Classes=Lab.Key+@"\Classes\";
    const string Local=Lab.Home+@"\Synthetic\Local", Config=Lab.Home+@"\Synthetic\Roaming";
    static readonly string[] Links={Lab.Home+@"\Desktop\MIU AI PET.lnk",Lab.Home+@"\Programs\MIU AI PET.lnk"};
#else
    const string Product=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\"+Name;
    const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run", Classes=@"Software\Classes\";
    static readonly string Local=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"MIU\AI PET");
    static readonly string Config=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),@"MIU\AI PET");
    static readonly string[] Links={Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"MIU AI PET.lnk"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"MIU AI PET.lnk")};
#endif
    const string ProgId=Name+".Transfer", Open=Classes+ProgId+@"\shell\open\command", Ext=Classes+".miu";
    static readonly StringComparer Compare=StringComparer.OrdinalIgnoreCase;
    static readonly string Temp=AppDomain.CurrentDomain.BaseDirectory;
    static string Quote(string value){return "\""+value+"\"";}
    static string Exe(string path){return Path.Combine(path,Program);}
    static bool Inside(string path,string parent){return (path+"\\").StartsWith(parent+"\\",StringComparison.OrdinalIgnoreCase);}
    static bool Overlaps(string path,string other){return Inside(path,other)||Inside(other,path);}
    internal static string Stage(string root,string path){return Path.Combine(path,".miu-stage-"+Path.GetFileName(root.TrimEnd('\\')));}
    internal static bool Unsupported(string path){return path.IndexOfAny(new[]{'%','~','[',']'})>=0;}
    static void Plain(string path)
    {
        for(string p=path;p!=null;p=Path.GetDirectoryName(p)){
            try{if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)throw new IOException("Linked folder or file");}
            catch(FileNotFoundException){}catch(DirectoryNotFoundException){}
        }
    }
    static IEnumerable<string> DataFolders()
    {
        yield return Local;yield return Config;
        string path=Path.Combine(Config,"storage-paths-v326.json");
        if(!File.Exists(path))yield break;
        Plain(path);
        if(new FileInfo(path).Length>32768)throw new IOException("Invalid data locator");
        var items=new JavaScriptSerializer().Deserialize<Dictionary<string,string>>(File.ReadAllText(path));
        foreach(var p in items.Values)yield return Path.GetFullPath(p).TrimEnd('\\');
    }
    static string Normalize(string path,Func<string,string,string> l=null)
    {
        string input=path.Replace('/','\\').TrimEnd('\\');
        if(!Regex.IsMatch(input,@"^[a-zA-Z]:\\."))throw new ArgumentException();
        if(Unsupported(input))throw new InvalidOperationException(l==null?"Unsupported folder":l("目录名不能含 %、~、[ 或 ]。","Choose a path without %, ~, [ or ]."));
        foreach(var part in input.Substring(3).Split('\\')){
            if(part.Length==0||part.EndsWith(".")||part.EndsWith(" ")||part.IndexOfAny(Path.GetInvalidFileNameChars())>=0||
                Regex.IsMatch(part,@"^(con|prn|aux|nul|com[1-9]|lpt[1-9])(\.|$)",RegexOptions.IgnoreCase))throw new ArgumentException();
        }
        string result=Path.GetFullPath(input);
#if MIU_LAB
        if(!Inside(result,Lab.Home+@"\Apps")&&!Inside(result,Lab.Cross))
            throw new InvalidOperationException((l==null?"":l("仅限测试目录 Apps 或 ","Use the test Apps folder or "))+Lab.Cross);
#endif
        var drive=new DriveInfo(Path.GetPathRoot(result));
        if(!drive.IsReady||drive.DriveType!=DriveType.Fixed&&drive.DriveType!=DriveType.Removable)throw new ArgumentException();
        Plain(result);
        if(File.Exists(result))throw new ArgumentException();
        return result;
    }
    internal static string Check(string input,string previous,long total,int longest,Func<string,string,string> l)
    {
        string p=Normalize(input,l);
        if(Stage(Temp,p).Length+6+longest>=260||p.Length+longest+40>=260)
            throw new InvalidOperationException(l("路径过长，请选择更短的位置。","Choose a shorter path."));
        if(previous!=""&&Overlaps(p,previous)&&!Compare.Equals(p,previous))
            throw new InvalidOperationException(l("请选择原目录或与它分开的新目录。","Use the original folder or a separate one."));
        if(DataFolders().Any(x=>Overlaps(p,x)))
            throw new InvalidOperationException(l("请选择资料主目录以外的文件夹。","Choose a folder outside your data folder."));
        if(!Compare.Equals(p,previous)&&Directory.Exists(p)&&Directory.EnumerateFileSystemEntries(p).Any())
            throw new InvalidOperationException(l("目录已有内容，请选择空文件夹。","Choose an empty folder for MIU."));
        if(new DriveInfo(Path.GetPathRoot(p)).AvailableFreeSpace<total+8*1024*1024)
            throw new InvalidOperationException(l("空间不足，请选择其他磁盘。","Not enough disk space. Choose another drive."));
        return p;
    }

    static string Read(string key,string name)
    {
        using(var k=Registry.CurrentUser.OpenSubKey(key))return k==null?"":k.GetValue(name,null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string??"";
    }
    static string Current()
    {
        string previous=Read(Product,"InstallLocation");
        if(previous=="")return "";
        previous=Normalize(previous);
        if(DataFolders().Any(x=>Overlaps(previous,x)))throw new IOException("Application overlaps personal data");
        var uninstaller=Path.Combine(previous,Uninstall);
        var dll=Path.Combine(previous,@"app\MIU-AI-PET.dll");
        Plain(Exe(previous));Plain(uninstaller);Plain(dll);
        if(!File.Exists(Exe(previous))||!File.Exists(uninstaller)||!File.Exists(dll)||File.Exists(Path.Combine(previous,@"app\portable.flag"))||
            !Compare.Equals(Read(Product,"UninstallString"),Quote(uninstaller))||
            Read(Product,"Publisher")!="EVEING"||FileVersionInfo.GetVersionInfo(Exe(previous)).ProductName!="MIU AI PET")
            throw new IOException("Invalid previous installation");
        return previous;
    }
    internal static bool ValidPrevious(string expected)
    {
        try{return Compare.Equals(Current(),expected);}
        catch(Exception ex){Log(ex);return false;}
    }
    static string Hash(string path)
    {
        using(var file=File.OpenRead(path))using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(file)).Replace("-","");
    }
    static string[][] Manifest()
    {
        var files=new List<string[]>();
        using(var input=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("Payload.txt"))){
            string line;
            while((line=input.ReadLine())!=null){
                var entry=line.Split('\t');entry[1]=@"app\"+entry[1].Replace('/','\\');files.Add(entry);
            }
        }
        return files.ToArray();
    }
    static int Execute(string exe,string args)
    {
        using(var p=Process.Start(new ProcessStartInfo(exe,args){WorkingDirectory=Path.GetDirectoryName(exe),UseShellExecute=false,CreateNoWindow=true})){
            if(!p.WaitForExit(args.StartsWith("--backup")?600000:15000))throw new IOException("Launch timed out");
            return p.ExitCode;
        }
    }
    static void Probe(string folder)
    {
        string output=Path.Combine(Temp,Guid.NewGuid().ToString("N")+".txt");
        if(Execute(Exe(folder),"--version --out "+Quote(output))!=0||File.ReadAllText(output).Trim()!=Version)
            throw new IOException("Version probe failed");
        File.Delete(output);
    }
    static string Stop(string old,bool backup)
    {
#if MIU_LAB
        if(!backup||!Directory.Exists(Config))return null;
        if(Environment.GetEnvironmentVariable("MIU_SETUP_FAULT")=="backup")throw new IOException("Simulated backup disk full",unchecked((int)0x80070070));
        var dir=Path.Combine(Lab.Home,"Backups");
#else
        if(Execute(Exe(old),"--quit")!=0)throw new IOException("Could not close MIU");
        System.Threading.Thread.Sleep(1200);
        if(!backup)return null;
        var dir=Path.Combine(Local,"backups");
#endif
        Directory.CreateDirectory(dir);
        var file=Path.Combine(dir,"before-upgrade-"+Guid.NewGuid()+".zip");
#if MIU_LAB
        var fixture=Path.Combine(Lab.Home,"old-backup.zip");
        if(File.Exists(fixture))File.Copy(fixture,file);
        else ZipFile.CreateFromDirectory(Config,file);
#else
        if(Execute(Exe(old),"--backup --out "+Quote(file))!=0||!File.Exists(file))throw new IOException("Backup failed");
#endif
        return Read(Product,"DisplayVersion")=="0.8.2"?file:null;
    }

    // Only the snapshot created by this transaction, and only after a successful switch.
    // 0.8.2's transfer format preserves user data without requiring its six stock assets.
    static string Metadata(ZipArchive zip,string name)
    {
        var entry=zip.GetEntry(name);
        if(entry==null||entry.Length>4*1024*1024)throw new InvalidDataException();
        using(var reader=new StreamReader(entry.Open()))return reader.ReadToEnd();
    }
    static string Digest(ZipArchiveEntry entry)
    {
        using(var input=entry.Open())using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(input)).Replace("-","");
    }
    static void CompactUpgrade(string file,string[][] files)
    {
        var temp=file+".part";
        bool created=false;
        try{
            Plain(file);
            using(var src=ZipFile.OpenRead(file)){
                var json=new JavaScriptSerializer();
                var header=(Dictionary<string,object>)json.DeserializeObject(Metadata(src,"manifest.json"));
                if((string)header["app"]!="MIU AI PET"||(string)header["version"]!="0.8.2"||(string)header["kind"]!="完整"||
                    (string)header["resources"]!="MIU-V2-HD")return;
                var names=((object[])header["files"]).Cast<string>().ToArray();
                var sums=Metadata(src,"checksums.sha256").Split(new[]{'\n'},StringSplitOptions.RemoveEmptyEntries)
                    .ToDictionary(line=>line.Substring(66).TrimEnd('\r'),line=>line.Substring(0,64));
                if(sums.Count!=names.Length||!new HashSet<string>(names).SetEquals(sums.Keys)||
                    src.Entries.Count!=names.Length+3||src.GetEntry("backup-version.json")==null)return;
                var assets=names.Where(n=>n.StartsWith("assets/",StringComparison.Ordinal)).ToArray();
                if(!new HashSet<string>(assets).SetEquals(new[]{"assets/character/hd-frames.zip","assets/character/atlas.png",
                    "assets/character/MIU-character-master.png","assets/animation-config.json",
                    "assets/native-pet/miu-ai-pet/pet.json","assets/native-pet/miu-ai-pet/spritesheet.webp"}))return;
                var known=files.ToDictionary(e=>e[1],e=>e[2],Compare);
                foreach(string name in assets){
                    string path=@"app\"+name.Replace('/','\\'),expected;
                    if(!PreviousFiles.TryGetValue(path,out expected)&&!known.TryGetValue(path,out expected))return;
                    if(!Compare.Equals(sums[name],expected)||!Compare.Equals(Digest(src.GetEntry(name)),expected))return;
                }
                var keep=names.Except(assets).ToArray();
                header["files"]=keep;header["kind"]="换机";
                var manifest=json.Serialize(header);
                var checks=string.Join("\n",keep.Select(n=>sums[n]+"  "+n));
                using(var output=ZipFile.Open(temp,ZipArchiveMode.Create)){
                    created=true;
                    foreach(string name in keep.Concat(new[]{"backup-version.json"}))
                        using(var input=src.GetEntry(name).Open())using(var dest=output.CreateEntry(name).Open())input.CopyTo(dest);
                    using(var writer=new StreamWriter(output.CreateEntry("manifest.json").Open()))writer.Write(manifest);
                    using(var writer=new StreamWriter(output.CreateEntry("checksums.sha256").Open()))writer.Write(checks);
                }
                using(var check=ZipFile.OpenRead(temp)){
                    if(Metadata(check,"manifest.json")!=manifest||Metadata(check,"checksums.sha256")!=checks||
                        Metadata(check,"backup-version.json")!=Metadata(src,"backup-version.json")||
                        keep.Any(n=>Digest(check.GetEntry(n))!=sums[n]))return;
                }
            }
            File.Replace(temp,file,null);
            created=false;
        }catch(Exception ex){Log(ex);}
        finally{if(created)try{File.Delete(temp);}catch(Exception ex){Log(ex);}}
    }
    static void Empty(string folder)
    {
        try{if(Directory.Exists(folder))Directory.Delete(folder,false);}
        catch(IOException){}catch(UnauthorizedAccessException){}
    }
    static void Prune(string root,string[][] files,bool removeRoot=true)
    {
        foreach(var folder in files.Select(e=>Path.GetDirectoryName(Path.Combine(root,e[1]))).Distinct().OrderByDescending(p=>p.Length))
            for(string p=folder;!Compare.Equals(p,root)&&Inside(p,root);p=Path.GetDirectoryName(p))Empty(p);
        if(removeRoot)Empty(root);
    }
    static void ClearStage(string stage,string[][] files)
    {
        foreach(string leaf in files.Select(e=>e[1]).Concat(new[]{Uninstall})){
            string path=Path.Combine(stage,leaf);
            try{Plain(path);File.Delete(path);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
        Prune(stage,files);
    }

    // Register only fields owned by MIU. Save every value and shortcut before changing it.
    sealed class ChangeSet
    {
        readonly Stack<Action> undo=new Stack<Action>();
        readonly List<string> discard=new List<string>();
        internal bool Rollback()
        {
            bool ok=true;
            while(undo.Count>0){try{undo.Pop()();}catch(Exception){ok=false;}}
            return ok;
        }
        internal void Finish()
        {
            foreach(var file in discard)try{File.Delete(file);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
        internal void Move(string from,string to,bool delete=false)
        {
            Plain(from);Plain(to);Directory.CreateDirectory(Path.GetDirectoryName(to));
            File.Move(from,to);
            undo.Push(()=>File.Move(to,from));
            if(delete)discard.Add(to);
        }
        void Set(string path,string name,object value)
        {
            using(var k=Registry.CurrentUser.CreateSubKey(path)){
                object original=k.GetValue(name,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
                var kind=original==null?RegistryValueKind.Unknown:k.GetValueKind(name);
                undo.Push(()=>{using(var key=Registry.CurrentUser.CreateSubKey(path)){
                    if(original==null)key.DeleteValue(name,false);else key.SetValue(name,original,kind);
                }});
                if(value==null)k.DeleteValue(name,false);else k.SetValue(name,value);
                if(!Object.Equals(k.GetValue(name),value))throw new IOException("Registry readback failed");
            }
        }
        void Shortcut(string file,string oldExe,string newExe)
        {
            Plain(file);
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic link=shell.CreateShortcut(file);
            byte[] original=File.Exists(file)?File.ReadAllBytes(file):null;
            if(original!=null&&!Compare.Equals((string)link.TargetPath,oldExe)){
                if(newExe==null)return;
                throw new IOException("Shortcut name already used");
            }
            undo.Push(()=>{if(original==null)File.Delete(file);else File.WriteAllBytes(file,original);});
            if(newExe==null){File.Delete(file);return;}
            link.TargetPath=newExe;
            link.WorkingDirectory=Path.GetDirectoryName(newExe);
            link.Arguments="";
            link.IconLocation=Path.Combine(Path.GetDirectoryName(newExe),@"assets\icons\miu.ico")+",0";
            link.Save();
            if(!Compare.Equals((string)shell.CreateShortcut(file).TargetPath,newExe))throw new IOException("Shortcut readback failed");
        }
        internal void Register(string old,string target,bool login)
        {
            bool remove=target==null;
            string prior=old==""?null:Exe(old),exe=remove?null:Exe(target);
            foreach(var path in Links)Shortcut(path,prior,exe);
            string command=Read(RunKey,Name);
            bool mine=prior!=null&&(Compare.Equals(command,Quote(prior)+" --login")||Compare.Equals(command,Quote(prior)));
            if(command!=""&&!mine&&!remove)throw new IOException("Login name already used");
            if(mine||login)Set(RunKey,Name,login?Quote(exe)+" --login":null);
            string open=Read(Open,"");
            const string suffix=" --open-package \"%1\"";
            bool owned=prior!=null&&Compare.Equals(open,Quote(prior)+suffix);
            if(!owned&&open!=""&&!remove)throw new IOException("File association in use");
            if(!remove||owned){
                Set(Classes+ProgId,"",remove?null:"MIU AI PET Transfer");
                Set(Classes+ProgId+@"\DefaultIcon","",remove?null:Quote(exe)+",0");
                Set(Open,"",remove?null:Quote(exe)+suffix);
                Set(Ext+@"\OpenWithProgids",ProgId,remove?null:"");
                string association=Read(Ext,"");
#if !MIU_LAB
                if(association=="")using(var key=Registry.ClassesRoot.OpenSubKey(".miu"))if(key!=null)association=key.GetValue("") as string??"";
#endif
                if(remove&&association==ProgId||!remove&&association=="")Set(Ext,"",remove?null:ProgId);
            }
            Set(Product,"DisplayName",remove?null:"MIU AI PET");
            Set(Product,"Publisher",remove?null:"EVEING");
            Set(Product,"DisplayVersion",remove?null:Version);
            Set(Product,"InstallLocation",target);
            Set(Product,"DisplayIcon",remove?null:Path.Combine(target,@"app\assets\icons\miu.ico"));
            Set(Product,"UninstallString",remove?null:Quote(Path.Combine(target,Uninstall)));
            Set(Product,"UninstallerSHA256",remove?null:Hash(Path.Combine(target,Uninstall)));
            if(old==""||remove)Set(Product,"WelcomePending",remove?null:(object)1);
#if MIU_LAB
            if(Environment.GetEnvironmentVariable("MIU_SETUP_FAULT")=="register")throw new IOException("Test registration rollback");
#else
            SHChangeNotify(0x08000000,0,IntPtr.Zero,IntPtr.Zero);
#endif
        }
    }
    [DllImport("shell32.dll")]static extern void SHChangeNotify(int id,int flags,IntPtr a,IntPtr b);

    // Names changed or retired since the verified 0.8.2 installer. Only exact originals are disposable.
    static readonly Dictionary<string,string> PreviousFiles=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){
        {@"app\MIU-AI-PET.deps.json","A08F01302EE04F94863DFA0F8658F1E7567BCC80A5933D40B4B57CA1D4D6F48D"},
        {@"app\MIU-AI-PET.dll","30F4988CE064043A4CD780AF6E051D3FE232BB2EBF4E392ECD8C8FD66C6B2C7C"},
        {@"app\MIU-AI-PET.exe","1E322433C3F8DECB2DCB161D5F7AF7E50C80F73A9F6D8C02D0EFB196773DDFD3"},
        {@"app\MIU.Renderer.dll","3957357520261AFF54728E5D1ED8743265E8B37E3B2EDEA4D918C3C9124F281B"},
        {@"app\THIRD-PARTY-NOTICES.txt","CBC6BF00899044414B871EFF5DFC2F815EF7BCFB444858DC384E22ADE6106938"},
        {@"app\version.json","02FB580A73129813C9AC6FE04D839942C8226F0DC4CAA421F73438304BB4A72F"},
        {@"app\assets\character\atlas.png","08886A1E7EFE02F05B522B588EADD9936F7B1A1D89004362DCA117AC40A98313"},
        {@"app\assets\character\hd-frames.zip","3E97020C3CB09AB37D1075E8D09BB4CA8AE0DD30D684521D23DFB8178706DAAC"},
        {@"app\scripts\MIU-AI-PET-Native.zip","A2862E6807E2B921032F4C0DF44C13F98C8C1B1000348366032183E829738E96"}
    };
    static int Apply(string target,string old,string stage,string[][] files,bool login,bool remove)
    {
        var changes=new ChangeSet();
        bool same=Compare.Equals(old,target);
        var backup=old==""?null:Path.Combine(old,".miu-old-"+Guid.NewGuid().ToString("N").Substring(0,16));
        try{
            if(old!=""){
                // Preserve unmatched files in place during moves. Never recursively delete old directories.
                var payload=files.ToDictionary(e=>e[1],e=>e[2],Compare);
                foreach(string name in payload.Keys.Union(PreviousFiles.Keys,Compare)){
                    string path=Path.Combine(old,name);Plain(path);
                    if(!File.Exists(path))continue;
                    string current,prior;
                    bool replacing=payload.TryGetValue(name,out current);
                    string actual=Hash(path);
                    bool matches=Compare.Equals(actual,current)||PreviousFiles.TryGetValue(name,out prior)&&Compare.Equals(actual,prior);
                    if(matches||!remove&&replacing&&(same||Compare.Equals(name,Program)))
                        changes.Move(path,Path.Combine(backup,name)+(matches?"":".bak"),matches);
                }
                string u=Path.Combine(old,Uninstall);
                if(File.Exists(u)){
                    string expected=Read(Product,"UninstallerSHA256");
                    if(expected!=""&&!Compare.Equals(Hash(u),expected))throw new IOException("Uninstaller was modified");
                    changes.Move(u,Path.Combine(backup,Uninstall+".bak"),expected!="");
                }
            }
            if(!remove){
                foreach(var entry in files)changes.Move(Path.Combine(stage,entry[1]),Path.Combine(target,entry[1]));
                changes.Move(Path.Combine(stage,Uninstall),Path.Combine(target,Uninstall));
                Probe(target);
            }
            changes.Register(old,remove?null:target,login&&!remove);
        }catch(Exception ex){
            Log(ex);
            bool restored=changes.Rollback();
            if(restored&&backup!=null)Prune(backup,files);
            if(restored&&!same)Prune(target,files,false);
            return restored?107:108;
        }
        changes.Finish();
        if(backup!=null){Prune(backup,files);if(remove||!same)Prune(old,files);}
        return 0;
    }
    static void Log(Exception ex)
    {
#if MIU_LAB
        try{File.AppendAllText(Lab.Home+@"\faults.txt",ex.ToString()+Environment.NewLine);}catch(Exception){}
#endif
    }
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
    static extern bool WritePrivateProfileString(string section,string key,string value,string file);
    static void Signal(int phase)
    {
        WritePrivateProfileString("Work","Stage",phase.ToString(),Path.Combine(Temp,"progress.ini"));
    }
    internal static int Run(string mode)
    {
        int error=101;
        try{
            var plan=File.ReadAllLines(Path.Combine(Temp,"plan.txt"));
            string target=Normalize(plan[0]),old=plan[1],stage=Stage(Temp,target);
            var files=Manifest();
            if(mode=="prepare"){
                if(!ValidPrevious(old))return 110;
                long size=files.Sum(e=>long.Parse(e[0]));
                Check(target,old,size,files.Max(e=>e[1].Length)-4,(a,b)=>b);
                error=104;
                if(Directory.Exists(stage))return 101;
                if(!Directory.Exists(target))File.WriteAllText(Path.Combine(Temp,"new-root"),"");
                Directory.CreateDirectory(stage);
                File.WriteAllText(Path.Combine(Temp,"stage.txt"),stage,System.Text.Encoding.Unicode);
                return 0;
            }
            bool remove=mode=="remove";
            if(remove){
                if(!Compare.Equals(target,old))return 101;
            }else{
                if(mode!="commit"&&mode!="abort")return 101;
                if(!Compare.Equals(File.ReadAllText(Path.Combine(Temp,"stage.txt")),stage))return 101;
                Plain(stage);
            }
            try{
                if(mode=="abort")return 104;
                if(!ValidPrevious(old))return 110;
                if(!remove){
                    error=106;
#if MIU_LAB
                    if(Environment.GetEnvironmentVariable("MIU_SETUP_FAULT")=="verify")File.AppendAllText(Path.Combine(stage,"app","version.json"),"!");
#endif
                    foreach(var entry in files){
                        string path=Path.Combine(stage,entry[1]);Plain(path);
                        if(new FileInfo(path).Length!=long.Parse(entry[0])||!Compare.Equals(Hash(path),entry[2]))return 106;
                    }
                    if(new FileInfo(Path.Combine(stage,Uninstall)).Length==0)return 106;
                    Probe(stage);
                    if(DataFolders().Any(x=>Overlaps(target,x))||!Compare.Equals(old,target)&&
                        Directory.EnumerateFileSystemEntries(target).Any(x=>!Compare.Equals(x,stage)))return 101;
                }
                string snapshot=null;
                if(old!=""){
                    if(!ValidPrevious(old))return 110;
                    Signal(1);error=remove?103:102;snapshot=Stop(old,!remove);
                }
                if(!ValidPrevious(old))return 110;
                Signal(remove?2:3);
                error=107;
                int result=Apply(target,old,stage,files,plan[2]=="1",remove);
                if(result==0&&snapshot!=null)CompactUpgrade(snapshot,files);
                return result;
            }finally{
                if(!remove){ClearStage(stage,files);if(File.Exists(Path.Combine(Temp,"new-root")))Empty(target);}
            }
        }catch(Exception ex){Log(ex);return error;}
    }
}
