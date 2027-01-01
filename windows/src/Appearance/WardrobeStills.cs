#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Media.Imaging;
using Miu;

namespace MiuStudio;

// The installer and portable app use the same full catalogue, independent of the active look.
internal static class WardrobeStills
{
    internal const int Count=3771;
    internal static readonly string[] Clips="greeting wink happy success sleep thinking excited surprised working coding failed waiting wake-up angry idle deep-idle got-it nope thanks please sorry high-five bye like shy giggle rofl teary speechless sweat puzzled dizzy idea loading rush stuck rendering slacking off-work low-battery hug nuzzle heart-hands cheer cheers yawn pet-me gift-star".Split(' ');
    internal sealed record Still(string Name,Look Item,string Clip);

    internal static readonly List<Still> Items=Catalogue();
    internal static readonly HashSet<string> Resting=new(Items.FindAll(x=>x.Clip=="idle").ConvertAll(x=>Emergency.Key(x.Item)));
    internal static readonly HashSet<string> Names=new(Items.ConvertAll(x=>x.Name),StringComparer.Ordinal);

    static List<Still> Catalogue()
    {
        var items=new List<Still>(Count);
        var written=new HashSet<string>(StringComparer.Ordinal);
        void Add(Look item,string id="idle",string? identity=null){
            string key=(id=="idle"?Emergency.Shape(item):(identity??Emergency.Key(item))+"/"+id)+".png";
            if(written.Add(key))items.Add(new Still(key,item,id));
        }
        var actions="speaking listening confused curious seeing searching sad".Split(' ');
        for(int theme=0;theme<=9;theme++){
            var outfit=Look.Preset(0);
            if(theme>0)outfit.Dress(theme);
            for(int ear=0;ear<6;ear++){
                outfit=outfit.Copy();outfit.EarStyle=ear;
                string identity=Emergency.Key(outfit);
                if(theme+ear>0)foreach(string id in Clips)Add(outfit,id,identity);
                foreach(string id in actions)Add(outfit,id,identity);
                for(int eye=0;eye<6;eye++){
                    var variant=outfit.Copy();variant.EyeStyle=eye;variant.EyeMood=0;
                    Add(variant);
                }
            }
        }
        for(int preset=1;preset<=3;preset++)Add(Look.Preset(preset));
        for(int g=0;g<=4;g++)for(int c=0;c<=3;c++)for(int t=0;t<=4;t++){
            Add(new Look{Glasses=g,Cape=c,Garment=t});
            if(g>0)Add(new Look{Glasses=g,Cape=c,Garment=t,Cord=false});
        }
        for(int i=1;i<=9;i++){
            var item=Look.Preset(0);item.Dress(i);
            if(item.Hat!=0)Add(new Look{Hat=i,HatColor=item.HatColor,TrimColor=item.TrimColor});
            if(item.CapeStyle==9)Add(new Look{Cape=1,CapeStyle=9,CapeColor=item.CapeColor,TrimColor=item.TrimColor});
            Add(new Look{Neck=i,TrimColor=item.TrimColor});
        }
        if(items.Count!=Count)throw new InvalidDataException("Unexpected still catalogue.");
        return items;
    }

    internal static BitmapSource Draw(Optics gpu,Look item,string id)
    {
        var model=StickerMotion.Portrait(new float[28],id,512);
        var image=gpu.Frame(512,512,item,model,-1,1,samples:8);
        image.Freeze();
        return image;
    }
    internal static void Encode(Stream stream,BitmapSource image)
    {
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        encoder.Save(stream);
    }
}
