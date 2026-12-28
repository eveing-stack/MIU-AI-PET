using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;

namespace Miu;

// Optional PRIVATE sidecar for individual files the owner picked. This is not a Vault or
// release package. Restoration always targets a new folder and never starts/imports a file.
internal static class MediaMigration326 {
    public sealed record Pick(string Path,string Kind); // "original" / "output"
    public sealed record Entry(string Id,string Kind,string Name,long Bytes,string Sha256);
    sealed record Manifest(string Format,int Version,Entry[] Files);
    const string Type="MIU-selected-media";
    const long ItemMax=2L<<30,TotalMax=3L<<30;
    const int CountMax=512,ManifestMax=1<<20;
    static readonly HashSet<string> Extensions=new((".psd .psb .png .jpg .jpeg .webp .gif .tif .tiff .bmp .svg .ai .eps .pdf .indd .heic .avif .raw .dng .exr .mp4 .mov .mkv .avi .webm .mp3 .wav .m4a .aac .flac .ogg .docx .xlsx .pptx .txt .md .csv .srt .vtt .blend .obj .fbx .glb .gltf").Split(' '),StringComparer.OrdinalIgnoreCase);
    static void Must(bool ok,string m){if(!ok)throw new InvalidDataException(m);}
    static bool Kind(string s)=>s is "original" or "output";
    static bool Leaf(string n)=>!string.IsNullOrWhiteSpace(n)&&n.Length<=160&&n==Path.GetFileName(n)&&!n.StartsWith('.')&&!n.EndsWith(' ')&&!n.EndsWith('.')&&n.IndexOfAny(Path.GetInvalidFileNameChars())<0&&!n.Any(c=>char.IsControl(c)||c is >= '\u202a' and <= '\u202e' or >= '\u2066' and <= '\u2069')&&!StoragePaths.ForbiddenLeaf(n)&&!Regex.IsMatch(n,@"^(CON|PRN|AUX|NUL|COM[1-9¹²³]|LPT[1-9¹²³])(?:\.|$)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)&&Extensions.Contains(Path.GetExtension(n));
    static string PathSafe(string p){p=Path.GetFullPath(p);Must(!p.StartsWith(@"\\") && p.IndexOf(':',2)<0,"只接受本地普通路径");StoragePaths.Plain(p);for(string s=p;s!=null;s=Path.GetDirectoryName(s))Must(!StoragePaths.ForbiddenLeaf(Path.GetFileName(s)),"不支持私密配置目录");return p;}
    static string Pump(Stream src,Stream dst,long size,CancellationToken ct){using var sha=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);var buf=new byte[131072];long total=0;while(true){ct.ThrowIfCancellationRequested();int n=src.Read(buf);if(n==0)break;total+=n;Must(total<=size,"数据超过声明长度");sha.AppendData(buf,0,n);dst?.Write(buf,0,n);}Must(total==size,"文件长度不一致");return Convert.ToHexString(sha.GetHashAndReset());}
    static string Member(Entry e)=>"objects/"+e.Id;
    static bool Exists(string p)=>File.Exists(p)||Directory.Exists(p);
    static string NewTarget(string dest){dest=PathSafe(dest);Must(!Exists(dest)&&Directory.Exists(Path.GetDirectoryName(dest)),"选择存在的父目录和未使用的目标名称");return dest;}
    public static void Export(IEnumerable<Pick> selected,string dest,CancellationToken ct){
        ct.ThrowIfCancellationRequested();dest=NewTarget(dest);Must(Path.GetExtension(dest).Equals(".zip",StringComparison.OrdinalIgnoreCase),"附件包必须是 ZIP");var picks=selected.Take(CountMax+1).ToArray();Must(picks.Length is >0 and <=CountMax,"需选择 1–512 个文件");
        var files=new List<Entry>();var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);long total=0;string tmp=dest+"."+Guid.NewGuid().ToString("N")+".tmp";
        using var owned=new TempFile(tmp);
        using(var z=new ZipArchive(owned.Stream,ZipArchiveMode.Create,true)){
            foreach(var p in picks){ct.ThrowIfCancellationRequested();string path=PathSafe(p.Path),name=Path.GetFileName(path);Must(Kind(p.Kind)&&Leaf(name)&&seen.Add(path),"不支持、重复或未分类的所选文件");using var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);long size=input.Length;Must(size<=ItemMax && (total+=size)<=TotalMax,"超过附加包容量限制");string id=(files.Count+1).ToString("D4",System.Globalization.CultureInfo.InvariantCulture);using var output=z.CreateEntry("objects/"+id,CompressionLevel.NoCompression).Open();files.Add(new(id,p.Kind,name,size,Pump(input,output,size,ct)));}
            using var meta=z.CreateEntry("manifest.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(meta,new Manifest(Type,1,files.ToArray()));
        }owned.Stream.Dispose();ct.ThrowIfCancellationRequested();File.Move(tmp,dest,false);
    }
    sealed class TempFile:IDisposable { public readonly FileStream Stream;readonly string p;public TempFile(string path){p=path;Stream=new FileStream(p,FileMode.CreateNew,FileAccess.Write,FileShare.None);}public void Dispose(){Stream.Dispose();if(File.Exists(p))File.Delete(p);} }
    static Manifest Read(ZipArchive z){
        Must(z.Entries.Count is >=2 and <=CountMax+1,"附加包项目数不正确");var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);foreach(var e in z.Entries)Must(names.Add(e.FullName),"重复 ZIP 路径");var meta=z.GetEntry("manifest.json");Must(meta!=null && meta.Length is >0 and <=ManifestMax,"无有效清单");using var input=meta.Open();using var bytes=new MemoryStream();Pump(input,bytes,meta.Length,CancellationToken.None);var m=JsonSerializer.Deserialize<Manifest>(bytes.ToArray());Must(m?.Format==Type&&m.Version==1&&m.Files?.Length==z.Entries.Count-1,"不能识别的附加包");var ids=new HashSet<string>();long total=0;foreach(var e in m.Files){Must(e!=null && Kind(e.Kind)&&Leaf(e.Name)&&e.Id!=null&&Regex.IsMatch(e.Id,@"\A[0-9]{4}\z")&&ids.Add(e.Id)&&e.Sha256!=null&&Regex.IsMatch(e.Sha256,@"\A[A-F0-9]{64}\z")&&e.Bytes is >=0 and <=ItemMax&&(total+=e.Bytes)<=TotalMax,"无效或重复的文件声明");Must(z.GetEntry(Member(e))?.Length==e.Bytes,"未知项目或长度不一致");}return m;
    }
    // Our writer produces ordinary, single-disk ZIPs without a comment. Bound the
    // central directory before ZipArchive materializes the entry table.
    static ZipArchive Open(FileStream f){
        const int tail=22;Must(f.Length>=tail && f.Length<=TotalMax+(4L<<20),"附件 ZIP 长度超限");Span<byte> end=stackalloc byte[tail];f.Position=f.Length-tail;f.ReadExactly(end);
        ushort count=BinaryPrimitives.ReadUInt16LittleEndian(end[10..]);uint len=BinaryPrimitives.ReadUInt32LittleEndian(end[12..]),start=BinaryPrimitives.ReadUInt32LittleEndian(end[16..]);
        Must(BinaryPrimitives.ReadUInt32LittleEndian(end)==0x06054b50 && BinaryPrimitives.ReadUInt32LittleEndian(end[4..])==0 && count==BinaryPrimitives.ReadUInt16LittleEndian(end[8..]) && count is >=2 and <=CountMax+1 && len<=1<<20 && (long)start+len==f.Length-tail && BinaryPrimitives.ReadUInt16LittleEndian(end[20..])==0,"非本版本单卷 ZIP 或目录越界");f.Position=0;return new ZipArchive(f,ZipArchiveMode.Read,true);
    }    public static Entry[] Inspect(string zip){using var f=File.OpenRead(PathSafe(zip));using var z=Open(f);return Read(z).Files;}
    public static void Restore(string zip,IEnumerable<string> chosenIds,string freshFolder,CancellationToken ct){
        ct.ThrowIfCancellationRequested();freshFolder=NewTarget(freshFolder);using var f=File.OpenRead(PathSafe(zip));using var z=Open(f);var m=Read(z);var selected=chosenIds.Take(CountMax+1).ToArray();var ids=selected.ToHashSet(StringComparer.Ordinal);Must(ids.Count>0 && ids.Count==selected.Length && ids.IsSubsetOf(m.Files.Select(e=>e.Id)),"需要明确选择有效的条目");
        var stage=Path.Combine(Path.GetDirectoryName(freshFolder),".miu-media-"+Guid.NewGuid().ToString("N"));Must(!Exists(stage),"暂存位置已存在");Directory.CreateDirectory(stage);var written=new List<string>();var dirs=new List<string>();
        try{foreach(var e in m.Files){ct.ThrowIfCancellationRequested();using var input=z.GetEntry(Member(e)).Open();FileStream output=null;try{if(ids.Contains(e.Id)){string d=Path.Combine(stage,e.Kind,e.Id);StoragePaths.Plain(d);Directory.CreateDirectory(d);dirs.Add(d);string path=Path.Combine(d,e.Name);output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);written.Add(path);}Must(Pump(input,output,e.Bytes,ct)==e.Sha256,"附加包文件校验失败");}finally{output?.Dispose();}}
            ct.ThrowIfCancellationRequested();StoragePaths.Plain(stage);Directory.Move(stage,freshFolder);
        }finally{if(Directory.Exists(stage)){foreach(var p in written){StoragePaths.Plain(p);File.Delete(p);}foreach(var d in dirs)Directory.Delete(d);foreach(var k in new[]{"original","output"}){var d=Path.Combine(stage,k);if(Directory.Exists(d))Directory.Delete(d);}Directory.Delete(stage);}}
    }
}
