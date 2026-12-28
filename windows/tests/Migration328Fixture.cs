using System;
using System.Linq;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using System.Threading;
// Runs outside the app: use the exact production assembly passed to this test.
public static class Migration328Fixture {
    static Assembly asm;const BindingFlags All=BindingFlags.Instance|BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
    static Type T(string name)=>asm.GetType("Miu."+name,true);
    static object New(string n,params object[] args)=>Activator.CreateInstance(T(n),All,null,args,null);
    static object Call(object x,string method,params object[] args)=>x.GetType().GetMethods(All).Single(m=>m.Name==method&&m.GetParameters().Length==args.Length).Invoke(x,args);
    static object Prop(object x,string prop)=>x.GetType().GetProperty(prop,All).GetValue(x);
    static JsonObject Dict(object x,string field)=>(JsonObject)x.GetType().GetField(field,All).GetValue(x);
    static object Store(string dir)=>New("Store",dir,false);
    static object Vault(object s)=>New("Vault",s,New("Books",s));
    static string Dir(object s,string key)=>(string)Call(Prop(s,"Locations"),"Dir",key);
    static void Move(object s,string key,string path)=>T("StorageMigration").GetMethod("Change",All).Invoke(null,new object[]{s,key,path,CancellationToken.None,false,null});
    static string Create(object v,string kind,string zip)=>(string)Call(v,"Create",kind,zip,CancellationToken.None,null,false,null);
    static void Restore(object v,string kind,string zip,bool replace=false,Action<string> cb=null)=>Call(v,"Restore",zip,kind,replace,CancellationToken.None,cb);
    static string Txt(ZipArchive z,string n){using var r=new StreamReader(z.GetEntry(n).Open());return r.ReadToEnd();}
    static void SeedMedia(object s){foreach(string n in (string[])T("Vault").GetField("Media",All).GetValue(null)){var f=Path.Combine(Dir(s,"restored"),n);Directory.CreateDirectory(Path.GetDirectoryName(f));if(n.EndsWith("hd-frames.zip")){using var z=ZipFile.Open(f,ZipArchiveMode.Create);z.CreateEntry("idle/0000.png");}else File.WriteAllText(f,n.EndsWith("pet.json")?"{\"id\":\"miu-ai-pet\"}":"synthetic character fixture");}}
    static string Sha(byte[] b)=>Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
    public static void Old(Assembly a,string scratch){asm=a;object s=Store(Path.Combine(scratch,"source"));SeedMedia(s);string previous=a.GetName().Version.ToString(3);Dict(s,"P")["name"]="来自"+previous;Call(s,"Save");Create(Vault(s),"完整",Path.Combine(scratch,"full.zip"));}
    public static string[] Run(Assembly a,string scratch){asm=a;var checks=new List<string>();void Ok(bool ok,string n){if(!ok)throw new Exception(n);checks.Add(n);}void Fails(Action action,string n){try{action();}catch(Exception){checks.Add(n);return;}throw new Exception(n);}
        string P(string x)=>Path.Combine(scratch,x);object src=Store(P("source")),dst=Store(P("recipient"));var v=Vault(src);var target=Vault(dst);SeedMedia(src);
        var bytes=Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jJxsAAAAASUVORK5CYII=");var hash=Sha(bytes);string rel="files/"+hash+".png", reg="registry.json";
        var user="user-"+hash;var row=new JsonObject{["Id"]=user,["Name"]="微笑",["Category"]="自定义",["Tags"]="开心",["Extension"]="png",["Uses"]=9,["Recent"]=1234,["Favorite"]=true,["Automatic"]=false,["Secret"]="NO_EXPORT"};
        string registry=new JsonObject{["Version"]=1,["Items"]=new JsonArray(row),["grant"]="NO_EXPORT"}.ToJsonString();var old=Dir(src,"stickers");Directory.CreateDirectory(Path.Combine(old,"files"));File.WriteAllBytes(Path.Combine(old,rel),bytes);File.WriteAllText(Path.Combine(old,reg),registry);File.WriteAllText(Path.Combine(old,"junk.tmp"),"NO_EXPORT");Move(src,"stickers",P("custom source"));Move(dst,"stickers",P("custom destination"));
        Ok(File.Exists(P("custom source/"+rel))&&!File.Exists(P("custom source/junk.tmp")),"relocation uses selected sticker directory and ignores unrelated files");
        // Prove the export reads the selected location instead of the retained default.
        File.WriteAllText(Path.Combine(old,reg),"not a registry");var settings=Dict(src,"S");settings["livingLines"]=JsonNode.Parse("{\"morning\":[\"早安\",\"Bearer fake-328-secret\",\"C:\\\\PRIVATE\\\\x\"]}");settings["livingState"]=JsonNode.Parse("{\"Day\":\"2026-12-01\",\"Count\":4,\"token\":\"NO_EXPORT\"}");settings["stickerGrantToken"]="NO_EXPORT";Dict(src,"P")["name"]="小米";Dict(src,"P")["warmth328"]=78;Dict(src,"P")["localTemplate328"]="你好，{preferred}";Dict(src,"P")["grantLevel"]="NO_EXPORT";Call(src,"Save");
        string conf=(string)Prop(src,"Config"), destConf=(string)Prop(dst,"Config");SeedScheduler(conf);Dict(dst,"S")["grantLevel"]="本机授权";Call(dst,"Save");
        var zip=Create(v,"完整",P("full.zip"));using(var z=ZipFile.OpenRead(zip)){var text=string.Join("\n",z.Entries.Where(e=>e.FullName.EndsWith(".json")).Select(e=>Txt(z,e.FullName)));Ok(z.GetEntry("stickers/"+rel)!=null&&z.GetEntry("stickers/"+reg)!=null&&!text.Contains("NO_EXPORT")&&!text.Contains("fake-328-secret")&&!text.Contains("PRIVATE"),"scope, structured secret/path redaction and sticker registry projection");}
        foreach(var kind in new[]{"快速","设置"}){var p=Create(v,kind,P(kind+".zip"));using var z=ZipFile.OpenRead(p);Ok(z.GetEntry("config/companion328.json")!=null&&z.GetEntry("config/companion-state328.json")!=null&&!z.Entries.Any(e=>e.FullName.StartsWith("stickers/")),kind+" includes both scheduler files without stickers");}
        Restore(target,"完整",zip);Call(dst,"Reload");Ok(File.ReadAllBytes(P("custom destination/"+rel)).SequenceEqual(bytes)&&!File.Exists(P("recipient/stickers/"+rel)),"selected destination receives exact sticker bytes");Ok(JsonNode.Parse(File.ReadAllText(P("custom destination/registry.json")))["Items"][0]["Uses"].GetValue<int>()==9,"registry keeps favorites and usage");Ok(Dict(dst,"P")["name"].ToString()=="小米"&&Dict(dst,"P")["warmth328"].GetValue<int>()==78&&Dict(dst,"P")["localTemplate328"].ToString()=="你好，{preferred}"&&Dict(dst,"S")["grantLevel"].ToString()=="本机授权"&&Dict(dst,"P")["grantLevel"]==null&&Dict(dst,"S")["livingState"]["Count"].GetValue<int>()==4&&Dict(dst,"S")["livingLines"]["morning"][0].ToString()=="早安","merge into fresh profile preserves personality, counters, arrays and local permissions");VerifyScheduler(destConf,Ok);
        using(var l=(IDisposable)Call(dst,"HoldStorage"))Fails(()=>Restore(target,"完整",zip),"active storage operation refuses restore");
        var broken=P("bad.zip");File.Copy(zip,broken);using(var z=ZipFile.Open(broken,ZipArchiveMode.Update)){var e=z.GetEntry("stickers/"+rel);e.Delete();using var output=z.CreateEntry("stickers/"+rel).Open();output.WriteByte(0);}
        Fails(()=>Restore(target,"完整",broken,true),"hash mismatch rejected before applying files");var before=File.ReadAllText(P("custom destination/registry.json"));File.WriteAllText(Path.Combine(destConf,"companion328.json"),"{}");Fails(()=>Restore(target,"完整",zip,true,n=>{if(n=="已读取 stickers/registry.json")throw new IOException("injected write failure");}),"late cancellation rolls back already published configuration and registry");Ok(File.ReadAllText(Path.Combine(destConf,"companion328.json"))=="{}"&&File.ReadAllText(P("custom destination/registry.json"))==before,"rollback restores prior files byte-for-byte");
        if(File.Exists(P("legacy/full.zip"))){
            string previous;
            using(var z=ZipFile.OpenRead(P("legacy/full.zip")))previous=JsonNode.Parse(Txt(z,"manifest.json"))["version"].ToString();
            Restore(target,"完整",P("legacy/full.zip"),true);Call(dst,"Reload");
            Ok((previous=="3.2.7"||previous=="3.2.8"||previous=="3.3.0"||previous=="0.8.0"||previous=="0.8.1")&&Dict(dst,"P")["name"].ToString()=="来自"+previous,"restored full archive from genuine "+previous+" assembly");
            if(previous=="3.2.7")Ok(File.ReadAllText(P("custom destination/registry.json"))==before,"preserved sticker registry absent from 3.2.7");
        }
        return checks.ToArray();}
    static void SeedScheduler(string root){File.WriteAllText(Path.Combine(root,"companion-state328.json"),"{\"day\":\"2026-12-01\",\"count\":4,\"token\":\"NO_EXPORT\"}");File.WriteAllText(Path.Combine(root,"companion328.json"),"{\"schema\":1,\"dailyLimitMode\":\"unlimited\",\"dailyGreetingLimit\":null,\"modelTokens\":113,\"lines\":[{\"id\":\"one\",\"text\":\"喝水了吗\",\"weight\":2,\"Secret\":\"NO_EXPORT\"}],\"grant\":\"NO_EXPORT\"}");}
    static void VerifyScheduler(string root,Action<bool,string> ok){var cfg=JsonNode.Parse(File.ReadAllText(Path.Combine(root,"companion328.json")));var s=JsonNode.Parse(File.ReadAllText(Path.Combine(root,"companion-state328.json")));ok(cfg["lines"][0]["text"].ToString()=="喝水了吗"&&cfg["modelTokens"].GetValue<int>()==113&&cfg.AsObject().ContainsKey("dailyGreetingLimit")&&cfg["dailyGreetingLimit"]==null&&s["count"].GetValue<int>()==4&&s["day"].ToString()=="2026-12-01","on-disk typed scheduler configuration, day and daily count restored");}
}
