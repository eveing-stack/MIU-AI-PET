using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Media;

namespace Miu;

// Only explicit pet clicks and user-selected animation previews call this player.
internal sealed class PetSounds : IDisposable {
    readonly Store store;
    readonly Dictionary<string,byte[]> clips=new();
    SoundPlayer current;

    internal PetSounds(Store settings){
        store=settings;
        try{
            using var zip=ZipFile.OpenRead(Path.Combine(store.Assets,"pet-sounds.zip"));
            foreach(string name in U.States.Concat(new[]{"Tap","Menu","Pat","Drag","Drop"})){
                var entry=zip.GetEntry(name+".wav");
                if(entry==null||entry.Length is <44 or >160000)continue;
                using var input=entry.Open();
                var data=new byte[entry.Length];input.ReadExactly(data);
                if(data.AsSpan(34,6).SequenceEqual(new byte[]{16,0,100,97,116,97}))clips.Add(name,data);
            }
        }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or InvalidDataException or TimeoutException){
            // An incomplete sound pack must not prevent the desktop companion from starting.
        }
    }

    internal void Play(string cue){
        if(store.Bool("mute")||!store.Bool("petSounds")||!clips.TryGetValue(cue,out var clip))return;
        int volume=Math.Clamp(store.Int("petVolume",85),0,100);
        if(volume==0)return;
        try{
            Stop();
            current=new SoundPlayer(new MemoryStream(WithGain(clip,volume),false));
            current.Load();current.Play();
        }
        catch(Exception ex)when(ex is InvalidOperationException or IOException or TimeoutException or System.ComponentModel.Win32Exception){}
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
    internal void Stop(){
        current?.Stop();current?.Dispose();current=null;
    }
    public void Dispose(){
        Stop();
        clips.Clear();
    }
}
