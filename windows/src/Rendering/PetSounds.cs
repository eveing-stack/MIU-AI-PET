using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Media;
using System.Threading;
using System.Threading.Tasks;

namespace Miu;

// Clicks and previews share the volume setting. Ambient cues require opt-in.
internal sealed class PetSounds : IDisposable {
    readonly Store store;
    readonly Dictionary<string,byte[]> clips=new();
    SoundPlayer current;
    bool ambient;
    int revision;
    Task playback=Task.CompletedTask;

    internal PetSounds(Store settings){
        store=settings;
        try{
            using var zip=ZipFile.OpenRead(Path.Combine(store.Assets,"pet-sounds.zip"));
            foreach(string name in U.States.Concat(new[]{"Tap","Menu","Pat","Drag","Drop"}).Concat(StickerEngine.Builtins.Select(x=>x.Id))){
                var entry=zip.GetEntry(name+".wav");
                if(entry==null||entry.Length is <44 or >288044)continue;
                using var input=entry.Open();
                var data=new byte[entry.Length];input.ReadExactly(data);
                if(data.AsSpan(34,6).SequenceEqual(new byte[]{16,0,100,97,116,97}))clips.Add(name,data);
            }
        }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or InvalidDataException or TimeoutException){
            // An incomplete sound pack must not prevent the desktop companion from starting.
        }
    }

    internal void Play(string cue)=>Start(cue,false);
    internal void PlayIdle(string cue)=>Start(cue,true);
    void Start(string cue,bool idle){
        if(store.Bool("mute")||!store.Bool("petSounds")||!clips.TryGetValue(cue,out var clip))return;
        int volume=Math.Clamp(store.Int("petVolume",85),0,100);
        if(volume==0)return;
        ambient=idle;
        Queue(clip,volume);
    }
    // Serialize SoundPlayer calls off the dispatcher. A newer click supersedes queued cues.
    void Queue(byte[] clip,int volume){
        int request=Interlocked.Increment(ref revision);
        playback=playback.ContinueWith(_=>{
            if(request!=Volatile.Read(ref revision))return;
            try{
                current?.Stop();current?.Dispose();current=null;
                if(clip==null)return;
                current=new SoundPlayer(new MemoryStream(WithGain(clip,volume),false));
                current.Load();
                if(request==Volatile.Read(ref revision))current.Play();
            }
            catch(Exception ex)when(ex is InvalidOperationException or IOException or TimeoutException or System.ComponentModel.Win32Exception){}
        },TaskScheduler.Default);
    }

    // Bundled pet cues use a 44-byte WAVE header and signed 16-bit PCM.
    internal static byte[] WithGain(byte[] source,int level){
        if(level>=100)return source;
        byte[] scaled=(byte[])source.Clone();
        for(int i=44;i+1<scaled.Length;i+=2){
            var sample=scaled.AsSpan(i,2);
            BinaryPrimitives.WriteInt16LittleEndian(sample,(short)(BinaryPrimitives.ReadInt16LittleEndian(sample)*level/100));
        }
        return scaled;
    }
    internal void StopIdle(){if(ambient)Stop();}
    internal void Stop(){
        ambient=false;
        Queue(null,0);
    }
    public void Dispose(){
        Stop();
        clips.Clear();
    }
}
