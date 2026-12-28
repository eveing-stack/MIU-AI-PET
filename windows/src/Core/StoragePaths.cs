using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace Miu;

// The locator belongs to this machine/profile. It never enters a portable backup.
sealed class StoragePaths
{
    internal const string RootKey = "root", SnapshotKey = "snapshots";
    internal static readonly (string Key,string Label,string Leaf)[] Items = {
        ("chat","聊天与分析库","db"), ("memory","长期记忆库","db"), ("attachments","附件原件与缩略图","attachments"),
        ("stickers","贴纸注册表与导入图片","stickers"), ("output","生成产物","output"), ("prompts","提示词文件","prompts"), ("logs","活动日志","logs"),
        ("backups","本机备份","backups"), ("restored","已恢复的角色资源","restored"), ("cache","临时缓存","cache") };
    internal static readonly StringComparer Compare = StringComparer.OrdinalIgnoreCase;
    readonly Dictionary<string,string> overrides; string stamp;
    internal string DefaultRoot {get;} internal string Config {get;} internal string MachineRoot {get;}
    internal string Locator => Path.Combine(Config,"storage-paths-v326.json");
    internal string Root => overrides.GetValueOrDefault(RootKey,DefaultRoot);
    internal string SnapshotRoot => overrides.GetValueOrDefault(SnapshotKey,Dir("backups"));
    internal string Dir(string key) => key switch {RootKey=>Root, SnapshotKey=>SnapshotRoot,
        _=> overrides.GetValueOrDefault(key, Path.Combine(Root,Items.First(i=>i.Key==key).Leaf))};
    internal static string Database(string key) => key switch {"chat"=>"chat-history.db","memory"=>"memory.db",_=>null};
    internal StoragePaths(string test,bool portable){DefaultRoot=Full(test??(portable?Path.Combine(U.App,"data"):U.Local));
        Config=Full(test!=null?Path.Combine(test,"config"):portable?Path.Combine(U.App,"config"):U.Roam);
        MachineRoot=test!=null?Full(test):U.Local;
        overrides=new(); if(File.Exists(Locator)) {Plain(Locator); using var f=File.OpenRead(Locator);if(f.Length>32768)throw new IOException("存储位置配置过大");using var bytes=new MemoryStream();f.CopyTo(bytes);var data=bytes.ToArray();stamp=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(data));overrides=JsonSerializer.Deserialize<Dictionary<string,string>>(data)??throw new IOException("存储位置无效");}else stamp="";
        Validate();}
    StoragePaths(StoragePaths p,Dictionary<string,string> v){DefaultRoot=p.DefaultRoot;Config=p.Config;MachineRoot=p.MachineRoot;overrides=v;Validate();}
    internal StoragePaths Next(string key,string directory){var copy=new Dictionary<string,string>(overrides);
        if(key==RootKey) {foreach(var x in Items)copy.Remove(x.Key);} // Unified root explicitly resets item overrides; snapshot destination is independent.
        if(directory==null)copy.Remove(key);else copy[key]=Full(directory);
        return new StoragePaths(this,copy);}
    string Fingerprint()=>File.Exists(Locator)?U.Hash(Locator):"";
    internal bool IsCurrent()=>stamp==Fingerprint();
    internal void Persist(){var text=JsonSerializer.Serialize(overrides,U.Opt);stamp=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text)));U.Atomic(Locator,text);}
    internal static string Full(string path){if(string.IsNullOrWhiteSpace(path)||!Path.IsPathFullyQualified(path)||path.StartsWith(@"\\?\")||path.StartsWith(@"\\.\")||path.Contains('\0'))throw new IOException("请选择绝对目录路径");
        var p=Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));if(p.Substring(Path.GetPathRoot(p).Length).Contains(':')||p.Split('\\','/').Any(c=>c.EndsWith('.')||c.EndsWith(' ')))throw new IOException("路径包含无效字符");return p;}
    internal static bool Same(string a,string b)=>Compare.Equals(Full(a),Full(b));
    internal static bool Inside(string path,string parent)=>Same(path,parent)||Full(path).StartsWith(Path.TrimEndingDirectorySeparator(Full(parent))+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
    internal static bool Overlap(string a,string b)=>Inside(a,b)||Inside(b,a);
    internal static void Plain(string path){for(var p=Full(path);p!=null;p=Path.GetDirectoryName(p)){
        try {var attrs=File.GetAttributes(p);if((attrs&FileAttributes.ReparsePoint)!=0) throw new IOException("不支持链接或云占位路径："+p);}
        catch(FileNotFoundException){}catch(DirectoryNotFoundException){} }}
    [DllImport("cldapi.dll",CharSet=CharSet.Unicode)] static extern int CfGetSyncRootInfoByPath(string path,int info,byte[] buffer,uint size,out uint used);
    internal static void Local(string p){p=Full(p);var root=Path.GetPathRoot(p);if(root.StartsWith(@"\\")||new DriveInfo(root).DriveType!=DriveType.Fixed)throw new IOException("活库必须在本机固定磁盘；网络目录可用作备份保存位置。");
        Plain(p);var tokens=p.Split('\\','/');if(tokens.Any(x=>new[]{"OneDrive","Dropbox","Google Drive","GoogleDrive","iCloudDrive","iCloud Drive","Box Sync","SynologyDrive","百度网盘","坚果云"}.Any(n=>Compare.Equals(x,n)||x.StartsWith(n+" - ",StringComparison.OrdinalIgnoreCase))))throw new IOException("同步目录只能用作备份保存位置。");
        foreach(var name in new[]{"OneDrive","OneDriveConsumer","OneDriveCommercial","Dropbox"})if(Environment.GetEnvironmentVariable(name) is string env&&Path.IsPathFullyQualified(env)&&Inside(p,env))throw new IOException("同步目录只能用作备份保存位置。");
        string existing=p;while(!Directory.Exists(existing))existing=Path.GetDirectoryName(existing)??throw new IOException("找不到本机卷");
        var hr=CfGetSyncRootInfoByPath(existing,0,new byte[4096],4096,out _);
        if(hr>=0||hr==unchecked((int)0x8007007a)||hr==unchecked((int)0x800700ea))throw new IOException("Windows 同步根不能保存活动资料库；请设为备份保存位置。");
        if(hr!=unchecked((int)0x80070001)&&hr!=unchecked((int)0x80070178)&&hr!=unchecked((int)0x80070195)&&hr!=unchecked((int)0x80070186)&&hr!=unchecked((int)0x80070032)&&hr!=unchecked((int)0x80070490))throw new IOException($"无法确认同步状态（{hr:X8}）");}
    internal IEnumerable<string> Protected(){yield return Config;yield return Path.Combine(MachineRoot,"credentials");yield return Path.Combine(MachineRoot,"permissions");foreach(var n in new[]{".codex",".ssh",".aws",".azure"})yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),n);
        foreach(var name in new[]{"isolated-browser","browser-profile"})yield return Path.Combine(DefaultRoot,name);}
    static bool ProtectedLocation(string p)=>p.Split('\\','/').Any(x=>ForbiddenLeaf(x)||x.Equals("User Data",StringComparison.OrdinalIgnoreCase)||x.Equals("System32",StringComparison.OrdinalIgnoreCase));
    void Validate(){if(overrides.Keys.Any(k=>k!=RootKey&&k!=SnapshotKey&&!Items.Any(i=>i.Key==k)))throw new IOException("未知存储类别");
        Local(Root);if(Same(Root,Path.GetPathRoot(Root))||(!Same(Root,DefaultRoot)&&ProtectedLocation(Root)))throw new IOException("请选择磁盘内的专用目录");
        if(!Same(Root,DefaultRoot)&&Protected().Any(p=>Overlap(Root,p)))throw new IOException(WorkView.L("请选择其他文件夹，资料不能保存在本机配置或私密资料文件夹中。","Choose a different folder. This one contains settings or private data."));
        for(int i=0;i<Items.Length;i++){var k=Items[i].Key;var d=Dir(k);Local(d);if(ProtectedLocation(d)||Same(d,Root)||Same(d,Path.GetPathRoot(d))||Protected().Any(p=>Overlap(d,p)))throw new IOException("请为资料类别选择独立子目录");
            for(int j=0;j<i;j++)if(Overlap(d,Dir(Items[j].Key))&&!(Database(k)!=null&&Database(Items[j].Key)!=null&&Same(d,Dir(Items[j].Key))))throw new IOException("分项目录不能嵌套或共用");}
        if(overrides.ContainsKey(SnapshotKey)){var d=Full(SnapshotRoot);if(Protected().Any(x=>Overlap(d,x))||Items.Any(i=>i.Key!="backups"&&Overlap(d,Dir(i.Key))))throw new IOException("备份保存位置应与活动资料分开");}}
    internal IEnumerable<(string Rel,string Path)> Files(string key){var dir=Dir(key);if(!Directory.Exists(dir))yield break;Plain(dir);
        if(Database(key) is string db){var f=Path.Combine(dir,db);Plain(f);if(File.Exists(f))yield return(db,f);yield break;}
        if(Database(key)==null&&Protected().Any(x=>Overlap(dir,x)))throw new IOException("目录包含本机私密资料");
        if(key=="stickers") {
            var registry=Path.Combine(dir,"registry.json");Plain(registry);if(File.Exists(registry))yield return ("registry.json",registry);
            var images=Path.Combine(dir,"files");Plain(images);if(Directory.Exists(images))foreach(var p in Directory.EnumerateFileSystemEntries(images)){
                string rel="files/"+Path.GetFileName(p);if(!StickerImage(rel))continue;Plain(p);if(!File.Exists(p))throw new IOException("贴纸对象不是文件");yield return(rel,p);}
            yield break;
        }
        if(key=="logs"||key=="restored"){var names=key=="logs"?new[]{"activity.jsonl","activity.jsonl.old"}:Vault.Media;foreach(var n in names){var f=Path.Combine(dir,n);Plain(f);if(File.Exists(f))yield return(n,f);}yield break;}
        var stack=new Stack<string>();stack.Push(dir);while(stack.Count>0){var folder=stack.Pop();foreach(var path in Directory.EnumerateFileSystemEntries(folder)){
            var leaf=Path.GetFileName(path);if(leaf.StartsWith(".miu-",StringComparison.OrdinalIgnoreCase)||ForbiddenLeaf(leaf))continue;
            Plain(path);if(Directory.Exists(path)){if(key!="backups")stack.Push(path);}else if(key!="backups"||leaf.EndsWith(".zip",StringComparison.OrdinalIgnoreCase))yield return(Path.GetRelativePath(dir,path).Replace('\\','/'),path);}}}
    internal static bool StickerImage(string rel)=>rel.StartsWith("files/",StringComparison.Ordinal)&&StickerEngine.AllowedRelative(rel);
    internal static bool ForbiddenLeaf(string leaf)=>leaf.StartsWith("permissions-",StringComparison.OrdinalIgnoreCase)||leaf.EndsWith(".dpapi",StringComparison.OrdinalIgnoreCase)||new[]{"credentials","permissions","auth.json","settings.json","storage-paths-v326.json","Cookies","Login Data","browser-profile","isolated-browser",".codex",".ssh",".env"}.Contains(leaf,Compare);
    internal long Bytes(string key){long n=0;foreach(var f in Files(key)){n=checked(n+new FileInfo(f.Path).Length);if(Database(key)!=null)foreach(var ext in new[]{"-wal","-shm","-journal"}){Plain(f.Path+ext);if(File.Exists(f.Path+ext))n+=new FileInfo(f.Path+ext).Length;}}return n;}
}
