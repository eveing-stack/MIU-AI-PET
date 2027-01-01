using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace Miu;
[Flags] enum StoragePayload { None=0, Originals=1, Outputs=2 }
sealed partial class Vault {
    readonly Store s;readonly Books b;
    public static readonly string[] Types={"完整","快速","原生宠物","人设","记忆","聊天","设置"};
    internal static readonly string[] Media={"assets/native-pet/miu-ai-pet/pet.json","assets/native-pet/miu-ai-pet/spritesheet.webp","assets/character/hd-frames.zip","assets/character/atlas.png","assets/character/MIU-character-master.png","assets/animation-config.json"};
    internal const string Companion="config/companion328.json", State="config/companion-state328.json", Stickers="stickers/", Registry="stickers/registry.json";
    static bool Sticker(string n)=>n.StartsWith(Stickers,StringComparison.Ordinal)&&StickerEngine.AllowedRelative(n[Stickers.Length..]);
    static readonly string[] cfg={"config/settings.json","config/personality.json","config/system-prompt.txt","db/memory.db","db/chat-history.db"};
    static readonly HashSet<string> settings=new(("base renderQuality renderAA renderScale renderPhysics renderShadow renderReflect renderRefract renderGlow renderEffects renderPower renderLoad renderVariable petVolume petSounds tapStickers idleStickers idleStickerRange idleStickerSounds reduceMotion videoPrompt reversePrompt audioAnalysis generation dailyLimitsEnabled provider api chat reason vision tools files code summary stt tts voice theme language fps realtime3d followPointer hoverAmplitude size sleep speed volume rate maxCalls maxTokens maxOut context timeout retry keep remindMinutes dailyReminders top mute proactive autoMemory smartMemory autoBackup hotkeys game snap petMode hkChat hkVoice hkHide hkMonitor hkStop hkShow hkReload ctrlEnter effort imageReverseInstruction videoReverseInstruction localStt speak apiVoice temperature streamUsage pricePerM dailyCost maxAttachmentMB").Split(' '),StringComparer.Ordinal);
    static readonly HashSet<string> persona=new("name user preset personality background tone humor energy professional length relationship".Split(' '));
    public Vault(Store s,Books b){this.s=s;this.b=b;}
    public string Asset(string n){if(!Media.Contains(n))throw new IOException("未知角色资源");var custom=Path.Combine(s.RestoredRoot,n);StoragePaths.Plain(custom);return File.Exists(custom)?custom:Path.Combine(U.App,n);}
    static HashSet<string> Choose(string scope)=>new(scope switch{"完整" or "换机"=>cfg.Concat(Media).Append(Companion).Append(State),"快速"=>cfg.Append(Companion).Append(State),"人设"=>cfg.Skip(1).Take(2),"记忆"=>cfg.Skip(3).Take(1),"聊天"=>cfg.Skip(4),"设置"=>cfg.Take(1).Append(Companion).Append(State),"原生宠物"=>Media.Take(2),_=>throw new IOException("未知备份范围")});
    static bool LocalValue(string text)=>Path.IsPathFullyQualified(text)||text.Contains(@":\")||text.Contains(":/")||text.StartsWith("~")||text.StartsWith("file:",StringComparison.OrdinalIgnoreCase);
    static JsonObject Clean(JsonObject src,bool profile){var j=new JsonObject();foreach(var p in src){
        if(!profile&&p.Key=="favoriteModels"&&p.Value is JsonObject stars){j[p.Key]=FavoritesForMove082(stars);continue;}
        if(!profile&&p.Key=="base"){var safe=SafeService082(U.S(src,"base"));if(safe!="")j[p.Key]=safe;continue;}
        if(Companion328.LegacyKey(p.Key,profile)){var value=Companion328.Legacy(p.Key,p.Value);if(value!=null)j[p.Key]=value;continue;}if(!(profile?persona:settings).Contains(p.Key)||p.Value is not JsonValue v)continue;
        if(v.TryGetValue<string>(out var t)){if(Books.SensitiveMemory(t)||LocalValue(t)&&p.Key is not ("imageReverseInstruction" or "videoReverseInstruction"))continue;
            if(Companion328.PrivateText(t)&&p.Key is not ("imageReverseInstruction" or "videoReverseInstruction"))continue;
            j[p.Key]=t;}else j[p.Key]=v.DeepClone();}return j;}
    static JsonObject Object(string f)=>JsonNode.Parse(File.ReadAllText(f)) as JsonObject??throw new IOException("备份配置无效");
    const long MiB=1024L*1024; const int MaxEntries=16384;
    const long MaxBytes=32768*MiB;
    static bool Original(string n)=>n.StartsWith("payload/originals/",StringComparison.Ordinal)&&Regex.IsMatch(n[18..],@"^[0-9A-F]{64}(?:\.[\p{L}0-9]{1,23})?$",RegexOptions.CultureInvariant);
    static bool Output(string n){if(!n.StartsWith("payload/output/",StringComparison.Ordinal))return false;return n.Length<520&&n[15..].Split('/').All(x=>x.Length is >0 and <180&&x!="."&&x!=".."&&!x.EndsWith('.')&&!x.EndsWith(' ')&&x.IndexOfAny(Path.GetInvalidFileNameChars())<0&&!StoragePaths.ForbiddenLeaf(x)&&!x.StartsWith(".miu-",StringComparison.OrdinalIgnoreCase)&&!Regex.IsMatch(x,@"^(CON|PRN|AUX|NUL|COM[1-9¹²³]|LPT[1-9¹²³])(?:\.|$)",RegexOptions.IgnoreCase));}
    static long Limit(string n)=>AppearanceFile(n)?AppearanceLimit(n):n==Registry?StickerEngine.MaxRegistryBytes:Sticker(n)?StickerEngine.MaxFileBytes:Original(n)||Output(n)?4096*MiB:n.EndsWith("hd-frames.zip")?1600*MiB:n.StartsWith("config/")?8*MiB:160*MiB;
    static string Stage(Store s){var p=Path.Combine(s.CacheRoot,".miu-"+U.Id());StoragePaths.Local(p);Directory.CreateDirectory(p);return p;}
    static void Cleanup(string stage){foreach(var file in Directory.GetFiles(stage))File.Delete(file);Directory.Delete(stage);}
    static void Text(ZipArchive zip,string name,string t){using var w=new StreamWriter(zip.CreateEntry(name).Open(),new UTF8Encoding(false));w.Write(t);}
    static string Pump(Stream i,Stream o,long expected,CancellationToken ct,TransferMeter082 meter=null){using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);byte[] buf=new byte[131072];int n;long length=0;while((n=i.Read(buf))>0){ct.ThrowIfCancellationRequested();if((length+=n)>expected)throw new IOException("文件长度已改变");o.Write(buf,0,n);hash.AppendData(buf,0,n);meter?.Add(n);}if(length!=expected)throw new IOException("文件长度不符");return Convert.ToHexString(hash.GetHashAndReset());}
    // Called off the UI thread. Local automatic backups retain the configured count;
    // shared/synced destinations are append-only (never delete another profile’s files).
    internal string AutoSnapshot(CancellationToken ct){using var lease=StorageLease.Enter(s);var root=s.SnapshotRoot;Directory.CreateDirectory(root);var day=DateTime.Now.ToString("yyyyMMdd");if(Directory.EnumerateFiles(root,"auto-"+day+"-*.zip").Any())return null;return Create("快速",Path.Combine(root,"auto-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".zip"),ct,null,true);}
    public string Create(string scope,string dest,CancellationToken ct,Action<string> progress=null,bool auto=false,string onlySid=null)=>Create(scope,dest,ct,progress,auto,onlySid,StoragePayload.None);
    internal string Create(string scope,string dest,CancellationToken ct,Action<string> progress,bool auto,string onlySid,StoragePayload payload,TransferMeter082 meter=null){
        using var activity=scope is "完整" or "换机"?StorageOperation326.Enter(s,true):null;
        using var lease=StorageLease.Enter(s);
        return CreateHeld(scope,dest,ct,progress,auto,onlySid,scope=="换机"?Everything082:payload,meter,false);
    }
    // An automatic safety copy runs under Restore's exclusive lease. Existing output files are never replaced.
    string CreateHeld(string scope,string dest,CancellationToken ct,Action<string> progress,bool auto,string onlySid,StoragePayload payload,TransferMeter082 meter,bool safety){
        dest=StoragePaths.Full(dest);if(File.Exists(dest))throw new IOException("备份已存在");var chosen=Choose(scope);if(payload.HasFlag(StoragePayload.Originals)&&!chosen.Contains(cfg[4]))throw new IOException("原件导出需要包含聊天索引");if(payload.HasFlag(StoragePayload.Outputs)&&onlySid!=null)throw new IOException("产物是整个资料夹，请从完整备份中选择");
        if(chosen.Contains(cfg[3])||chosen.Contains(cfg[4]))CheckSpace082((s.CacheRoot,2*((chosen.Contains(cfg[3])?s.Locations.Bytes("memory"):0)+(chosen.Contains(cfg[4])?s.Locations.Bytes("chat"):0))));
        var stage=Stage(s);var partial=dest+"."+U.Id()+".part";try{Directory.CreateDirectory(Path.GetDirectoryName(dest));var sums=new Dictionary<string,string>();var originals=new Dictionary<string,string>();long total=0;
            var plan=new List<(string Name,string Path,long Size)>();
            void Add(string n,string f){
                ct.ThrowIfCancellationRequested();StoragePaths.Plain(f);
                if(plan.Count>=MaxEntries-3)throw new IOException("备份项目过多");
                long len=new FileInfo(f).Length;
                if(len>Limit(n)||(total+=len)>MaxBytes)throw new IOException("备份项或总大小超出限制");
                plan.Add((n,f,len));
            }
                foreach(var n in chosen){var f=Path.Combine(stage,Path.GetFileName(n));if(n==Companion||n==State){var live=Path.Combine(s.Config,Path.GetFileName(n));StoragePaths.Plain(live);if(!File.Exists(live))continue;File.WriteAllText(f,Companion328.CareFile(live,n==State).ToJsonString(U.Opt));}else if(n==cfg[0]||n==cfg[1])File.WriteAllText(f,Clean(n==cfg[0]?s.S:s.P,n==cfg[1]).ToJsonString(U.Opt));else if(n==cfg[2])File.WriteAllText(f,U.Safe(s.Prompt));else if(n.StartsWith("db/")){bool mem=n==cfg[3];StorageMigration.Snapshot(mem?b.Mem:b.Chat,f,mem);using(var check=new Db(f,true))StorageMedia326.PortableSchema(check,mem);if(mem){using var compact=new Db(f);FilterMemory082(compact);compact.Query("vacuum");}else{using var d=new Db(f);if(onlySid!=null)StorageMedia326.FilterSession(d,onlySid);if(payload.HasFlag(StoragePayload.Originals))originals=StorageMedia326.Originals(d,s,safety);StorageMedia326.Portable(d);StorageMedia326.Reindex(d);d.Query("vacuum");}StorageMigration.Verify(f,mem);}else{
                    f=Asset(n);
                    if(scope!="原生宠物"&&(!File.Exists(f)||Official(n,f)))continue;
                }
                if(scope=="换机"&&!safety&&n==cfg[0]){
                    var prefs=Object(f);
                    foreach(var key in Store.DetailKeys)prefs.Remove(key);
                    prefs.Remove("renderQuality");prefs.Remove("fps");
                    File.WriteAllText(f,prefs.ToJsonString(U.Opt));
                }
                Add(n,f);}
                if(scope is "完整" or "换机"){
                AppearanceFiles(plan.First(x=>x.Name==cfg[4]).Path,Add);
                    var index=Path.Combine(s.Locations.Dir("stickers"),"registry.json");StoragePaths.Plain(index);
                    var items=Companion328.RegistryRows(File.Exists(index)?index:null);var reg=Path.Combine(stage,"sticker-registry.json");Companion328.WriteRegistry(reg,items);Add(Registry,reg);
                    foreach(var row in items.Where(a=>!a.Builtin)){var rel="files/"+row.Id[5..]+"."+row.Extension;var f=Path.Combine(s.Locations.Dir("stickers"),rel);StoragePaths.Plain(f);if(!File.Exists(f))throw new IOException("已登记的自定义贴纸缺失，请先检查表情收藏。");Add(Stickers+rel,f);}
                }
                foreach(var p in originals){string n="payload/originals/"+p.Key;Add(n,p.Value);}
                if(payload.HasFlag(StoragePayload.Outputs))foreach(var entry in s.Locations.Files("output")){if(Temporary082(entry.Rel))continue;
                    var n="payload/output/"+entry.Rel;if(!Output(n))throw new IOException("不支持的产物名称");if(StoragePaths.Same(entry.Path,partial))throw new IOException("请在产物目录以外生成备份");Add(n,entry.Path);}
            CheckSpace082((dest,total+1024L*plan.Count));
            meter?.Begin(safety?WorkView.L("正在备份本机数据","Backing up this PC"):WorkView.L("正在打包","Packing"),total);
            using(var file=new FileStream(partial,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            using(var zip=new ZipArchive(file,ZipArchiveMode.Create)){
                foreach(var entry in plan){
                    ct.ThrowIfCancellationRequested();var n=entry.Name;progress?.Invoke(n);
                    using var input=File.OpenRead(entry.Path);
                    using var output=zip.CreateEntry(n,n.EndsWith(".db")||n.EndsWith(".json")?CompressionLevel.Fastest:CompressionLevel.NoCompression).Open();
                    var digest=Pump(input,output,entry.Size,ct,meter);
                    if(Original(n)&&digest!=n.Substring(18,64))throw new IOException("附件校验失败");
                    if(Sticker(n)&&n!=Registry&&!StoragePaths.Compare.Equals(digest,n.Substring((Stickers+"files/").Length,64)))throw new IOException("贴纸内容摘要不符");
                    sums.Add(n,digest);
                }
                Text(zip,"manifest.json",JsonSerializer.Serialize(new{app="MIU AI PET",version=Program.Version,schema=1,database=1,resources="MIU-V3-RT",kind=scope,time=DateTimeOffset.Now,files=sums.Keys},U.Opt));Text(zip,"backup-version.json",JsonSerializer.Serialize(new{format=1,software=Program.Version,database=1}));Text(zip,"checksums.sha256",string.Join("\n",sums.Select(p=>p.Value+"  "+p.Key)));}
            ct.ThrowIfCancellationRequested();File.Move(partial,dest,false);if(auto&&StoragePaths.Same(Path.GetDirectoryName(dest),s.Backups)){if(StoragePaths.Same(s.SnapshotRoot,s.Backups))foreach(var f in new DirectoryInfo(s.Backups).GetFiles("auto-*.zip").Where(f=>Regex.IsMatch(f.Name,@"^auto-\d{8}-\d{6}\.zip$")).OrderByDescending(f=>f.LastWriteTimeUtc).Skip(Math.Clamp(s.Int("keep",5),1,30)))File.Delete(f.FullName);}return dest;
        }finally{if(File.Exists(partial))File.Delete(partial);Cleanup(stage);}}
    public void Restore(string zipPath,string scope,bool overwrite,CancellationToken ct,Action<string> progress=null)=>Restore(zipPath,scope,overwrite,ct,progress,StoragePayload.None);
    internal void Restore(string zipPath,string scope,bool overwrite,CancellationToken ct,Action<string> progress,StoragePayload payload,
        TransferMeter082 meter=null,TransferReport082 preview=null,string expectedIdentity=null){
        if(preview==null){b.CancelLearning();b.LastRecall="";}
        using var activity=StorageOperation326.Enter(s,preview==null);using var lease=StorageLease.Enter(s);var chosen=Choose(scope);var stage=Stage(s);string Temp()=>Path.Combine(stage,U.Id());
        var undo=new Stack<Action>();bool keepStage=false;try{
            StoragePaths.Plain(zipPath);
            using var source=new FileStream(zipPath,FileMode.Open,FileAccess.Read,FileShare.Read);
            if(source.Length>MaxBytes+32*MiB)throw new IOException("文件超过大小限制");
            using var z=new ZipArchive(source,ZipArchiveMode.Read);
            if(z.Entries.Count>MaxEntries||z.Entries.Any(e=>e.Length<0||e.Length>MaxBytes||e.FullName.Length>600)||z.Entries.Sum(e=>e.Length)>MaxBytes+9*MiB)throw new IOException("备份包超出限制");var allowed=Choose("完整");var names=new HashSet<string>(StoragePaths.Compare);
            foreach(var e in z.Entries)if(!names.Add(e.FullName)||!(allowed.Contains(e.FullName)||AppearanceFile(e.FullName)||Sticker(e.FullName)||Original(e.FullName)||Output(e.FullName)||e.FullName is "manifest.json" or "backup-version.json" or "checksums.sha256"))throw new IOException("未知或重复的备份路径");
            string Meta(string n){
                var e=z.GetEntry(n)??throw new IOException("缺少备份元数据");
                if(e.Length>3*MiB)throw new IOException("清单过大");
                using var i=e.Open();using var o=new MemoryStream();
                Pump(i,o,e.Length,ct);return new UTF8Encoding(false,true).GetString(o.ToArray()).TrimStart('\uFEFF');
            }
            string manifest=Meta("manifest.json"),version=Meta("backup-version.json"),checksums=Meta("checksums.sha256");
            var identity=Permissions326.Digest(manifest,version,checksums);
            if(expectedIdentity!=null&&identity!=expectedIdentity)throw new IOException(WorkView.L("文件已改变，请重新预览。","The file changed. Preview it again."));
            var options=new JsonDocumentOptions{AllowDuplicateProperties=false,MaxDepth=12};
            var man=JsonNode.Parse(manifest,null,options);var ver=JsonNode.Parse(version,null,options);if(U.S(man,"app")!="MIU AI PET"||U.S(man,"version") is not ("3.0.0" or "3.0.1" or "3.2.5" or "3.2.6" or "3.2.7" or "3.2.8" or "3.3.0" or "0.8.0" or "0.8.1" or "0.8.2" or "0.9.0" or "0.9.1" or Program.Version)||U.S(ver,"software")!=U.S(man,"version")||U.I(man,"schema",0)!=1||U.I(ver,"database",0)!=1||U.S(man,"resources")!=(U.S(man,"version") is "0.9.0" or "0.9.1" or Program.Version?"MIU-V3-RT":"MIU-V2-HD")||U.I(ver,"format",0)!=1||U.I(man,"database",0)!=1)throw new IOException("备份版本不兼容");
            var sums=new Dictionary<string,string>();foreach(var line in checksums.Split('\n',StringSplitOptions.RemoveEmptyEntries)){var a=line.TrimEnd('\r').Split("  ",2);if(a.Length!=2||!StorageMedia326.HashName(a[0])||!sums.TryAdd(a[1],a[0]))throw new IOException("校验清单无效");}
            var entries=(man["files"] as JsonArray??throw new IOException("无资源清单")).Select(n=>n.ToString()).ToArray();if(entries.Length!=sums.Count||!entries.ToHashSet().SetEquals(sums.Keys)||!sums.Keys.ToHashSet().SetEquals(names.Where(n=>allowed.Contains(n)||AppearanceFile(n)||Sticker(n)||Original(n)||Output(n))))throw new IOException("资源清单不一致");
            bool living=U.S(man,"version") is "3.2.8" or "3.3.0" or "0.8.0" or "0.8.1" or "0.8.2" or "0.9.0" or "0.9.1" or Program.Version;
            if(!living&&entries.Any(n=>n==Companion||n==State||Sticker(n))||U.S(man,"kind") is not ("完整" or "换机")&&entries.Any(Sticker)||living&&U.S(man,"kind")=="完整"&&(!entries.Contains(Registry)||!cfg.All(entries.Contains)))throw new IOException("完整备份的伙伴清单不一致");
            string kind=U.S(man,"kind");
            if(!Types.Contains(kind)&&kind!="换机"||kind=="换机"&&(!entries.Contains(Registry)||!cfg.All(entries.Contains)))throw new IOException("备份范围不完整");
            if(entries.Any(AppearanceFile)&&(U.S(man,"version") is not ("0.9.0" or "0.9.1" or Program.Version)||kind is not ("完整" or "换机")))
                throw new IOException("外观资源超出备份范围");
            var declared=Choose(kind);
            if(entries.Any(n=>allowed.Contains(n)&&!declared.Contains(n))||
                entries.Any(Original)&&!entries.Contains(cfg[4])||entries.Any(Output)&&kind is not ("完整" or "快速" or "换机"))
                throw new IOException("备份范围与清单不符");
            bool Take(string n)=>chosen.Contains(n)||((scope is "完整" or "换机")&&(Sticker(n)||AppearanceFile(n)))||
                Original(n)&&chosen.Contains(cfg[4])&&payload.HasFlag(StoragePayload.Originals)||Output(n)&&payload.HasFlag(StoragePayload.Outputs);
            var sizes=entries.ToDictionary(n=>n,n=>z.GetEntry(n)?.Length??throw new IOException("资源缺失"));
            if(sizes.Any(p=>p.Value>Limit(p.Key)))throw new IOException("备份项过大");
            CheckImportSpace082(sizes.Where(p=>Take(p.Key)).ToDictionary());
            meter?.Begin(WorkView.L("正在核对文件","Verifying files"),sizes.Values.Sum());
            var selected=new Dictionary<string,string>();foreach(var n in entries){ct.ThrowIfCancellationRequested();var e=z.GetEntry(n);bool take=Take(n)&&!(kind!="原生宠物"&&Official(n,e.Length,sums[n]));var f=take?Temp():null;using(var input=e.Open())using(var o=take?File.Open(f,FileMode.CreateNew):Stream.Null){var hash=Pump(input,o,e.Length,ct,meter);if(!StoragePaths.Compare.Equals(hash,sums[n])||Original(n)&&hash!=n.Substring(18,64)||Sticker(n)&&n!=Registry&&!StoragePaths.Compare.Equals(hash,n.Substring((Stickers+"files/").Length,64)))throw new IOException("校验失败："+n);}if(!take)continue;
                if(n.StartsWith("db/")){StorageMigration.Verify(f,n==cfg[3]);using(var check=new Db(f,true))StorageMedia326.PortableSchema(check,n==cfg[3]);if(n==cfg[3]){using var m=new Db(f);Books.EnsureMemory(m);FilterMemory082(m);}if(n==cfg[4]){using var d=new Db(f);StorageMedia326.Portable(d);StorageMedia326.Reindex(d);}}
                if(n==cfg[0]||n==cfg[1])File.WriteAllText(f,Clean(Object(f),n==cfg[1]).ToJsonString(U.Opt));if(n==cfg[2])File.WriteAllText(f,U.Safe(File.ReadAllText(f)));
                if(n.EndsWith("/pet.json")&&U.S(Object(f),"id")!="miu-ai-pet")throw new IOException("宠物 ID 不符");if(n==Media[2]){using var hd=ZipFile.OpenRead(f);if(hd.Entries.Count>5000||hd.Entries.Any(x=>!Regex.IsMatch(x.FullName,@"^[a-z-]+/[0-9]{4}\.png$")||x.Length>8000000))throw new IOException("动画帧包无效");}selected.Add(n,f);progress?.Invoke("验证 "+n);}
            foreach(var n in new[]{Companion,State})if(selected.TryGetValue(n,out var file))File.WriteAllText(file,Companion328.CareFile(file,n==State).ToJsonString(U.Opt));
            if(selected.TryGetValue(Registry,out var regFile)){var rows=Companion328.RegistryRows(regFile);var referenced=rows.Where(a=>!a.Builtin).Select(a=>Stickers+"files/"+a.Id[5..]+"."+a.Extension).ToHashSet();if(!referenced.SetEquals(selected.Keys.Where(n=>Sticker(n)&&n!=Registry)))throw new IOException("贴纸清单和图片不一致");Companion328.WriteRegistry(regFile,rows);}
            if(selected.Keys.Any(AppearanceFile))
                AppearanceFiles(selected.GetValueOrDefault(cfg[4]),incoming:selected,report:preview);
            if(!selected.Keys.Any(chosen.Contains))throw new IOException("备份不含所选类别");
            if(preview!=null){
                Describe082(preview,man,selected,source.Length,sizes.Values.Sum(),identity);
                return;
            }
            meter?.Begin(WorkView.L("正在备份本机数据","Backing up this PC"),0);
            bool media=selected.ContainsKey(cfg[4])||selected.ContainsKey(Registry);
            CreateHeld(media?"换机":"快速",Path.Combine(s.Backups,"before-restore-"+U.Id()+".zip"),ct,null,false,null,
                media?StoragePayload.Originals:StoragePayload.None,meter,true);
            var plan=new List<(string Name,string Src,string Dest,string Prior,bool Db)>();foreach(var pair in selected.OrderBy(p=>p.Key==Registry||p.Key==Catalog?1:0)){ct.ThrowIfCancellationRequested();var n=pair.Key;var f=pair.Value;bool db=n.StartsWith("db/");var dest=AppearanceFile(n)?LookPath(n):Sticker(n)?Path.Combine(s.Locations.Dir("stickers"),n[Stickers.Length..]):db?(n==cfg[3]?b.Mem:b.Chat):n.StartsWith("config/")?Path.Combine(s.Config,Path.GetFileName(n)):Original(n)?Path.Combine(s.Attachments,"objects",n[18..]):Output(n)?Path.Combine(s.OutputRoot,n[15..]):Path.Combine(s.RestoredRoot,n);
                StoragePaths.Plain(dest);bool exists=File.Exists(dest);var prior=exists?Temp():null;
                if(db){StorageMigration.CheckDbPath(dest);if(exists){StorageMigration.Snapshot(dest,prior,n==cfg[3]);if(!overwrite){var candidate=Temp();StorageMigration.Snapshot(prior,candidate,n==cfg[3]);using(var d=new Db(candidate))StorageMedia326.Merge(d,f,n==cfg[3]);f=candidate;}}
                    if(n==cfg[4]){using var d=new Db(f);StorageMedia326.Ensure(d);foreach(var org in selected.Keys.Where(Original))StorageMedia326.Bind(d,org[18..],Path.Combine(s.Attachments,"objects",org[18..]));}StorageMigration.Verify(f,n==cfg[3]);}
                else if(n==Catalog&&exists){
                    MiuStudio.LookBook.MergeCatalog(f,dest,overwrite);
                    StorageMigration.CopyFile(dest,prior,ct);
                }
                else if(living&&(n==cfg[0]||n==cfg[1])){
                    var local=exists?Object(dest):new JsonObject();var incoming=Object(f);
                    if(n==cfg[0])MergeSettings082(local,incoming,overwrite);
                    else if(overwrite||!exists)foreach(var p in incoming)local[p.Key]=p.Value?.DeepClone();
                    Companion328.Apply(local,incoming,overwrite,n==cfg[1]);File.WriteAllText(f,local.ToJsonString(U.Opt));if(exists)StorageMigration.CopyFile(dest,prior,ct);
                }else if((n==Companion||n==State)&&exists){if(!overwrite){var merged=Companion328.MergeFile(Companion328.CareFile(dest,n==State),Object(f),n==State);File.WriteAllText(f,merged.ToJsonString(U.Opt));}StorageMigration.CopyFile(dest,prior,ct);}
                else if(n==Registry&&exists){if(!overwrite){var rows=Companion328.RegistryRows(f).ToDictionary(a=>a.Id);foreach(var a in Companion328.RegistryRows(dest))rows[a.Id]=a;Companion328.WriteRegistry(f,rows.Values);}StorageMigration.CopyFile(dest,prior,ct);}
                else if(exists){if(Original(n)||Output(n)||Sticker(n)||AppearanceFile(n)){if(!StoragePaths.Compare.Equals(U.Hash(dest),sums[n]))throw new IOException("已有不同内容的产物或原件，未覆盖："+n);continue;}if(Media.Contains(n)&&!Official(n,dest)&&!StoragePaths.Compare.Equals(U.Hash(dest),sums[n])&&!overwrite)
                    throw new IOException("本机已有不同的自定义角色资源，未覆盖。 / Local custom asset conflict.");
                    if(!overwrite&&!Media.Contains(n)&&!(n==cfg[2]&&File.ReadAllText(dest)==Store.DefaultPrompt))continue;if(n==cfg[0]||n==cfg[1]){var local=Object(dest);foreach(var p in Object(f))local[p.Key]=p.Value?.DeepClone();File.WriteAllText(f,local.ToJsonString(U.Opt));}StorageMigration.CopyFile(dest,prior,ct);}plan.Add((n,f,dest,prior,db));}
            meter?.Begin(WorkView.L("正在导入","Importing"),plan.Sum(x=>new FileInfo(x.Src).Length));
            foreach(var item in plan){ct.ThrowIfCancellationRequested();Directory.CreateDirectory(Path.GetDirectoryName(item.Dest));StoragePaths.Plain(item.Dest);
                void Put(string f,bool replace){if(item.Db){using var src=new Db(f,true);using var target=new Db(item.Dest);src.CopyInto(target);if(f==item.Src)meter?.Add(new FileInfo(f).Length);}else{var tmp=Path.Combine(Path.GetDirectoryName(item.Dest),".miu-"+U.Id());try{StorageMigration.CopyFile(f,tmp,f==item.Src?ct:CancellationToken.None,f==item.Src?meter:null);File.Move(tmp,item.Dest,replace);}finally{if(File.Exists(tmp))File.Delete(tmp);}}}
                if(item.Prior==null&&File.Exists(item.Dest))throw new IOException("目标已出现，恢复已中止");if(item.Db||item.Prior!=null)undo.Push(()=>{if(item.Prior!=null)Put(item.Prior,true);else if(File.Exists(item.Dest))File.Delete(item.Dest);});Put(item.Src,item.Prior!=null);if(!item.Db&&item.Prior==null)undo.Push(()=>File.Delete(item.Dest));
                if(item.Db)StorageMigration.Verify(item.Dest,item.Name==cfg[3]);else if(U.Hash(item.Dest)!=U.Hash(item.Src))throw new IOException("恢复后读取校验失败");progress?.Invoke("已读取 "+item.Name);}ct.ThrowIfCancellationRequested();
        }catch(Exception ex){var errors=new List<Exception>();while(undo.Count>0)try{undo.Pop()();}catch(Exception roll){errors.Add(roll);}if(errors.Count>0){keepStage=true;errors.Insert(0,ex);throw new IOException("未能完成回滚；保留恢复材料："+stage,new AggregateException(errors));}throw;}finally{if(!keepStage)Cleanup(stage);}}
    public string Native(string dest){
        using var lease=StorageLease.Enter(s);
        var files=Media.Take(2).Select(Asset).ToArray();
        if(files.Any(f=>!File.Exists(f)))throw new IOException(WorkView.L(
            "缺少 Codex 原生宠物素材。请修复安装后再导出。","Codex pet files are missing. Repair the installation and try again."));
        var partial=dest+"."+U.Id()+".part";
        var fs=new FileStream(partial,FileMode.CreateNew,FileAccess.Write,FileShare.None);
        try{
            using(fs)using(var z=new ZipArchive(fs,ZipArchiveMode.Create))
                foreach(var f in files)z.CreateEntryFromFile(f,"miu-ai-pet/"+Path.GetFileName(f),CompressionLevel.NoCompression);
            File.Move(partial,dest,false);
            return dest;
        }finally{File.Delete(partial);}
    }
}

// Preserve the scheduler's actual JSON property names and wire types. Only properties
// declared by its DTO may cross machines; dictionary keys are data, never file names.
internal static class Companion328 {
    static readonly Regex Key=new(@"\A[\p{L}\p{N}_ .-]{1,96}\z",RegexOptions.CultureInvariant);
    static readonly Regex PrivateKey=new(@"(?:api.?key|token|grant|permission|allowlist|credential|secret|auth|password|cookie|endpoint|baseurl|profilepath|path|directory|cmd|command|shell|script|provider|proxy|connection|stringtable|dpapi|sandbox|consent|approved|trusted|root|url|uri|filename|executable)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    internal static bool PrivateText(string t)=>t.Length>16384||Regex.IsMatch(t,@"(?:[a-z]:[\\/]|\\\\|\b(?:file|https?|data):|(?:^|[\s=])(?:/[^\s/]|~[/\\]|%[a-z0-9_]+%[/\\]))",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    static bool SafeKey(string k)=>Key.IsMatch(k)&&!PrivateKey.IsMatch(k)&&!Data.SecretField(k)&&U.Safe(k)==k;
    internal static bool LegacyKey(string k,bool profile)=>SafeKey(k)&&(k is "livingState" or "livingLines" or "playTone"||profile&&(k==Persona328.PresetKey||k==Persona328.TemplateKey||Persona328.Dials.Any(d=>d.Key==k))||new[]{"care","mood","sticker","emoji","proactive"}.Any(p=>k.StartsWith(p,StringComparison.Ordinal)));
    static JsonNode Scrub(JsonNode n,int depth=0){if(n==null)return null;if(depth>8)throw new IOException("伙伴资料嵌套过深");
        if(n is JsonObject o){if(o.Count>512)throw new IOException("伙伴字典过大");var result=new JsonObject();foreach(var p in o)if(SafeKey(p.Key)&&Scrub(p.Value,depth+1) is JsonNode v)result.Add(p.Key,v);return result;}
        if(n is JsonArray a){if(a.Count>512)throw new IOException("伙伴数组过大");var result=new JsonArray();foreach(var x in a)if(Scrub(x,depth+1) is JsonNode v)result.Add(v);return result;}
        if(n is JsonValue j&&j.TryGetValue<string>(out var text))return PrivateText(text)?null:JsonValue.Create(U.Safe(text));return n.DeepClone();}
    internal static JsonNode Legacy(string k,JsonNode n){if((k is "livingState" or "livingLines")&&n is not (JsonArray or JsonObject))throw new IOException("伙伴状态或模板类型不符");return Scrub(n);}
    static byte[] ReadFile(string f,int limit){StoragePaths.Plain(f);using var r=File.OpenRead(f);if(r.Length<2||r.Length>limit)throw new IOException("伙伴数据大小无效");var b=new byte[(int)r.Length];r.ReadExactly(b);return b;}
    static JsonObject StrictObject(byte[] b)=>JsonNode.Parse(b,null,new JsonDocumentOptions{MaxDepth=16,AllowDuplicateProperties=false}) as JsonObject??throw new IOException("伙伴配置必须是对象");
    internal static List<StickerAsset> RegistryRows(string f){if(f==null)return new();var b=ReadFile(f,StickerEngine.MaxRegistryBytes);StrictObject(b);StickerEngine.ValidateRegistry(b);var rows=JsonSerializer.Deserialize<StickerEngine.Registry>(b).Items;
        string Text(string x)=>PrivateText(x)?"[已遮蔽]":U.Safe(x);return rows.Select(x=>x with{Name=Text(x.Name),Category=Text(x.Category),Tags=Text(x.Tags)}).ToList();}
    internal static void WriteRegistry(string f,IEnumerable<StickerAsset> rows){var b=JsonSerializer.SerializeToUtf8Bytes(new StickerEngine.Registry(1,rows.ToList()),U.Opt);StickerEngine.ValidateRegistry(b);File.WriteAllBytes(f,b);}
    static readonly JsonSerializerOptions CareJson=new(U.Opt){PropertyNamingPolicy=JsonNamingPolicy.CamelCase,PropertyNameCaseInsensitive=true};
    static readonly HashSet<string> CareFields=new("Schema DailyLimitMode DailyGreetingLimit Timing Minutes MinMinutes MaxMinutes Generation Voice Bubble Delivery Backoff UseMemory Fullscreen Meeting Focus AllowTasks QuietFrom QuietTo Quiet BubbleSeconds ModelTokens VoiceLimit CostLimit UnitPrice MinCooldown CloudVoice Lines".Split(' '));
    static readonly HashSet<string> StateFields=new("Day Count AIReserve VoiceCalls Estimate Last Next PauseUntil LastReply LastInteraction LastLine Unanswered MorningDay NightDay History".Split(' '));
    internal static JsonObject CareFile(string f,bool state){var src=StrictObject(ReadFile(f,1024*1024));var type=state?typeof(CareState328):typeof(CareConfig328);
        var props=type.GetProperties(System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Instance).Where(p=>p.CanRead&&p.CanWrite&&(state?StateFields:CareFields).Contains(p.Name)).ToDictionary(p=>p.Name,StringComparer.OrdinalIgnoreCase);var result=new JsonObject();
        foreach(var p in src){if(!props.TryGetValue(p.Key,out var prop))continue;var key=JsonNamingPolicy.CamelCase.ConvertName(prop.Name);if(result.ContainsKey(key))throw new IOException("重复的伙伴配置键");if(p.Value==null){if(Nullable.GetUnderlyingType(prop.PropertyType)!=null)result[key]=null;else throw new IOException("伙伴配置值为空");continue;}if(Scrub(p.Value) is not JsonNode value)continue;
            // Deserialization validates numbers, booleans, typed arrays/records and dates; reserialize to strip unknown fields in nested records.
            var wire=JsonSerializer.Deserialize(value.ToJsonString(),prop.PropertyType,CareJson);result[key]=JsonSerializer.SerializeToNode(wire,prop.PropertyType,CareJson);}
        if(src.Count!=0&&result.Count==0)throw new IOException("无法识别伙伴数据格式");
        if(state){var data=result.Deserialize<CareState328>(CareJson);if(data.Day==null||data.Count<0||data.VoiceCalls<0||data.AIReserve<0||!double.IsFinite(data.Estimate)||data.Estimate<0||data.Unanswered<0||data.History==null||data.History.Count>75||data.Day.Length>0&&!DateOnly.TryParseExact(data.Day,"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out _))throw new IOException("伙伴每日计数或日期无效");}
        else{var config=result.Deserialize<CareConfig328>(CareJson);if(config.Schema!=1)throw new IOException("伙伴配置版本不兼容");config.Validate();}return result;}
    static int Count(JsonObject o,string k)=>int.TryParse(o[k]?.ToString(),out var n)?n:0;
    internal static JsonObject MergeFile(JsonObject local,JsonObject inc,bool state){if(state){bool camel=inc.ContainsKey("day")||local.ContainsKey("day");string K(string n)=>camel?JsonNamingPolicy.CamelCase.ConvertName(n):n;var day=string.CompareOrdinal(inc[K("Day")]?.ToString(),local[K("Day")]?.ToString());if(day>0)return inc;if(day<0)return local;if(day==0){var result=(JsonObject)(Count(inc,K("Count"))>Count(local,K("Count"))?inc:local).DeepClone();foreach(var k in new[]{"Count","AIReserve","VoiceCalls","Unanswered"}.Select(K))if(local.ContainsKey(k)||inc.ContainsKey(k))result[k]=Math.Max(Count(local,k),Count(inc,k));if(local.ContainsKey(K("Estimate"))||inc.ContainsKey(K("Estimate")))result[K("Estimate")]=Math.Max(local[K("Estimate")]?.GetValue<double>()??0,inc[K("Estimate")]?.GetValue<double>()??0);return result;}}
        foreach(var p in inc)if(!local.ContainsKey(p.Key))local[p.Key]=p.Value?.DeepClone();return local;}
    internal static void Apply(JsonObject local,JsonObject inc,bool overwrite,bool profile){foreach(var p in inc){if(!LegacyKey(p.Key,profile)&&!profile)continue;
        if(overwrite||!local.ContainsKey(p.Key)||profile&&DefaultPersona(p.Key,local[p.Key]?.ToString()))local[p.Key]=p.Value?.DeepClone();else if(p.Key=="livingState"&&local[p.Key] is JsonObject a&&p.Value is JsonObject b)local[p.Key]=MergeFile((JsonObject)a.DeepClone(),b,true).DeepClone();}}
    static bool DefaultPersona(string k,string v)=>v==(k switch{"name"=>"MIU","user"=>"你","preset"=>"默认伙伴","personality"=>U.Preset("默认伙伴"),"background"=>"视觉创作者与开发者的桌面伙伴。","tone"=>"自然的简体中文","humor"=>"适度","energy"=>"活泼","professional"=>"认真","length"=>"简洁","relationship"=>"专属桌面伙伴",_=>null});
}
