using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Media;

namespace Miu;

// Only explicit pet clicks and user-selected animation previews call this player.
internal sealed class PetSounds : IDisposable {
    readonly Store store;
    readonly Dictionary<string,SoundPlayer> clips=new();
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
                var player=new SoundPlayer(new MemoryStream(data,false));
                player.Load();clips.Add(name,player);
            }
        }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or InvalidDataException or TimeoutException){
            // An incomplete sound pack must not prevent the desktop companion from starting.
        }
    }

    internal void Play(string cue){
        if(store.Bool("mute")||!store.Bool("petSounds")||!clips.TryGetValue(cue,out var clip))return;
        try{clip.Play();current=clip;}
        catch(Exception ex)when(ex is InvalidOperationException or IOException or TimeoutException or System.ComponentModel.Win32Exception){}
    }

    internal void Stop(){
        current?.Stop();current=null;
    }
    public void Dispose(){
        Stop();
        foreach(var clip in clips.Values)clip.Dispose();
        clips.Clear();
    }
}
