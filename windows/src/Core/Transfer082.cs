using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading;
using static Miu.WorkView;

namespace Miu;

internal sealed class TransferReport082
{
    internal string Kind, Version, At, Identity, Persona, Endpoint, Prompt;
    internal int Memories, Sessions, Messages, Attachments, Missing, Locked, Stickers, Outputs, Conflicts, FileConflicts;
    internal long Bytes, Expanded;
    internal bool HasMemory, HasHistory, HasSettings, HasAppearance;
    internal int Looks, LookVersions, Maps, MissingLooks;
    internal void Count(string mem,string chat){
        int Scalar(Db db,string sql)=>int.Parse(db.Query(sql).Single()[0]);
        if(mem!=null){
            HasMemory=true;using var d=new Db(mem,true);
            Memories=Scalar(d,"select count(*) from mem");
            Locked=Scalar(d,"select count(*) from mem where locked=1");
        }
        if(chat!=null){
            HasHistory=true;using var d=new Db(chat,true);
            Sessions=Scalar(d,"select count(distinct sid) from msgs");
            Messages=Scalar(d,"select count(*) from msgs");
            if(Scalar(d,"select count(*) from sqlite_master where name='miu_media326'")!=0)
                Attachments=Scalar(d,"select count(*) from miu_media326");
        }
    }
}

internal readonly record struct TransferStep082(string Phase,long Done,long Total,double Rate)
{
    internal double Fraction=>Total<=0?0:Math.Clamp((double)Done/Total,0,1);
}

internal sealed class TransferMeter082
{
    readonly Action<TransferStep082> report;
    readonly Stopwatch watch=new();
    long done,total,last;
    string phase;
    internal TransferMeter082(Action<TransferStep082> report){this.report=report;}
    internal void Begin(string title,long bytes){
        phase=title;total=bytes;done=last=0;watch.Restart();
        report(new(phase,0,total,0));
    }
    internal void Add(long n){
        done+=n;
        if(watch.ElapsedMilliseconds-last<50&&done!=total)return;
        last=watch.ElapsedMilliseconds;
        report(new(phase,done,total,done/Math.Max(.001,watch.Elapsed.TotalSeconds)));
    }
}

sealed partial class Vault
{
    internal const StoragePayload Everything082=StoragePayload.Originals|StoragePayload.Outputs;
    internal TransferReport082 Overview082(){
        using var lease=StorageLease.Enter(s);
        var info=new TransferReport082{Persona=U.S(s.P,"name","MIU"),Prompt=s.Prompt};
        info.Count(b.Mem,b.Chat);
        using var db=new Db(b.Chat,true);
        if(info.Attachments>0){
            var originals=StorageMedia326.Originals(db,s,true);
            info.Missing=Unavailable082(db,originals.Keys.ToHashSet(StoragePaths.Compare));
        }
        return info;
    }

    static int Unavailable082(Db d,HashSet<string> names){
        int missing=0;
        foreach(var row in d.Query("select label,sha from miu_media326")){
            try{if(!names.Contains(StorageMedia326.ObjectName(row[1],row[0])))missing++;}
            catch(IOException){missing++;}
        }
        return missing;
    }

    internal TransferReport082 Inspect082(string file,CancellationToken ct,TransferMeter082 meter=null){
        var result=new TransferReport082();
        Restore(file,"完整",false,ct,null,Everything082,meter,result);
        return result;
    }

    void Describe082(TransferReport082 report,JsonNode manifest,Dictionary<string,string> paths,long bytes,long expanded,string identity){
        report.Kind=U.S(manifest,"kind");report.Version=U.S(manifest,"version");report.At=U.S(manifest,"time");
        report.Identity=identity;report.Bytes=bytes;report.Expanded=expanded;
        report.Count(paths.GetValueOrDefault(cfg[3]),paths.GetValueOrDefault(cfg[4]));
        if(report.Attachments>0){
            using var d=new Db(paths[cfg[4]],true);
            report.Missing=Unavailable082(d,paths.Keys.Where(Original).Select(n=>n[18..]).ToHashSet(StoragePaths.Compare));
        }
        report.Outputs=paths.Keys.Count(Output);
        foreach(var (name,file) in paths.Where(x=>Output(x.Key))){
            var dest=Path.Combine(s.OutputRoot,name[15..]);
            StoragePaths.Plain(dest);
            if(File.Exists(dest)&&U.Hash(dest)!=U.Hash(file))report.FileConflicts++;
        }
        report.Stickers=paths.Keys.Count(x=>Sticker(x)&&x!=Registry);
        if(paths.TryGetValue(cfg[0],out var settingsFile)){
            report.HasSettings=true;var incoming=Object(settingsFile);report.Endpoint=U.S(incoming,"base");
            var merged=(JsonObject)s.S.DeepClone();
            MergeSettings082(merged,incoming,false);
            report.Conflicts=incoming.Count(p=>!JsonNode.DeepEquals(p.Value,merged[p.Key]));
        }
        if(paths.TryGetValue(cfg[1],out var personaFile)){
            var incoming=Object(personaFile);report.Persona=U.S(incoming,"name","MIU");
            var merged=(JsonObject)s.P.DeepClone();Companion328.Apply(merged,incoming,false,true);
            report.Conflicts+=incoming.Count(p=>!JsonNode.DeepEquals(p.Value,merged[p.Key]));
        }
        if(paths.TryGetValue(cfg[2],out var prompt)){
            report.Prompt=File.ReadAllText(prompt);
            if(s.Prompt!=Store.DefaultPrompt&&s.Prompt!=report.Prompt)report.Conflicts++;
        }
    }

    static bool Temporary082(string name)=>name.Split('/').Any(n=>n.StartsWith("~$",StringComparison.Ordinal)||
        n.StartsWith(".env.",StringComparison.OrdinalIgnoreCase)||
        Regex.IsMatch(n,@"\.(?:part|tmp|temp|crdownload|dpapi|pfx|p12|pem|key)$",RegexOptions.IgnoreCase));
    static void FilterMemory082(Db d){
        foreach(var row in d.Query("select rowid,value from memory_changes")){
            if(Books.SensitiveMemory(row[1]))d.Query("delete from memory_changes where rowid="+Db.Q(row[0]));
        }
        foreach(var row in d.Query("select id,body from mem")){
            if(Books.SensitiveMemory(row[1])){
                d.Query("delete from memory_changes where mid="+Db.Q(row[0]));
                d.Query("delete from mem where id="+Db.Q(row[0]));
            }
        }
    }

    static bool ServiceSetting082(string k)=>k is "provider" or "base" or "api" or "chat" or "reason" or "vision" or "tools" or "files" or "code" or "summary" or "stt" or "tts" or "generation" or "videoPrompt" or "reversePrompt" or "audioAnalysis" or "apiVoice";
    static void MergeSettings082(JsonObject local,JsonObject incoming,bool overwrite){
        var defaults=new JsonObject();Store.Defaults(defaults);
        bool connected=U.S(local,"base")!=""||U.S(local,"chat")!="";
        foreach(var p in incoming){
            if(p.Key=="favoriteModels"&&!overwrite&&p.Value is JsonObject favorites){
                var target=local[p.Key] as JsonObject;
                if(target==null)local[p.Key]=target=new();
                foreach(var row in favorites){
                    if(row.Value is not JsonArray models)continue;
                    var combined=(target[row.Key] as JsonArray??new()).Concat(models).Select(v=>v?.ToString()).Where(v=>v!=null).Distinct();
                    target[row.Key]=new JsonArray(combined.Select(x=>(JsonNode)JsonValue.Create(x)).ToArray());
                }
                continue;
            }
            if(overwrite||(ServiceSetting082(p.Key)?!connected:!local.ContainsKey(p.Key)||JsonNode.DeepEquals(local[p.Key],defaults[p.Key])))
                local[p.Key]=p.Value?.DeepClone();
        }
    }

    static JsonObject FavoritesForMove082(JsonObject all){
        var result=new JsonObject();
        foreach(var row in all){
            if(!StorageMedia326.HashName(row.Key)||row.Value is not JsonArray array)continue;
            var ids=array.OfType<JsonValue>().Select(n=>n.TryGetValue<string>(out var id)?id:null)
                .Where(id=>id is {Length:>0 and <=256}&&!id.Any(char.IsControl)&&!Companion328.PrivateText(id)&&!Books.SensitiveMemory(id)).Distinct();
            result[row.Key]=new JsonArray(ids.Select(x=>(JsonNode)JsonValue.Create(x)).ToArray());
        }
        return result;
    }

    static string SafeService082(string raw){
        if(string.IsNullOrWhiteSpace(raw)||raw.Length>1024||Books.SensitiveMemory(raw))return "";
        try{
            var uri=Models.Normalize(raw);
            string path=Uri.UnescapeDataString(uri.AbsolutePath);
            if(path.Any(char.IsControl)||path.Contains('\\')||Books.SensitiveMemory(path)||
                Regex.IsMatch(path,@"(?i)(?:^|/)(?:token|key|secret|auth|bearer|sk[-_]|[a-z0-9_.-]{40,})(?:$|/|[=:_-])"))return "";
            return uri.AbsoluteUri.TrimEnd('/');
        }catch(Exception ex)when(ex is InvalidOperationException or UriFormatException){return "";}
    }

    // Count simultaneous files on each volume, including rollback material and the pre-import ZIP.
    static void CheckSpace082(params (string Path,long Bytes)[] needs){
        foreach(var volume in needs.Where(n=>n.Bytes>0).GroupBy(n=>Path.GetPathRoot(n.Path),StoragePaths.Compare)){
            if(volume.Key.StartsWith(@"\\",StringComparison.Ordinal))continue;
            if(new DriveInfo(volume.Key).AvailableFreeSpace<volume.Sum(n=>n.Bytes)+4*MiB)
                throw new IOException(L($"磁盘 {volume.Key} 空间不足。请腾出空间再试。",$"Free up space on {volume.Key} and try again."));
        }
    }
    void CheckImportSpace082(Dictionary<string,long> sizes){
        var needs=new List<(string,long)>();
        long incoming=sizes.Values.Sum(),db=s.Locations.Bytes("chat")+s.Locations.Bytes("memory");
        needs.Add((s.CacheRoot,incoming+db*3+sizes.GetValueOrDefault(cfg[4])));
        long safetyBytes=db+MiB;
        if(sizes.ContainsKey(cfg[4])||sizes.ContainsKey(Registry)){
            using var local=new Db(b.Chat,true);
            var files=StorageMedia326.Originals(local,s,true);
            safetyBytes+=files.Values.Sum(f=>new FileInfo(f).Length)+s.Locations.Bytes("stickers");
        }
        needs.Add((s.Backups,safetyBytes));
        foreach(var item in sizes){
            var n=item.Key;
            string folder=Original(n)?s.Attachments:Output(n)?s.OutputRoot:Sticker(n)?s.Locations.Dir("stickers"):
                n==cfg[3]?s.MemoryDir:n==cfg[4]?s.DbDir:n.StartsWith("config/")?s.Config:s.RestoredRoot;
            needs.Add((folder,item.Value));
        }
        CheckSpace082(needs.ToArray());
    }
}
