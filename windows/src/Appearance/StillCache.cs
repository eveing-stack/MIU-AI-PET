#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;

namespace MiuStudio;

internal static class StillCache
{
    // Bump the recipe when a look, pose, lighting or shader changes. A rebuild of UI code reuses it.
    const string Recipe="Wardrobe-v1", Ready="complete.tsv", Journal="pending.tsv";
    static volatile string? active;
    static string Folder(string home)=>Path.Combine(home,"Cache",Recipe);
    static bool Published(string dir)=>File.Exists(Path.Combine(dir,Ready));

    // Read-only. A missing poster never schedules work in a view or during a look change.
    internal static FileStream? Open(string name)
    {
        string? dir=active;
        if(dir==null||!WardrobeStills.Names.Contains(name+".png"))return null;
        var file=new FileInfo(Path.Combine(dir,name+".png"));
        return file.Exists&&file.Length is >0 and <=2000000
            ?new FileStream(file.FullName,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete):null;
    }

    internal static void Start(string home,CancellationToken quit)
    {
        var dir=Folder(home);
        if(Published(dir))active=dir;
        var worker=new Thread(()=>{
            try{
                while(Prepare(home,null,quit)==5&&!quit.WaitHandle.WaitOne(1000)){}
            }catch(OperationCanceledException){}catch(ObjectDisposedException){}
        }){IsBackground=true,Name="MIU stills",Priority=ThreadPriority.BelowNormal};
        worker.SetApartmentState(ApartmentState.STA);
        worker.Start();
    }

    readonly record struct Stamp(long Size,long Time,string Digest)
    {
        internal bool Matches(string path,bool verify)
        {
            var file=new FileInfo(path);
            if(!file.Exists||file.Length!=Size||Size is <=0 or >2000000)return false;
            if(!verify&&file.LastWriteTimeUtc.Ticks==Time)return true;
            using var input=file.OpenRead();
            return Convert.ToHexString(SHA256.HashData(input))==Digest;
        }
        internal string Line(string name)=>FormattableString.Invariant($"{name}\t{Size}\t{Time}\t{Digest}");
    }

    static void ReadIndex(string path,Dictionary<string,Stamp> index)
    {
        if(!File.Exists(path)||new FileInfo(path).Length>2000000)return;
        foreach(string line in File.ReadLines(path)){
            var row=line.Split('\t');
            if(row.Length==4&&row[3].Length==64&&long.TryParse(row[1],out long bytes)&&long.TryParse(row[2],out long ticks))
                index[row[0]]=new Stamp(bytes,ticks,row[3]);
        }
    }

    static Stamp Save(string file,BitmapSource image)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        using var png=new MemoryStream();
        WardrobeStills.Encode(png,image);
        string part=file+".part";
        using(var output=new FileStream(part,FileMode.Create,FileAccess.Write,FileShare.None))png.WriteTo(output);
        File.Move(part,file,true);
        return new Stamp(png.Length,File.GetLastWriteTimeUtc(file).Ticks,
            Convert.ToHexString(SHA256.HashData(png.GetBuffer().AsSpan(0,(int)png.Length))));
    }

    // Both entry points run the whole list. Setup checks hashes, normal launches check size and time first.
    internal static int Prepare(string home,Action<int>? progress,CancellationToken quit=default)
    {
        try{
            string dir=Folder(home);
            Directory.CreateDirectory(dir);
            using var lease=new FileStream(Path.Combine(dir,"batch.lock"),FileMode.OpenOrCreate,FileAccess.Write,FileShare.None);
            var items=WardrobeStills.Items;
            var index=new Dictionary<string,Stamp>(StringComparer.Ordinal);
            string complete=Path.Combine(dir,Ready),pending=Path.Combine(dir,Journal);
            bool published=Published(dir);
            ReadIndex(complete,index);
            ReadIndex(pending,index);
            var valid=new List<string>(items.Count);
            progress?.Invoke(0);
            var missing=new List<WardrobeStills.Still>();
            foreach(var item in items){
                quit.ThrowIfCancellationRequested();
                if(!index.TryGetValue(item.Name,out var stamp)||!stamp.Matches(Path.Combine(dir,item.Name),progress!=null||!published))
                    missing.Add(item);
                else{
                    valid.Add(stamp.Line(item.Name));
                    if(valid.Count%32==0)progress?.Invoke(valid.Count);
                }
            }
            int done=items.Count-missing.Count;
            if(done!=0)progress?.Invoke(done);
            if(missing.Count>0){
                File.WriteAllLines(pending+".part",valid);
                File.Move(pending+".part",pending,true);
                if(published){active=null;File.Delete(complete);}
                var drive=new DriveInfo(Path.GetPathRoot(dir)!);
                if(drive.AvailableFreeSpace<64L*1024*1024)return 3;
                using var log=new StreamWriter(pending,true){AutoFlush=true};
                using var gpu=Optics.TryOpen();
                if(gpu==null)return 4;
                // Keep one encode in flight while the GPU draws the next frame. Only one writer owns the journal.
                Task writer=Task.CompletedTask;
                try{
                    for(int i=0;i<missing.Count;i++){
                        quit.ThrowIfCancellationRequested();
                        if(i%32==0&&drive.AvailableFreeSpace<64L*1024*1024)return 3;
                        var item=missing[i];
                        var frame=WardrobeStills.Draw(gpu,item.Item,item.Clip);
                        writer.GetAwaiter().GetResult();
                        writer=Task.Run(()=>{
                            var stamp=Save(Path.Combine(dir,item.Name),frame);
                            index[item.Name]=stamp;
                            log.WriteLine(stamp.Line(item.Name));
                            done++;
                            progress?.Invoke(done);
                        });
                    }
                }finally{writer.GetAwaiter().GetResult();}
            }
            if(!published||missing.Count>0){
                string part=complete+".part";
                File.WriteAllLines(part,items.ConvertAll(x=>index[x.Name].Line(x.Name)));
                File.Move(part,complete,true);
                File.Delete(pending);
            }
            active=dir;
            return 0;
        }catch(IOException ex)when((ex.HResult&0xffff)==32){return 5;}
        catch(IOException ex)when((ex.HResult&0xffff) is 39 or 112){return 3;}
        catch(IOException){return 1;}
        catch(UnauthorizedAccessException){return 1;}
        catch(Exception ex)when(Optics.DeviceError(ex)){return 4;}
        catch(Exception ex)when(ex is ArgumentException or NotSupportedException or InvalidDataException or CryptographicException){return 1;}
    }
}
