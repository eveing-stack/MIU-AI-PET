using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Security.Cryptography;
using System.Threading;

namespace Miu;

// File consumers spanning await hold Store.HoldStorage(): migration/restore fail fast while one is active.
static class StorageOperation326 {
    internal static IDisposable Enter(Store s,bool exclusive){var f=Path.Combine(s.Config,".miu-storage-operation");StoragePaths.Plain(f);
        try{return new FileStream(f,FileMode.Open,FileAccess.Read,exclusive?FileShare.None:FileShare.Read);}catch(IOException e){throw new IOException("正在读写资料，请等待当前附件、导出或录音任务结束",e);}}
}

// Synchronous, thread-affine, recursive lease. Take it INSIDE a worker, never across await.
sealed class StorageLease : IDisposable
{
    readonly Mutex mutex;
    StorageLease(Store s){mutex=new Mutex(false,"Local\\MIU-Storage326-"+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s.Config.ToUpperInvariant()))));
        bool owned=false;try{try{owned=mutex.WaitOne(TimeSpan.FromSeconds(5));}catch(AbandonedMutexException){owned=true;}
            if(!owned)throw new IOException("另一个资料操作尚未完成，请稍后重试");if(!s.Locations.IsCurrent())throw new IOException("另一进程已切换存储位置，请重新启动 MIU");}
        catch{if(owned)mutex.ReleaseMutex();mutex.Dispose();throw;}}
    internal static StorageLease Enter(Store s)=>new(s);
    public void Dispose(){mutex.ReleaseMutex();mutex.Dispose();}
}

static class StorageMigration
{
    internal static void CheckDbPath(string f){foreach(var ext in new[]{"","-wal","-shm","-journal"})StoragePaths.Plain(f+ext);}
    internal static void Verify(string f,bool memory){CheckDbPath(f);using var d=new Db(f,true);var result=d.Query("pragma integrity_check");if(result.Count!=1||result[0][0]!="ok"||d.Query("pragma user_version")[0][0]!="1"||d.Query("select name from sqlite_master where type in ('trigger','view')").Count!=0)throw new IOException("数据库完整性或版本检查失败");
        StorageMedia326.ValidateVirtual(d);if(memory)d.Query("select id,body,at from mem limit 1");else{d.Query("select id,sid,role,body,at from msgs limit 1");d.Query("select id,day,reserve,actual,input,output,cached,charge from budget limit 1");StorageMedia326.Check(d);}}
    internal static void Snapshot(string source,string target,bool memory){CheckDbPath(source);using(var db=new Db(source,true))db.Snapshot(target);Verify(target,memory);}
    internal static void CopyFile(string f,string t,CancellationToken ct){StoragePaths.Plain(f);using var inp=new FileStream(f,FileMode.Open,FileAccess.Read,FileShare.Read);using var o=new FileStream(t,FileMode.CreateNew,FileAccess.Write,FileShare.None);byte[] b=new byte[131072];int n;while((n=inp.Read(b))>0){ct.ThrowIfCancellationRequested();o.Write(b,0,n);}o.Flush(true);}
    // Copy to unique sibling files on each destination volume. Publishing never overwrites.
    internal static void Change(Store s,string key,string directory,CancellationToken ct,bool useRetainedDefaults=false,Action<string> progress=null){
        using var activity=StorageOperation326.Enter(s,true);using var lease=StorageLease.Enter(s);var old=s.Locations;var next=old.Next(key,directory);ct.ThrowIfCancellationRequested();
        if(useRetainedDefaults&&directory!=null)throw new IOException("只有恢复默认位置时可启用原位置已有文件");
        var changes=StoragePaths.Items.Where(i=>!StoragePaths.Same(old.Dir(i.Key),next.Dir(i.Key))).ToArray();
        var staged=new List<(string Tmp,string Dest,bool Db,bool Memory)>();var published=new List<string>();var guards=new Stack<Db>();
        try{foreach(var item in changes){var k=item.Key;var src=old.Dir(k);var dest=next.Dir(k);foreach(var i in StoragePaths.Items){var from=old.Dir(i.Key);if(StoragePaths.Overlap(from,dest)&&!(StoragePaths.Database(k)!=null&&StoragePaths.Database(i.Key)!=null&&StoragePaths.Same(from,dest)))throw new IOException("新位置和现用目录相互包含");}
            StoragePaths.Local(dest);Directory.CreateDirectory(dest);StoragePaths.Plain(dest);string db=StoragePaths.Database(k);
            if(db==null&&!useRetainedDefaults&&Directory.EnumerateFileSystemEntries(dest).Any())throw new IOException("目标目录非空，请选择新的空目录。原有文件未改动。");
            if(db!=null){var f=Path.Combine(src,db);CheckDbPath(f);if(!File.Exists(f))throw new IOException("源资料库缺失");var g=new Db(f);guards.Push(g);g.Query("begin immediate");}
            foreach(var entry in old.Files(k)){ct.ThrowIfCancellationRequested();var target=Path.Combine(dest,entry.Rel);StoragePaths.Plain(target);if(db!=null)CheckDbPath(target);
                if(File.Exists(target)){if(!useRetainedDefaults)throw new IOException("目标已有同名资料库或文件，未替换："+target);if(db!=null)Verify(target,k=="memory");continue;}
                if(db!=null&&new[]{"-wal","-shm","-journal"}.Any(x=>File.Exists(target+x)))throw new IOException("目标仍有 SQLite 日志文件");
                Directory.CreateDirectory(Path.GetDirectoryName(target));string tmp=Path.Combine(Path.GetDirectoryName(target),".miu-"+U.Id());staged.Add((tmp,target,db!=null,k=="memory"));
                if(db!=null)Snapshot(entry.Path,tmp,k=="memory");else{CopyFile(entry.Path,tmp,ct);if(U.Hash(entry.Path)!=U.Hash(tmp))throw new IOException("文件复制校验失败");}progress?.Invoke("已校验 "+item.Label);}}
            foreach(var x in staged){ct.ThrowIfCancellationRequested();StoragePaths.Plain(x.Dest);File.Move(x.Tmp,x.Dest,false);published.Add(x.Dest);if(x.Db)Verify(x.Dest,x.Memory);else using(File.OpenRead(x.Dest)){}progress?.Invoke("已读取 "+Path.GetFileName(x.Dest));}
            ct.ThrowIfCancellationRequested();next.Persist();s.Locations=next;
        }catch{foreach(var f in published.AsEnumerable().Reverse())File.Delete(f);throw;}
        finally{while(guards.Count>0)guards.Pop().Dispose();foreach(var x in staged)if(File.Exists(x.Tmp))File.Delete(x.Tmp);}}
}
