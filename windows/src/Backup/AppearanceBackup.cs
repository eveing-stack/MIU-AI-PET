using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using MiuStudio;

namespace Miu;

sealed partial class Vault
{
    // From the verified V0.8.2 distribution. An unrecognized digest is always user content.
    static Dictionary<string,(long Size,string Sha)> OriginalMedia=>MediaIndex.Items;
    static class MediaIndex{
        internal static readonly Dictionary<string,(long Size,string Sha)> Items=new(){
        [Media[0]]=(222,"1BCBA584FFB6E33C0D9D3CD60A4E38C0F192594047C09C408768AB4023AFFE9B"),
        [Media[1]]=(1658652,"46B417DE324891C9104DFABC07B67F53F5444472DEBC51C7B55094757C7AC257"),
        [Media[2]]=(765282838,"3E97020C3CB09AB37D1075E8D09BB4CA8AE0DD30D684521D23DFB8178706DAAC"),
        [Media[3]]=(2178811,"08886A1E7EFE02F05B522B588EADD9936F7B1A1D89004362DCA117AC40A98313"),
        [Media[4]]=(889099,"E04F02A106310B894B3171CCE35BA2C748D5F2E4616850E2B02D4A6915A3610E"),
        [Media[5]]=(6158,"BFBB08A8D7A363ED2EDC550C92A313185075E41AF83C83FDC363EE8D80DDB37B")
        };
    }
    static bool Official(string n,long size,string digest)=>OriginalMedia.TryGetValue(n,out var media)&&media.Size==size&&StoragePaths.Compare.Equals(media.Sha,digest);
    static bool Official(string n,string file){
        StoragePaths.Plain(file);
        return OriginalMedia.TryGetValue(n,out var media)&&new FileInfo(file).Length==media.Size&&U.Hash(file)==media.Sha;
    }
    const string Catalog="config/appearance/looks.json",MapRoot="config/appearance/maps/",VersionRoot="config/appearance/versions/";
    static bool AppearanceFile(string name)=>name==Catalog||Regex.IsMatch(name,@"\Aconfig/appearance/(?:maps/[A-F0-9]{64}\.ibl|versions/[A-F0-9]{64}\.json)\z",RegexOptions.CultureInvariant);
    static long AppearanceLimit(string name)=>name==Catalog?2*MiB:name.StartsWith(MapRoot,StringComparison.Ordinal)?LookBook.TextureBytes:32768;
    string LookPath(string name)=>Path.Combine(s.Config,name["config/".Length..]);
    static IEnumerable<string> Versions(string snapshot){
        using var db=new Db(snapshot,true);
        if(db.Query("select name from sqlite_master where type='table' and name='miu_chat_view'").Count==0)return Array.Empty<string>();
        return db.Query($"select distinct v.value from msgs m join miu_chat_view v on v.key='look:'||{Books.MarkerJoin} where m.body like '%[[sticker:miu-%'")
            .Select(x=>x[0]).Where(Look.Digest).ToArray();
    }
    // Walk only declarative files referenced by the catalog or a message surviving the snapshot.
    // Both pack and restore use the same checks. Missing assets keep their references for relinking.
    void AppearanceFiles(string chat,Action<string,string> pack=null,Dictionary<string,string> incoming=null,TransferReport082 report=null){
        var maps=new HashSet<string>();var accepted=new HashSet<string>();
        string Source(string n){
            string f=incoming==null?LookPath(n):incoming.GetValueOrDefault(n);
            if(f==null)return null;
            StoragePaths.Plain(f);
            return File.Exists(f)?f:null;
        }
        void Keep(string n,string f){accepted.Add(n);pack?.Invoke(n,f);}
        void AddMap(Look look){if(!string.IsNullOrEmpty(look.Map))maps.Add(look.Map);}
        if(Source(Catalog) is string catalog){
            var data=LookBook.ReadCatalog(catalog);
            AddMap(data.Applied);
            foreach(var look in data.Looks.Values)AddMap(look);
            Keep(Catalog,catalog);
            if(report!=null){report.HasAppearance=true;report.Looks=data.Looks.Count;}
        }
        if(chat!=null)foreach(var hash in Versions(chat)){
            string n=VersionRoot+hash+".json";
            if(Source(n) is not string file){if(report!=null)report.MissingLooks++;continue;}
            AddMap(LookBook.ReadVersion(file,hash));Keep(n,file);
            if(report!=null)report.LookVersions++;
        }
        foreach(var hash in maps){
            string n=MapRoot+hash+".ibl";
            if(Source(n) is not string file){if(report!=null)report.MissingLooks++;continue;}
            if(new FileInfo(file).Length!=LookBook.TextureBytes)throw new IOException("Invalid environment size");
            var bytes=File.ReadAllBytes(file);
            if(LookBook.Hash(bytes)!=hash||!LookBook.ValidTexture(bytes))throw new IOException("Invalid environment");
            Keep(n,file);
            if(report!=null)report.Maps++;
        }
        if(incoming!=null&&incoming.Keys.Any(n=>AppearanceFile(n)&&!accepted.Contains(n)))
            throw new IOException("备份中存在未引用的外观资源。 / Unexpected appearance asset.");
    }
}
