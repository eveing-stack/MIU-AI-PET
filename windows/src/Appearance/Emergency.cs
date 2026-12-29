#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MiuStudio;

// One still per expression for disabled real-time rendering and device recovery. No frame sequencing.
internal static class Emergency
{
    static readonly Dictionary<string,BitmapSource> stills=new();
    internal static BitmapSource Still(string clip="idle")
    {
        lock(stills){
            if(stills.TryGetValue(clip,out var cached))return cached;
            try{
                if(clip.Length<1||clip.Length>32||clip.AsSpan().IndexOfAnyExcept("abcdefghijklmnopqrstuvwxyz-")>=0)throw new InvalidDataException();
                using var file=File.OpenRead(Path.Combine(AppContext.BaseDirectory,"assets","appearance","rest",clip+".png"));
                var image=BitmapFrame.Create(file,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                image.Freeze();return stills[clip]=image;
            }catch(Exception ex)when(LookBook.IsInputError(ex)||ex is FileFormatException or InvalidOperationException){
                if(clip!="idle")return Still();
                using var fallback=typeof(Emergency).Assembly.GetManifestResourceStream("rest.png");
                if(fallback!=null){
                    var image=BitmapFrame.Create(fallback,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                    image.Freeze();return stills[clip]=image;
                }
                var blank=BitmapSource.Create(1,1,96,96,PixelFormats.Pbgra32,null,new byte[4],4);
                blank.Freeze();return stills[clip]=blank;
            }
        }
    }
}
