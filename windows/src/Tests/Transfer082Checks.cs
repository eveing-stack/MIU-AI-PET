using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;

namespace Miu;

static partial class Release082Checks
{
    static void TransferCore(string dir){
        string Here(string n)=>Path.Combine(dir,n);
        var ct=CancellationToken.None;
        var source=new Store(Here("from"));
        var b=new Books(source);var v=new Vault(source,b);
        var target=new Store(Here("to"));var local=new Books(target);var next=new Vault(target,local);
        const string endpoint="https://service.invalid/v1";
        var favorite=Permissions326.Digest(endpoint);
        var j=source.S;
        j["provider"]="自定义";j["api"]="Responses";j["base"]=endpoint;j["chat"]="sample-chat";j["vision"]="sample-image";
        j["favoriteModels"]=new JsonObject{[favorite]=new JsonArray("sample-chat","sample-image")};
        j["imageReverseInstruction"]="反推静态画面";j["videoReverseInstruction"]="分镜按镜头编号输出";
        j["petVolume"]=32;j["petSounds"]=false;j["reduceMotion"]=true;j["theme"]="深色";
        j["apiKey"]="NEVER-EXPORT";source.P["name"]="小光";source.P["tone"]="温柔";
        source.Prompt="请用轻松的语气回答。";source.Save();
        File.WriteAllText(Path.Combine(source.Config,"companion-state328.json"),"{\"Count\":3}");
        File.WriteAllText(Path.Combine(source.Config,"companion328.json"),"{\"DailyGreetingLimit\":4}");
        var credentials=Path.Combine(source.MachineRoot,"credentials");Directory.CreateDirectory(credentials);
        File.WriteAllText(Path.Combine(credentials,"fixture.dpapi"),"NEVER-EXPORT");
        File.WriteAllText(Path.Combine(source.CacheRoot,"cached.tmp"),"NEVER-EXPORT");
        File.WriteAllText(Path.Combine(source.OutputRoot,".env"),"NEVER-EXPORT");
        File.WriteAllText(Path.Combine(source.OutputRoot,"partial.tmp"),"NEVER-EXPORT");
        File.WriteAllText(Path.Combine(source.OutputRoot,"render.txt"),"illustration");
        b.Read("with recursive sample(x) as (values(1) union all select x+1 from sample where x<255) insert into mem(body,at) select '星云 '||x,datetime('now') from sample",b.Mem);
        b.Read("insert into mem(body,at) values('密码是NEVER-EXPORT','2025-02-03')",b.Mem);
        var id=b.SaveMemory("我偏爱浅青色",source:"chat").Value;b.FlagMemory(id,true,true);b.FlagMemory(id,false,true);
        b.ImportAi082("",new[]{"我喜欢北极光"});
        b.Session="remote-1";b.Add("user","结论先说");b.Add("assistant","好呀。");
        var turn=b.FindMessages("结论",false,0).Single();
        b.Star(turn.Sid,turn.Role,turn.At,true);b.SaveDraft(b.Session,"草稿留在这台电脑");
        b.Session="remote-2";b.Add("user","窗前的小猫");
        string screen=Path.Combine(source.Attachments,"captures","截图.png");
        Directory.CreateDirectory(Path.GetDirectoryName(screen));
        using(var save=File.Create(screen)){
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(Sample(168,106,1)));png.Save(save);
        }
        var sticker=new StickerEngine(source,()=>"");sticker.Import(screen);
        string hash=U.Hash(screen);
        string file=Here("external.txt");File.WriteAllText(file,"NEVER-EXPORT");
        b.Read("insert into miu_media326 values('shot','remote-2','图片',1,'截图.png',"+Db.Q(screen)+","+Db.Q(hash)+",500,0,'已解析','','')");
        b.Read("insert into miu_media326 values('ref','remote-2','文档',1,'external.txt',"+Db.Q(file)+","+Db.Q(U.Hash(file))+",12,0,'已解析','','')");
        var stats=v.Overview082();
        Check(stats.Memories==258&&stats.Attachments==2&&stats.Missing==1,"Separate owned screenshot and external reference");
        string package=Here("move.miu");
        long last=0;int updates=0;
        var meter=new TransferMeter082(t=>{last=t.Done;if(t.Done>0&&t.Total>=t.Done&&t.Rate>0)updates++;});
        v.Create("换机",package,ct,null,false,null,Vault.Everything082,meter);
        Check(updates>0&&last>0,"Byte count and real transfer speed");
        using(var z=ZipFile.OpenRead(package)){
            foreach(var row in z.Entries){
                using var sr=new StreamReader(row.Open());
                if(sr.ReadToEnd().Contains("NEVER-EXPORT"))throw new InvalidDataException("Private value leaked in "+row.FullName);
            }
            Check(z.Entries.All(x=>!x.FullName.EndsWith(".dpapi")&&!x.FullName.EndsWith(".tmp")),"No credentials or temporary files");
        }
        var info=next.Inspect082(package,ct,meter);
        Check(info.Memories==257&&info.Locked==1&&info.Sessions==2&&info.Messages==3&&info.Stickers==1&&info.Missing==1&&info.Outputs==1,"Counts read from verified contents");
        Check(local.MemoryItems().Count==0&&!Directory.EnumerateFileSystemEntries(target.Backups).Any(),"Preview leaves local data alone");
        local.SaveMemory("本机保留");local.SaveMemory("我偏爱浅青色");local.Session="local-only";local.Add("user","本机内容");local.SaveDraft("local-only","保留我的输入");
        target.S["grantLevel"]="my local settings";target.P["tone"]="严谨";target.S["theme"]="浅色";target.Save();
        var conflict=next.Inspect082(package,ct);
        Check(conflict.Conflicts>=2,"Preview detects edited profile and theme");
        void Apply()=>next.Restore(package,"完整",false,ct,null,Vault.Everything082,meter,null,info.Identity);
        Apply();Apply();target.Reload();
        var kept=local.MemoryItems("浅青色").Single();
        Check(local.MemoryItems().Count==258&&kept.Locked&&kept.Pinned&&kept.Source=="manual"&&local.MemoryItems("北极光").Single().Source=="ai","Idempotent merge preserves provenance and lock");
        Check(local.FindMessages("结论",true,0).Count==1&&local.LoadDraft("remote-1")==""&&local.LoadDraft("local-only")=="保留我的输入","Favorites travel and local drafts stay");
        Check(target.Get("base")==endpoint&&target.Get("chat")=="sample-chat"&&target.Get("vision")=="sample-image"&&target.S["favoriteModels"][favorite].AsArray().Count==2,"Model endpoint and favorites on fresh PC");
        Check(target.Get("grantLevel")=="my local settings"&&!File.Exists(target.KeyFile)&&target.Get("apiKey")=="","No credentials or permission replacement");
        Check(U.S(target.P,"tone")=="严谨"&&target.Get("theme")=="浅色"&&U.S(target.P,"name")=="小光"&&target.Prompt==source.Prompt,"Defaults filled, local edits retained");
        Check(target.Int("petVolume",-1)==32&&!target.Bool("petSounds")&&target.Bool("reduceMotion")&&target.Get("videoReverseInstruction")=="分镜按镜头编号输出"&&target.Get("imageReverseInstruction")=="反推静态画面","Preferences and prompt settings");
        Check(File.ReadAllText(Path.Combine(target.OutputRoot,"render.txt"))=="illustration"&&File.Exists(Path.Combine(target.Locations.Dir("stickers"),"registry.json"))&&Directory.GetFiles(Path.Combine(target.Locations.Dir("stickers"),"files")).Length==1,"Artwork and sticker originals retained");
        Check(File.ReadAllText(Path.Combine(target.Config,"companion-state328.json")).Contains("\"count\": 3"),"Interaction state restored");
        var path=local.Read("select path from miu_media326 where id='shot'").Single()[0];
        Check(StoragePaths.Inside(path,target.Attachments)&&U.Hash(path)==hash&&local.Read("select path from miu_media326 where id='ref'").Single()[0]=="","Legacy capture relocates and external reference stays offline");
        Check(Directory.GetFiles(target.Backups,"before-restore-*.zip").Length==2,"Safety backup before each apply");
        var safety=Directory.GetFiles(target.Backups,"before-restore-*.zip").Select(f=>(File:f,Info:next.Inspect082(f,ct))).Single(r=>r.Info.Stickers==1);
        var back=new Store(Here("safety"));var backBooks=new Books(back);
        new Vault(back,backBooks).Restore(safety.File,"完整",false,ct,null,Vault.Everything082);
        Check(U.Hash(backBooks.Read("select path from miu_media326 where id='shot'").Single()[0])==hash&&
            Directory.GetFiles(Path.Combine(back.Locations.Dir("stickers"),"files")).Length==1&&
            backBooks.FindMessages("本机内容",false,0).Count==1,"Safety archive recovers local chat, image and sticker");
        bool Refused(Action action){try{action();return false;}catch(Exception ex)when(ex is IOException or InvalidDataException or OperationCanceledException){return true;}}
        string dest=Path.Combine(target.OutputRoot,"render.txt");File.WriteAllText(dest,"local work");
        Check(next.Inspect082(package,ct).FileConflicts==1,"Preview warns about conflicting artwork");
        Check(Refused(Apply)&&File.ReadAllText(dest)=="local work","Different artwork is never overwritten");
        target.Prompt="本机人设";target.S["base"]="https://other.invalid/v1";target.Save();
        var original=local.MemoryItems().Count;
        Check(Refused(()=>next.Restore(package,"完整",true,ct,n=>{if(n=="已读取 db/chat-history.db")throw new IOException("injected");},StoragePayload.Originals)),"Injected interruption");
        target.Reload();
        Check(local.MemoryItems().Count==original&&local.FindMessages("本机内容",false,0).Count==1&&target.Prompt=="本机人设"&&target.Get("base")=="https://other.invalid/v1","Rollback after published config and databases");
        var partial=new Store(Here("only-memory"));var only=new Books(partial);
        new Vault(partial,only).Restore(package,"记忆",false,ct);
        Check(only.MemoryItems().Count==257&&only.FindMessages("窗前",false,0).Count==0&&only.MemoryItems("浅青色").Single().Source=="chat","Memory only and original chat provenance");
        var tampered=Here("tampered.miu");
        void Mutate(Action<ZipArchive> change){File.Copy(package,tampered,true);using var z=ZipFile.Open(tampered,ZipArchiveMode.Update);change(z);}
        void Bad(string name,Action<ZipArchive> change){Mutate(change);Check(Refused(()=>next.Inspect082(tampered,ct)),name);}
        Bad("Reject traversal",z=>z.CreateEntry("../escape.test"));
        Bad("Reject duplicate path",z=>z.CreateEntry("manifest.json"));
        Bad("Reject modified bytes",z=>{z.GetEntry("db/memory.db").Delete();z.CreateEntry("db/memory.db");});
        Bad("Reject truncated version",z=>z.GetEntry("backup-version.json").Delete());
        Check(Refused(()=>next.Restore(package,"完整",false,ct,null,Vault.Everything082,meter,null,"swapped")),"Preview bound to selected content");
        Check(Refused(()=>v.Create("换机",Here("cancelled.miu"),new CancellationToken(true)))&&!File.Exists(Here("cancelled.miu")),"Cancel leaves no package");
        var daily=new Store(Here("daily"));var dailyBooks=new Books(daily);daily.S["keep"]=2;
        var dailyVault=new Vault(daily,dailyBooks);
        var first=Path.Combine(daily.Backups,"auto-20200101-193000.zip");
        var second=Path.Combine(daily.Backups,"auto-20200102-193000.zip");
        var manual=Path.Combine(daily.Backups,"MIU-personal.zip");
        dailyVault.Create("快速",first,ct);dailyVault.Create("快速",second,ct);dailyVault.Create("快速",manual,ct);
        File.SetLastWriteTimeUtc(first,DateTime.UtcNow.AddDays(-2));File.SetLastWriteTimeUtc(second,DateTime.UtcNow.AddDays(-1));
        var recent=dailyVault.AutoSnapshot(ct);
        Check(File.Exists(recent)&&File.Exists(second)&&!File.Exists(first)&&File.Exists(manual),"Retention touches only older daily backups");
        Check(dailyVault.AutoSnapshot(ct)==null,"Only one automatic backup a day");
        var old=Environment.GetEnvironmentVariable("MIU_082_OLD_FIXTURE");
        if(!string.IsNullOrEmpty(old)){
            var oldInfo=next.Inspect082(old,ct);
            Check(oldInfo.Version=="0.8.1"&&oldInfo.Memories==245,"Actual V0.8.1 ZIP from old binary");
            next.Restore(old,"记忆",false,ct);
            Check(local.MemoryItems("Synthetic memory").Count==245&&local.MemoryItems("Synthetic memory").All(m=>m.Source=="legacy"),"All 245 older entries preserved");
        }
    }
}
