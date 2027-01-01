using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

namespace Miu;

static partial class Release082Checks
{
    static async Task PetGesture(Engine e,string dir)
    {
        var pet=e.Pet;
        e.S.S["mute"]=true;
        e.Desk.Select("声音");await Capture(e.Desk,dir,"sound");
        var slider=Find<Slider>(e.Desk,"互动音量");slider.Value=31;
        Check(e.S.Int("petVolume",0)==31&&e.S.Int("volume",0)==85,"Click volume independent of voice output");
        using(var lib=ZipFile.OpenRead(Path.Combine(e.S.Assets,"pet-sounds.zip"))){
            foreach(var entry in lib.Entries.Where(x=>x.Name.EndsWith(".wav"))){
                var pcm=new byte[entry.Length];using(var stream=entry.Open())stream.ReadExactly(pcm);
                var half=PetSounds.WithGain(pcm,50);
                Check(half.AsSpan(0,44).SequenceEqual(pcm.AsSpan(0,44))&&Enumerable.Range(22,pcm.Length/2-22)
                    .All(x=>BitConverter.ToInt16(half,2*x)==BitConverter.ToInt16(pcm,2*x)/2),"Half gain PCM "+entry.Name);
            }
        }
        e.S.S["tapStickers"]=true;
        var reactions=Enumerable.Range(0,48).Select(i=>pet.Tap(false,i-60)).ToArray();
        Check(reactions.Distinct().Count()==48&&reactions.All(id=>id.StartsWith("miu-")&&StickerEngine.ValidId(id)),"All 48 desktop stickers before repeat");
        e.S.S["tapStickers"]=false;pet.ResetReactions();
        var first=Enumerable.Range(0,5).Select(i=>pet.Tap(false,i+1)).ToArray();
        Check(first.Distinct().Count()==5,"Five distinct single click reactions");
        Check(pet.Tap(false,5.18)=="Greeting"&&pet.Tap(false,5.32)=="Excited","Double click and three click reactions");
        e.S.S["tapStickers"]=true;
        pet.Set("touch","Idle",12,0);pet.Set("manual","Sleep",8,60);await Task.Delay(280);
        Check(pet.State=="Sleep","Sleep before clicking");
        pet.RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice,Environment.TickCount){RoutedEvent=UIElement.MouseEnterEvent});
        await Task.Delay(180);Check(pet.State=="Sleep","Hover does not wake pet");
        Check(pet.Tap(true,6.6)=="WakeUp","Wake gesture");await Task.Delay(375);Check(pet.State=="WakeUp","Wake pose rendered");
        foreach(int hz in new[]{60,144}){
            using var renderer=new RealtimePet();
            double x=0,y=0;
            float[] pose=(float[])typeof(RealtimePet).GetField("pose",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(renderer);
            void Run(bool moving,bool motion=true){
                if(moving){x+=970d/hz;y-=580d/hz;}
                renderer.Motion("Relaxed",10,1d/hz,1,0,0,0,moving,x,motion,y);
            }
            for(int i=0;i<hz;i++)Run(true);
            float ear=pose[16],shell=pose[4];
            Check(ear>.06&&shell<-.08,"Ear and shell lag at "+hz+" Hz");
            if(hz==144&&renderer.Ready){
                await Until(()=>renderer.Draw(648),"Rendered real GPU pose");
                var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(renderer.Frame));
                using var f=File.Create(Path.Combine(dir,"drag.png"));png.Save(f);
            }
            for(int i=0;i<hz*2;i++)Run(false);
            Check(Math.Abs(pose[4])<.06&&Math.Abs(pose[16])<.01&&pose.All(float.IsFinite),"Spring settles at "+hz+" Hz");
            Run(true,false);
            Check(Math.Abs(pose[4])+Math.Abs(pose[16])<.001,"Reduced motion at "+hz+" Hz");
        }
    }
}
