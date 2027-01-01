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
    static readonly Dictionary<string,BitmapSource> portraits=new();
    internal static string Key(Look look)=>LookBook.Hash(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(look));
    static readonly Dictionary<string,BitmapSource> posters=new();
    static readonly string pearl=Key(Look.Preset(0));
    internal static string Shape(Look l){
        bool bare=l.Glasses+l.Cape+l.Garment+l.Hat+l.Neck==0;
        return FormattableString.Invariant($"{l.EarStyle}{l.EyeStyle}{l.EyeMood}-{l.Hat}{l.Neck}{l.Glasses}{l.Cape}{l.Garment}-{(l.Cape>0?l.CapeStyle:0)}{(l.Garment>0?l.GarmentStyle:0)}{(l.Glasses>0&&l.Cord?1:0)}-{(bare?l.Shell:0)}{(bare?l.Ears:0)}{(bare?l.Visor:0)}");
    }
    static BitmapSource? Poster(string name){
        lock(posters){
            if(posters.TryGetValue(name,out var found))return found;
            try{
                using var stream=StillCache.Open(name);
                if(stream==null)return null;
                var image=BitmapFrame.Create(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                if(image.PixelWidth!=512||image.PixelHeight!=512)return null;
                image.Freeze();
                if(posters.Count>=64)posters.Clear();
                return posters[name]=image;
            }catch(Exception ex)when(LookBook.IsInputError(ex)||ex is FileFormatException or InvalidOperationException){return null;}
        }
    }
    // Shape alone ignores custom colours and lighting. Never substitute a nearby look in a live grid.
    internal static BitmapSource? Exact(Look look,string clip="idle"){
        string key=Key(look);
        if(clip=="relaxed")clip="deep-idle";
        if(key==pearl&&Array.IndexOf(WardrobeStills.Clips,clip)>=0)return Still(clip);
        if(clip=="idle"&&!WardrobeStills.Resting.Contains(key))return null;
        string name=clip=="idle"?Shape(look):key+"/"+clip;
        if(!WardrobeStills.Names.Contains(name+".png"))return null;
        return Poster(name)??Still(clip);
    }
    internal static void Cache(Look look,BitmapSource frame){
        lock(portraits){
            if(portraits.Count>=24)portraits.Clear();
            portraits[Key(look)]=frame;
        }
    }
    internal static BitmapSource FaceOption(Look look)=>
        Poster(Shape(look))??ForLook(new Look{EyeStyle=look.EyeStyle,EarStyle=look.EarStyle});
    internal static BitmapSource ForLook(Look look,string clip="idle")=>Resolve(look,clip,out _);
    internal static BitmapSource ActionSample(Look look,string clip,out bool basic){
        var image=Resolve(look,clip,out basic);
        return basic?ForLook(Look.Preset(0),clip):image;
    }
    internal static BitmapSource Resolve(Look look,string clip,out bool noPose){
        noPose=false;
        string key=Key(look);
        BitmapSource? saved;
        lock(portraits)portraits.TryGetValue(key,out saved);
        if(clip=="relaxed")clip="deep-idle";
        if(key==pearl&&clip is not ("speaking" or "listening" or "confused" or "curious" or "seeing" or "searching" or "sad"))return Still(clip);
        if(clip!="idle"){
            if(Poster(key+"/"+clip) is {} pose)return pose;
            // A custom eye may have a resting portrait but no action set. Match the outfit and ears first.
            if(look.Neck is >=1 and <=9){
                var theme=new Look();theme.Dress(look.Neck);theme.EarStyle=look.EarStyle;
                var variant=look.Copy();variant.EyeStyle=theme.EyeStyle;variant.EyeMood=theme.EyeMood;
                if((saved==null?Shape(variant)==Shape(theme):Key(variant)==Key(theme))&&
                    Poster(Key(theme)+"/"+clip) is {} action)return action;
            }
            noPose=true;
        }
        return saved??Poster(Shape(look))??Partial(look)??Still(clip);
    }
    // A new mix made with 3D off has no rendered portrait yet. Never put a removed item back on.
    static BitmapSource? Partial(Look look){
        if(look.Neck!=0){
            var theme=new Look();theme.Dress(look.Neck);
            if(theme.Hat==look.Hat&&(theme.Glasses==0||theme.Glasses==look.Glasses)&&
                (theme.Cape==0||theme.Cape==look.Cape&&theme.CapeStyle==look.CapeStyle)&&
                (theme.Garment==0||theme.Garment==look.Garment&&theme.GarmentStyle==look.GarmentStyle)){
                theme.EarStyle=look.EarStyle;
                theme.EyeStyle=look.EyeStyle;theme.EyeMood=0;
                return Poster(Shape(theme));
            }
        }
        if(look.Hat!=0)return Poster(Shape(new Look{Hat=look.Hat}));
        if(look.Neck!=0)return Poster(Shape(new Look{Neck=look.Neck}));
        if(look.CapeStyle==9&&look.Cape==1)return Poster(Shape(new Look{Cape=1,CapeStyle=9}));
        var basic=new Look{Glasses=look.Glasses,Cord=look.Cord,Cape=look.CapeStyle==0?look.Cape:0,
            Garment=look.GarmentStyle==0?look.Garment:0};
        if(basic.Glasses+basic.Cape+basic.Garment==0){basic.EarStyle=look.EarStyle;basic.EyeStyle=look.EyeStyle;}
        return Poster(Shape(basic));
    }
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
