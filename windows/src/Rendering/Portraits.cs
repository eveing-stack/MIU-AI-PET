using System;
using System.Collections.Generic;
using System.Windows.Media.Imaging;
using MiuStudio;

namespace Miu;

// The UI reuses a frozen result for still portraits, never a timeline.
internal static class Portraits
{
    static readonly string[] samples={"idle","wink","thinking","sleep","surprised","angry","failed","speaking","happy","excited","listening","greeting"};
    static readonly Dictionary<string,BitmapSource> cache=new();
    internal static Store Active;
    static Look last;
    static RenderPlan quality;
    static Optics device;
    static long retry;
    internal static string Clip(int index)=>index<samples.Length&&index>=0?samples[index]:
        index>=12&&index<12+StickerEngine.Builtins.Length?StickerEngine.Builtins[index-12].Id[4..]:"idle";
    internal static BitmapSource Action(string id)=>Face(Pet.ClipFor(id));
    internal static BitmapSource Face(int index=0)=>Face(Clip(index));
    internal static BitmapSource Face(string clip)
    {
        var book=Active?.Appearance;
        if(book==null)return Emergency.Still(clip);
        if(!book.Plan.Enabled)return Emergency.ActionSample(book.Applied,clip,out _);
        if(last!=book.Applied||quality!=book.Plan){cache.Clear();last=book.Applied;quality=book.Plan;}
        if(cache.TryGetValue(clip,out var image))return image;
        // Emergency owns the preset cache. Do not retain a temporary basic image past first-run preparation.
        if(Emergency.Exact(last,clip) is {} preset)return preset;
        if(device==null&&Environment.TickCount64>=retry)device=Optics.TryOpen();
        if(device==null){if(Environment.TickCount64>=retry)retry=Environment.TickCount64+10000;return Emergency.ActionSample(book.Applied,clip,out _);}
        try{
            var frame=new float[28];
            var model=StickerMotion.Portrait(frame,clip,176);
            device.Uniform.Book=book;device.Uniform.Dark=book.Dark;
            device.Uniform.Plan=book.Plan with{Temporal=false};
            var result=device.Frame(176,176,last,model,-1,1,samples:Math.Min(2,book.Plan.Samples));
            result.Freeze();return cache[clip]=result;
        }catch(Exception ex)when(Optics.DeviceError(ex)){
            Release();retry=Environment.TickCount64+10000;return Emergency.ActionSample(book.Applied,clip,out _);
        }
    }
    internal static void Release(){
        device?.Dispose();device=null;cache.Clear();last=null;
    }
}
