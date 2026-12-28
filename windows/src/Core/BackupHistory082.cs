using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;

namespace Miu;

internal sealed record BackupHistory082(string FileName,string Scope,string Version,DateTime When,long Size,long Stamp)
{
    internal static BackupHistory082 InspectHeader(string path){
        StoragePaths.Plain(path);
        if(!path.EndsWith(".zip",StringComparison.OrdinalIgnoreCase)&&!path.EndsWith(".miu",StringComparison.OrdinalIgnoreCase))return null;
        var file=new FileInfo(path);
        if(!file.Exists)return null;
        using var archive=ZipFile.OpenRead(path);
        var entry=archive.GetEntry("manifest.json");
        if(entry==null||entry.Length is <2 or >3145728||archive.GetEntry("backup-version.json")==null||archive.GetEntry("checksums.sha256")==null)return null;
        using var reader=entry.Open();var data=new byte[(int)entry.Length];
        reader.ReadExactly(data);
        var header=JsonNode.Parse(data,null,new JsonDocumentOptions{MaxDepth=12,AllowDuplicateProperties=false}) as JsonObject;
        if(header==null||U.S(header,"app")!="MIU AI PET"||!DateTimeOffset.TryParse(U.S(header,"time"),out var when))return null;
        return new(path,U.S(header,"kind"),U.S(header,"version"),when.LocalDateTime,file.Length,file.LastWriteTimeUtc.Ticks);
    }

    static IEnumerable<string> Outside(Store s)=>s.S["backupFiles082"] is JsonArray a?
        a.Select(n=>n?.ToString()).Where(p=>!string.IsNullOrEmpty(p)&&Path.IsPathFullyQualified(p)):Array.Empty<string>();
    internal static void Track(Store s,string path,bool add){
        var names=Outside(s).Where(x=>!StoragePaths.Compare.Equals(x,path)).ToList();
        if(add)names.Insert(0,path);
        s.S["backupFiles082"]=new JsonArray(names.Select(n=>(JsonNode)JsonValue.Create(n)).ToArray());
        s.Save();
    }
    internal static List<BackupHistory082> List(string[] folders,string[] files,CancellationToken token,out bool incomplete){
        bool skipped=false;var result=new List<BackupHistory082>();
        var seen=new HashSet<string>(StoragePaths.Compare);
        void Read(string path){
            token.ThrowIfCancellationRequested();if(!seen.Add(path))return;
            try{if(InspectHeader(path) is {} item)result.Add(item);}
            catch(Exception ex)when(ex is IOException or InvalidDataException or JsonException or UnauthorizedAccessException or ArgumentException){skipped=true;}
        }
        foreach(var f in files)Read(f);
        foreach(var folder in folders.Distinct(StoragePaths.Compare)){
            try{
                StoragePaths.Plain(folder);
                if(!Directory.Exists(folder)){skipped=true;continue;}
                foreach(var f in Directory.EnumerateFiles(folder,"*",SearchOption.TopDirectoryOnly))
                    if(f.EndsWith(".miu",StringComparison.OrdinalIgnoreCase)||f.EndsWith(".zip",StringComparison.OrdinalIgnoreCase))Read(f);
            }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){skipped=true;}
        }
        incomplete=skipped;return result.OrderByDescending(x=>x.When).ToList();
    }
    internal static string[] Tracked(Store s)=>Outside(s).ToArray();
    internal void Delete(Store s){
        string folder=Path.GetDirectoryName(FileName);
        if(!StoragePaths.Same(folder,s.Backups)&&!StoragePaths.Same(folder,s.SnapshotRoot)&&!Outside(s).Contains(FileName,StoragePaths.Compare))
            throw new IOException(WorkView.L("该文件不在备份历史中。","This file isn't in the backup history."));
        using(var op=StorageOperation326.Enter(s,true)){
            if(InspectHeader(FileName)!=this)throw new IOException(WorkView.L("文件已变化，请刷新列表。","The file changed. Refresh the list."));
            File.Delete(FileName);
        }
        Track(s,FileName,false);
    }
}
