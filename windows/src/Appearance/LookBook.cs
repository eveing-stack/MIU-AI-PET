#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MiuStudio;

internal sealed class LookBook
{
    internal const int TextureBytes=1414144;
    const int MaxLooks=160;
    internal sealed record Catalog(int Version,Look Applied,Dictionary<string,Look> Looks,string? Selected,bool Pro,bool KeepHistory);
    internal sealed record Skin(int Version,string Name,Look Appearance,byte[]? Lighting);
    static readonly JsonSerializerOptions format=new(){MaxDepth=12,AllowDuplicateProperties=false,UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow};
    readonly string path;
    internal readonly string Folder;
    internal string? Error {get;private set;}
    internal Look Applied {get;private set;}=Look.Preset(0);
    internal Dictionary<string,Look> Looks {get;private set;}=new(StringComparer.OrdinalIgnoreCase);
    internal string? Selected {get;private set;}
    internal bool Pro {get;private set;}
    internal bool KeepHistory {get;private set;}
    internal event Action? Changed;

    string StillPath=>Path.Combine(Folder,"applied-"+Emergency.Key(Applied)+".png");
    internal LookBook(string folder)
    {
        Folder=folder;path=Path.Combine(Folder,"looks.json");
        if(!File.Exists(path))return;
        try{
            var data=ReadCatalog(path);
            Looks=new(data.Looks,StringComparer.OrdinalIgnoreCase);
            Selected=data.Selected!=null&&Looks.ContainsKey(data.Selected)?data.Selected:null;
            Pro=data.Pro;KeepHistory=data.KeepHistory;Applied=data.Applied;
            string still=StillPath;
            if(File.Exists(still)&&new FileInfo(still).Length<2000000){
                try{
                    using var stream=File.OpenRead(still);
                    var frame=System.Windows.Media.Imaging.BitmapFrame.Create(stream,System.Windows.Media.Imaging.BitmapCreateOptions.PreservePixelFormat,System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
                    if(frame.PixelWidth==384&&frame.PixelHeight==384){frame.Freeze();Emergency.Cache(Applied,frame);}
                }catch(Exception ex)when(IsInputError(ex)||ex is FileFormatException or InvalidOperationException){}
            }
        }catch(Exception ex)when(IsInputError(ex)){Error=ex.Message;}
    }
    internal static Catalog ReadCatalog(string file)
    {
        var data=Parse<Catalog>(file,2*1024*1024);
        if(data.Version is not (1 or 2)||!Look.Valid(data.Applied)||data.Looks==null||data.Looks.Count>MaxLooks||
            data.Looks.Any(x=>!ValidName(x.Key)||!Look.Valid(x.Value))||
            data.Looks.Keys.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=data.Looks.Count||
            data.Selected!=null&&(!ValidName(data.Selected)||!data.Looks.ContainsKey(data.Selected)))throw new InvalidDataException();
        return data;
    }
    internal static void MergeCatalog(string file,string destination,bool overwrite)
    {
        var local=ReadCatalog(destination);
        var incoming=ReadCatalog(file);
        var main=overwrite?incoming:local;
        var other=overwrite?local:incoming;
        var looks=new Dictionary<string,Look>(main.Looks,StringComparer.OrdinalIgnoreCase);
        foreach(var (name,look) in other.Looks){
            string key=Unique(looks,name,look);
            looks.TryAdd(key,look);
        }
        if(!Same(main.Applied,other.Applied)&&!looks.Values.Any(l=>Same(l,other.Applied)))
            looks.Add(Unique(looks,overwrite?"Local · MIU":"Imported · MIU"),other.Applied);
        if(looks.Count>MaxLooks)throw new IOException("合并后的方案超过 160 个。 / More than 160 merged looks.");
        Write(file,JsonSerializer.SerializeToUtf8Bytes(main with {Version=2,Looks=looks},format));
    }
    internal static Look ReadVersion(string path,string id)
    {
        if(new FileInfo(path).Length is <2 or >32768)throw new InvalidDataException();
        var bytes=File.ReadAllBytes(path);
        if(Hash(bytes)!=id)throw new InvalidDataException("Invalid look version.");
        var look=JsonSerializer.Deserialize<Look>(bytes,format);
        if(look==null||!Look.Valid(look))throw new InvalidDataException("Invalid look version.");
        return look;
    }
    internal static bool IsInputError(Exception ex)=>ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException or InvalidDataException or NotSupportedException;
    internal static bool ValidName(string? name)=>!string.IsNullOrWhiteSpace(name)&&name.Length<=40&&name.Trim()==name
        &&!name.Any(char.IsControl)&&name.IndexOfAny(Path.GetInvalidFileNameChars())<0&&name!="."&&name!="..";
    internal static string Unique(Dictionary<string,Look> looks,string name,Look? existing=null)
    {
        string value=name;
        for(int i=2;looks.TryGetValue(value,out var prior);i++){
            if(existing!=null&&Same(prior,existing))return value;
            string suffix=$" ({i})";
            int length=Math.Min(name.Length,40-suffix.Length);
            if(char.IsHighSurrogate(name[length-1]))length--;
            value=name[..length]+suffix;
        }
        return value;
    }
    internal void Save(Look look,Dictionary<string,Look> looks,string? selected,bool pro,bool keepHistory)
    {
        if(selected!=null&&!looks.ContainsKey(selected))selected=null;
        if(looks.Count>MaxLooks||!Look.Valid(look)||looks.Any(x=>!ValidName(x.Key)||!Look.Valid(x.Value)))
            throw new InvalidDataException("Invalid appearance, name or preset limit (160).");
        if(Error!=null&&File.Exists(path)){
            File.Copy(path,path+".recovered-"+Guid.NewGuid().ToString("N"));
            Error=null;
        }
        var applied=look.Copy();
        var copy=new Dictionary<string,Look>(looks,StringComparer.OrdinalIgnoreCase);
        Write(path,JsonSerializer.SerializeToUtf8Bytes(new Catalog(2,applied,copy,selected,pro,keepHistory),format));
        bool changed=!Same(Applied,look),update=changed||keepHistory!=KeepHistory;
        var previous=StillPath;
        Applied=applied;Looks=copy;Selected=selected;Pro=pro;KeepHistory=keepHistory;
        if(changed)RefreshStill(previous);
        if(update)Changed?.Invoke();
    }
    internal void RefreshStill(string? previous=null)
    {
        try{
            if(previous!=null)File.Delete(previous);
            if(!Plan.Enabled||!File.Exists(path)||File.Exists(StillPath)||Emergency.Exact(Applied)!=null)return;
            using var gpu=Optics.TryOpen();
            if(gpu!=null){
                gpu.Uniform.Book=this;gpu.Uniform.Reduced=true;
                var frame=gpu.Frame(384,384,Applied,new Pose(),-1,1,samples:2);
                frame.Freeze();Emergency.Cache(Applied,frame);
                var png=new System.Windows.Media.Imaging.PngBitmapEncoder();
                png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(frame));
                using var stream=new MemoryStream();png.Save(stream);Write(StillPath,stream.ToArray());
            }
        }catch(Exception ex)when(IsInputError(ex)||Optics.DeviceError(ex)){}
    }
    internal static bool Same(Look a,Look b)=>ReferenceEquals(a,b)||JsonSerializer.Serialize(a,format)==JsonSerializer.Serialize(b,format);
    static T Parse<T>(string file,long limit) where T:class
    {
        using var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(stream.Length<2||stream.Length>limit)throw new InvalidDataException("Unsupported file size.");
        return JsonSerializer.Deserialize<T>(stream,format)??throw new InvalidDataException();
    }
    internal static void Write(string file,byte[] data)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
        string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{File.WriteAllBytes(tmp,data);File.Move(tmp,file,true);}
        finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    internal static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
    internal string TexturePath(string id)=>Look.Digest(id)?Path.Combine(Folder,"maps",id+".ibl"):throw new InvalidDataException();
    internal static bool ValidTexture(byte[] bytes)
    {
        if(bytes.Length!=TextureBytes)return false;
        for(int i=0;i<bytes.Length;i+=2){
            var f=BitConverter.ToHalf(bytes,i);
            if(!Half.IsFinite(f)||f<(Half)0||(i%8==6 && f!=(Half)1))return false;
        }
        return true;
    }
    internal string AddLighting(byte[] texture)
    {
        if(!ValidTexture(texture))throw new InvalidDataException("Invalid environment.");
        string hash=Hash(texture);
        if(!HasLighting(hash))Write(TexturePath(hash),texture);
        return hash;
    }
    internal RenderPlan Plan=RenderPlan.Cinema;
    internal bool Dark;
    internal int MaximumHz=0;
    internal Func<bool>? Paused;
    internal byte[]? ReadLighting(string id)
    {
        if(!Look.Digest(id))return null;
        try{
            var f=new FileInfo(TexturePath(id));
            if(!f.Exists||f.Length!=TextureBytes)return null;
            var bytes=File.ReadAllBytes(f.FullName);
            return Hash(bytes)==id&&ValidTexture(bytes)?bytes:null;
        }catch(Exception e)when(IsInputError(e)){return null;}
    }
    internal bool HasLighting(string id)
    {
        return id==""||ReadLighting(id)!=null;
    }
    internal static Skin ReadSkin(string file)
    {
        var skin=Parse<Skin>(file,2*1024*1024);
        if(skin.Version is not (1 or 2)||!ValidName(skin.Name)||!Look.Valid(skin.Appearance))throw new InvalidDataException("Unsupported look.");
        if(skin.Lighting!=null&&(!ValidTexture(skin.Lighting)||Hash(skin.Lighting)!=skin.Appearance.Map))
            throw new InvalidDataException("Invalid environment.");
        return skin;
    }
    internal byte[] Pack(string name,Look source,bool withLighting)
    {
        if(!ValidName(name)||!Look.Valid(source))throw new InvalidDataException("Invalid look.");
        var l=source.Copy();
        byte[]? lighting=null;
        if(l.Map!=""&&withLighting){
            if(!HasLighting(l.Map))throw new InvalidDataException("Missing environment.");
            lighting=File.ReadAllBytes(TexturePath(l.Map));
        }else l.Map="";
        return JsonSerializer.SerializeToUtf8Bytes(new Skin(2,name,l,lighting),format);
    }
    internal string Remember()
    {
        var bytes=JsonSerializer.SerializeToUtf8Bytes(Applied,format);
        var hash=Hash(bytes);var file=Path.Combine(Folder,"versions",hash+".json");
        if(!File.Exists(file))Write(file,bytes);
        return hash;
    }
    internal Look? History(string id)
    {
        if(!Look.Digest(id))return null;
        var file=Path.Combine(Folder,"versions",id+".json");
        try{
            return ReadVersion(file,id);
        }catch(Exception e)when(IsInputError(e)){return null;}
    }
}
