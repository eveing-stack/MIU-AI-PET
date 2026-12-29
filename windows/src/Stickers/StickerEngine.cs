using System;
using System.IO;
using System.Linq;
using MiuStudio;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
namespace Miu;

internal sealed record StickerAsset(string Id,string Name,string Category,string Tags,string Extension="",bool Favorite=false,bool Automatic=true,int Uses=0,long Recent=0,bool Hidden=false) {
    internal bool Builtin=>Id.StartsWith("miu-",StringComparison.Ordinal);
}
internal sealed class StickerEngine {
    public const int MaxFileBytes=8*1024*1024, MaxRegistryBytes=256*1024, MaxImports=192;
    readonly Store store;
    internal LookBook Appearance=>store.Appearance;
    readonly Engine app;
    internal int TargetHz=>store.TargetHz(app?.Pet?.DisplayHz??60);
    internal bool LimitBackground=>store.Bool("renderLoad")&&(Health.BlenderBusy||app?.Pet?.HighPressure==true);
    internal readonly StickerStage Stage;
    static readonly Regex User=new(@"\Auser-[a-f0-9]{64}\z"), FileKey=new(@"\Afiles/[a-f0-9]{64}\.(?:png|apng|webp|gif)\z");
    static readonly string[] Ext={"png","gif","webp","apng"};
    static StickerAsset B(string clip,string name,string category,string tags)=>new("miu-"+clip,name,category,clip+" "+tags);
    internal static readonly StickerAsset[] Builtins={B("greeting","打个招呼","日常","greet hello greeting morning hi 问候 早安 你好"),B("wink","眨眨眼","心情","playful tease cheeky 调皮 俏皮 偷笑"),B("happy","开心","心情","joy smile glad 开心 快乐"),B("success","完成啦","工作","celebrate celebration task-complete complete completed done 庆祝 成功 完成"),B("sleep","晚安","日常","sleepy goodnight night tired 困倦 睡觉 晚安"),B("thinking","想一想","工作","think thoughtful curious 思考 疑惑"),B("excited","好兴奋","心情","excited excitement 兴奋 激动"),B("surprised","咦？","心情","surprise astonished 惊讶"),B("working","工作中","工作","work focus busy 专注 工作"),B("coding","写代码","工作","code coding 编程"),B("failed","没关系","工作","failure error task-failed sad 失败 错误 委屈"),B("waiting","等一等","日常","wait 等待"),B("wake-up","醒来啦","日常","wake wakeup 起床 苏醒"),B("angry","有点气","心情","mad angry 生气"),B("idle","陪着你","日常","idle relaxed care 在场 陪伴 关心"),B("deep-idle","放空片刻","日常","rest quiet calm 放松 休息")};
    static readonly Dictionary<string,StickerAsset> Default=Builtins.ToDictionary(x=>x.Id,StringComparer.Ordinal);
    internal sealed record Registry(int Version,List<StickerAsset> Items);
    public StickerEngine(Engine e):this(e.S){app=e;}
    internal bool Realtime=>store.Bool("realtime3d");
    internal StickerEngine(Store s){store=s;Stage=new StickerStage(this);}
    string Root=>store.Locations.Dir("stickers"); string Index=>Path.Combine(Root,"registry.json");
    public static bool AllowedRelative(string rel)=>rel=="registry.json"||rel!=null&&FileKey.IsMatch(rel);
    internal static bool ValidId(string id)=>id!=null&&(Default.ContainsKey(id)||User.IsMatch(id));
    static bool Clean(string s,int n)=>s!=null&&s.Length<=n&&!s.Any(char.IsControl)&&s.IndexOfAny(new[]{'/','\\',':'})<0;
    static bool Valid(StickerAsset x)=>x!=null&&ValidId(x.Id)&&Clean(x.Name,64)&&!string.IsNullOrWhiteSpace(x.Name)&&Clean(x.Category,32)&&Clean(x.Tags,256)&&x.Uses>=0&&x.Recent>=0&&(x.Builtin?x.Extension=="":Ext.Contains(x.Extension));
    public static void ValidateRegistry(byte[] data){_ = Parse(data);}
    static List<StickerAsset> Parse(byte[] data){if(data.Length>MaxRegistryBytes)throw new InvalidDataException("表情索引过大");var r=JsonSerializer.Deserialize<Registry>(data);if(r?.Version!=1||r.Items==null||r.Items.Count>MaxImports+Builtins.Length||r.Items.Any(x=>!Valid(x))||r.Items.Select(x=>x.Id).Distinct().Count()!=r.Items.Count)throw new InvalidDataException("表情索引内容无效");return r.Items;}
    Dictionary<string,StickerAsset> Read(){var d=new Dictionary<string,StickerAsset>(Default);StoragePaths.Plain(Index);if(File.Exists(Index))foreach(var x in Parse(ReadSmall(Index,MaxRegistryBytes)))d[x.Id]=x;return d;}
    void Write(Dictionary<string,StickerAsset>d){var data=JsonSerializer.Serialize(new Registry(1,d.Values.ToList()),U.Opt);if(System.Text.Encoding.UTF8.GetByteCount(data)>MaxRegistryBytes)throw new IOException("表情索引已满");U.Atomic(Index,data);}
    static byte[] ReadSmall(string p,int max){StoragePaths.Plain(p);using var f=File.OpenRead(p);if(f.Length<=0||f.Length>max)throw new IOException("表情文件大小超过限制");var b=new byte[(int)f.Length];f.ReadExactly(b);return b;}
    string Managed(StickerAsset a){if(a.Builtin||!Valid(a))throw new InvalidDataException();var p=Path.Combine(Root,"files",a.Id[5..]+"."+a.Extension);StoragePaths.Plain(p);return p;}
    internal IReadOnlyList<StickerAsset> Search(string query="",string group="全部"){using var l=store.HoldStorage();using var mutex=StorageLease.Enter(store);var q=(query??"").Trim();var seq=Read().Values.Where(x=>!x.Hidden&&(group switch{"收藏"=>x.Favorite,"最近"=>x.Recent>0,"我的"=>!x.Builtin,"MIU"=>x.Builtin,"全部"=>true,_=>x.Category==group})&&(x.Name+" "+x.Category+" "+x.Tags+" "+x.Id).Contains(q,StringComparison.OrdinalIgnoreCase));return (group=="最近"?seq.OrderByDescending(x=>x.Recent):seq).ToArray();}
    internal StickerAsset Get(string id){if(!ValidId(id))return null;using var l=store.HoldStorage();using var mutex=StorageLease.Enter(store);return Read().GetValueOrDefault(id);}
    void Change(string id,Func<StickerAsset,StickerAsset> change){using var l=store.HoldStorage();using var mutex=StorageLease.Enter(store);var d=Read();if(!ValidId(id)||!d.TryGetValue(id,out var a))throw new IOException("表情不存在");var next=change(a);if(!Valid(next))throw new IOException("名称、分类或标签无效（请勿输入路径）");d[id]=next;Write(d);}
    public string Marker(string id)=>ValidId(id)?"[[sticker:"+id+"]]":"";
    public void Use(string id)=>Change(id,a=>a with{Recent=DateTime.UtcNow.Ticks,Uses=a.Uses==int.MaxValue?a.Uses:a.Uses+1});
    public void Favorite(string id,bool on)=>Change(id,a=>a with{Favorite=on});
    public void Rename(string id,string name)=>Change(id,a=>a with{Name=name.Trim()});
    public void Edit(string id,string name,string category,string tags,bool automatic)=>Change(id,a=>a with{Name=name.Trim(),Category=category.Trim(),Tags=tags.Trim(),Automatic=automatic});
    public void Remove(string id){using var l=store.HoldStorage();using var mutex=StorageLease.Enter(store);var d=Read();if(!ValidId(id)||!d.TryGetValue(id,out var a))return;if(a.Builtin)d[id]=a with{Hidden=true,Automatic=false,Favorite=false};else d.Remove(id);Write(d);if(!a.Builtin)File.Delete(Managed(a));Flush();}
    public void RestoreDefaults(){using var l=store.HoldStorage();using var mutex=StorageLease.Enter(store);var d=Read();foreach(var b in Builtins)d[b.Id]=b with{Uses=d[b.Id].Uses,Recent=d[b.Id].Recent};Write(d);}
    readonly object mediaGate=new();
    public string Match(string intent){var q=(intent??"").Trim();if(q.Length is 0 or >64||!Clean(q,64))return "";try{using var l=store.HoldStorage();using var mutex=StorageLease.Enter(store);foreach(var a in Read().Values.Where(x=>!x.Hidden&&x.Automatic&&(string.Equals(x.Name,q,StringComparison.OrdinalIgnoreCase)||x.Tags.Split(new[]{' ',',','，',';','；'},StringSplitOptions.RemoveEmptyEntries).Contains(q,StringComparer.OrdinalIgnoreCase))).OrderByDescending(x=>x.Favorite).ThenBy(x=>x.Recent)){if(a.Builtin?Default.ContainsKey(a.Id):File.Exists(Managed(a))&&U.Hash(Managed(a)).Equals(a.Id[5..],StringComparison.OrdinalIgnoreCase))return a.Id;}}catch(IOException){}return "";}
    public StickerAsset Import(string source){var b=ReadSmall(source,MaxFileBytes);string ext=StickerCodec.Format(b);_ = StickerCodec.Decode(b,ext);string hash=Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant(),id="user-"+hash;using var l=store.HoldStorage();using var mutex=StorageLease.Enter(store);var d=Read();if(!d.TryGetValue(id,out var a)){if(d.Values.Count(v=>!v.Builtin)>=MaxImports)throw new IOException("自定义表情已满");string name=Path.GetFileNameWithoutExtension(source);name=string.Concat(name.Where(c=>!char.IsControl(c)&&c!=':').Take(64)).Trim();a=new(id,name.Length==0?"新表情":name,"我的","",ext,Automatic:false);d.Add(id,a);}string file=Managed(a);Directory.CreateDirectory(Path.GetDirectoryName(file));if(!File.Exists(file)||!U.Hash(file).Equals(hash,StringComparison.OrdinalIgnoreCase)){string tmp=file+"."+U.Id()+".tmp";try{File.WriteAllBytes(tmp,b);File.Move(tmp,file,true);}finally{File.Delete(tmp);}}Write(d);return a;}
    internal void CheckDestination(string dest){
        StoragePaths.Plain(dest);
        if(StoragePaths.Inside(dest,Root)||StoragePaths.Inside(dest,Appearance.Folder))
            throw new IOException("请在个人表情和外观资料库以外导出。 / Save outside the sticker and look libraries.");
    }
    public void Export(string id,string dest){var a=Get(id)??throw new IOException("表情不存在");byte[] bytes;if(!a.Builtin){using var l=store.HoldStorage();using var mutex=StorageLease.Enter(store);bytes=Verified(a);}else {bytes=StickerCodec.ExportApng(Frames(a));}CheckDestination(dest);UWrite(dest,bytes);}
    static void UWrite(string dest,byte[] bytes){var tmp=dest+"."+U.Id()+".tmp";try{File.WriteAllBytes(tmp,bytes);File.Move(tmp,dest,true);}finally{File.Delete(tmp);}}
    byte[] Verified(StickerAsset a){var bytes=ReadSmall(Managed(a),MaxFileBytes);if(!Convert.ToHexString(SHA256.HashData(bytes)).Equals(a.Id[5..],StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("表情文件校验失败");return bytes;}
    readonly Dictionary<string,StickerFrames> cached=new();readonly Queue<string> order=new();readonly System.Threading.SemaphoreSlim workers=new(2);
    void Flush(){lock(mediaGate){cached.Clear();order.Clear();}}
    internal async Task<StickerFrames> LoadAsync(StickerAsset a,System.Threading.CancellationToken ct){await workers.WaitAsync(ct).ConfigureAwait(false);try{return await Task.Run(()=>Frames(a),ct).ConfigureAwait(false);}finally{workers.Release();}}
    internal StickerFrames Frames(StickerAsset a){if(a.Builtin)return CompatibilityFrames(a);string path,key;byte[] bytes=null;using(var l=store.HoldStorage())using(var mutex=StorageLease.Enter(store)){path=Managed(a);var info=new FileInfo(path);key=path+"|"+a.Id+"|"+info.Length+"|"+info.LastWriteTimeUtc.Ticks;lock(mediaGate)if(cached.TryGetValue(key,out var hit))return hit;bytes=Verified(a);}var frames=StickerCodec.Decode(bytes,a.Extension);lock(mediaGate){if(!cached.ContainsKey(key)){long cost=frames.Bytes;while(order.Count>0&&(order.Count>=20||cached.Values.Sum(c=>c.Bytes)+cost>48*1024*1024))cached.Remove(order.Dequeue());order.Enqueue(key);cached[key]=frames;}}return frames;}
    // APNG callers from older versions still request a small list. This is export-only.
    StickerFrames CompatibilityFrames(StickerAsset a){
        if(!Default.ContainsKey(a.Id))throw new InvalidDataException();
        var result=new StickerFrames();
        using var gpu=new Optics();
        gpu.Uniform.Book=Appearance;
        var look=Appearance.Applied.Copy();
        string mood=a.Id[4..];
        double duration=StickerMotion.Duration(mood);
        int count=(int)Math.Round(duration*24);
        var p=new float[28];
        for(int i=0;i<count;i++){
            StickerMotion.Sample(p,mood,288,(double)i/count);
            var bitmap=gpu.Frame(288,288,look,Pose.From(p),-1,1,samples:4);
            result.Add(bitmap,(int)Math.Round(1000d*(i+1)/24)-(int)Math.Round(1000d*i/24));
        }
        return result;
    }
    public FrameworkElement View(string id,string snapshot=null)=>new StickerPlayer(this,id,112,snapshot);
}
