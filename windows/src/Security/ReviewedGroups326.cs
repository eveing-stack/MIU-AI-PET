using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
namespace Miu;

// Only TalkGroups constructs this scope. The display name is not an identity and is never parsed for one.
internal static class ReviewedGroups326
{
    internal const string GroupKind="reviewed-file-derivatives/v1";
    internal static bool Hash(string value)=>value?.Length==64&&value.All(char.IsAsciiHexDigit);
    internal static bool ValidTarget(string target)=>target!=null&&target.Length<=9000&&target.StartsWith("SHA256:",StringComparison.Ordinal)&&target.Length>=72&&Hash(target.Substring(7,64))&&target[71]=='\n';
    internal sealed record Identity(ModelFileGroup Group,string Sid,string Original,string Sha,string Id,string[] Derivatives,string[] DerivativePaths,string Type);
    internal sealed record Boundary(string Target,Action Check);
    static bool Same(string a,string b)=>string.Equals(a,b,StringComparison.OrdinalIgnoreCase);
    static bool Under(string path,string dir)=>path.StartsWith(Path.TrimEndingDirectorySeparator(Path.GetFullPath(dir))+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
    // Match only the app's image thumbnail or numbered frames in this media object's cache. Never open a caller-provided original.
    static string ResolveDerivative(Store s,string sha,string type,string input){if(string.IsNullOrWhiteSpace(input)||!Path.IsPathFullyQualified(input))return null;var p=Path.GetFullPath(input);var root=Path.Combine(s.CacheRoot,"media326");if(type=="image"){if(!Same(p,Path.Combine(root,sha+".png")))return null;}else{var dir=Path.Combine(root,"av",sha);if(!Under(p,dir)||!Regex.IsMatch(Path.GetRelativePath(dir,p),@"\A(?:av-[0-9a-f]{32}[\\/])?frame-[0-9]+\.(?:jpg|png)\z",RegexOptions.CultureInvariant|RegexOptions.IgnoreCase))return null;}StoragePaths.Plain(p);return p;}
    static string[] Lookup(Books db,string sid,string id)=>db.Read("select kind,sha,path,state from miu_media326 where sid="+Db.Q(sid)+" and id="+Db.Q(id)+" limit 1").FirstOrDefault();
    static Identity Source(Books db,Store s,string sid,ModelFileGroup g){if(g.Type is not("document" or "image" or "keyframes")||!Hash(g.SourceSha256)||!Guid.TryParseExact(g.AssetId,"N",out _))return null;var row=Lookup(db,sid,g.AssetId);string type=g.Type switch{"document"=>"文档","image"=>"图片",_=>"视频"};if(row==null||row[0]!=type||!Same(row[1],g.SourceSha256)||row[3] is not("已解析" or "有限解析")||!Path.IsPathFullyQualified(row[2]))return null;string p=Path.GetFullPath(row[2]);if(Under(p,s.Attachments)||Under(p,s.CacheRoot)||Path.GetFileName(p).StartsWith("截图-",StringComparison.Ordinal))return null;if(g.Type=="document"&&Same(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(g.Text??""))),row[1]))return null;var images=g.Images??Array.Empty<string>();var files=g.PreviewPaths??Array.Empty<string>();if(files.Count!=images.Count)return null;var digests=new List<string>();var paths=new List<string>();for(int i=0;i<images.Count;i++){var path=ResolveDerivative(s,row[1],g.Type,files[i]);if(path==null)return null;var bytes=Convert.FromBase64String(images[i][(images[i].IndexOf(',')+1)..]);var sha=Convert.ToHexString(SHA256.HashData(bytes));if(Same(sha,row[1]))return null;using var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);if(f.Length!=bytes.Length||!Same(Convert.ToHexString(SHA256.HashData(f)),sha))return null;digests.Add(Permissions326.Digest(images[i][..images[i].IndexOf(',')],sha));paths.Add(path);}return new(g,sid,p,row[1].ToUpperInvariant(),g.AssetId,digests.ToArray(),paths.ToArray(),type);}
    internal static Boundary Build(Books db,Store s,ModelFileGroup[] groups,string prompt,string task,string role,string api,CancellationToken ct){string sid=db.Session;var ids=new List<Identity>();foreach(var group in groups){ct.ThrowIfCancellationRequested();Identity i;try{i=Source(db,s,sid,group);}catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or FormatException or ArgumentException){return null;}if(i==null)return null;ids.Add(i);}var parts=new List<string>{GroupKind,sid,task,role,api,Permissions326.Digest(prompt??"")};var lines=new List<string>();foreach(var i in ids){var g=i.Group;parts.AddRange(new[]{i.Id,i.Sha,i.Original,g.Type,g.Source,Permissions326.Digest(g.Text??""),Permissions326.Digest(i.Derivatives),Permissions326.Digest(i.DerivativePaths)});lines.Add(g.Type+" · "+Path.GetFileName(i.Original)+" · SHA256:"+i.Sha);}string target="SHA256:"+Permissions326.Digest(parts.ToArray())+"\n"+task+" · 仅本对话中已审阅的派生内容\n"+string.Join("\n",lines);
        void Check(){if(db.Session!=sid)throw new OperationCanceledException("附件对话已变化，请重新预览。");foreach(var i in ids){var row=Lookup(db,sid,i.Id);if(row==null||!Same(row[1],i.Sha)||row[0]!=i.Type||row[3] is not("已解析" or "有限解析")||!Path.IsPathFullyQualified(row[2])||Path.GetFullPath(row[2])!=i.Original)throw new OperationCanceledException("附件已移除、重新定位或替换，请重新预览。");}}
        return new(target,Check);}
}
