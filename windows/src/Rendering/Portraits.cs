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
    internal static BitmapSource Face(int index=0)=>Face(Clip(index));
    internal static BitmapSource Face(string clip)
    {
        var book=Active?.Appearance;
        if(book==null||!book.Plan.Enabled)return Emergency.Still(clip);
        if(last!=book.Applied||quality!=book.Plan){cache.Clear();last=book.Applied;quality=book.Plan;}
        if(cache.TryGetValue(clip,out var image))return image;
        if(device==null&&Environment.TickCount64>=retry)device=Optics.TryOpen();
        if(device==null){if(Environment.TickCount64>=retry)retry=Environment.TickCount64+10000;return Emergency.Still(clip);}
        try{
            var frame=new float[28];
            bool unique=clip is "speaking" or "listening";
            StickerMotion.Sample(frame,unique?"idle":clip,256,clip=="wink"?.17:.21);
            if(clip=="speaking")frame[13]=1;
            if(clip=="listening"){frame[23]=1;frame[4]=-.16f;frame[9]=1;}
            device.Uniform.Book=book;device.Uniform.Dark=book.Dark;
            device.Uniform.Plan=book.Plan with{Temporal=false};
            var result=device.Frame(256,256,last,Pose.From(frame),-1,1,samples:book.Plan.Samples);
            result.Freeze();return cache[clip]=result;
        }catch(Exception ex)when(Optics.DeviceError(ex)){
            Release();retry=Environment.TickCount64+10000;return Emergency.Still(clip);
        }
    }
    internal static void Release(){
        device?.Dispose();device=null;cache.Clear();last=null;
    }
}
