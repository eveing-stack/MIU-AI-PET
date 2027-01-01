#nullable enable
using System;
using System.Linq;

namespace MiuStudio;

public sealed partial class Look
{
    // IDs 0–2 match the verified A / B / C candidates. Cinema is a soft porcelain variant.
    public const int PearlId=0, Ice=1, Soft=2, Liquid=3, Frosted=4, Titanium=5, Obsidian=6, Rose=7, AuroraId=8, Jade=9;
    public static readonly int[] Materials=[PearlId,Ice,Liquid,Frosted,Titanium,Obsidian,Rose,AuroraId,Jade];
    public static bool IsGlass(int mat)=>mat is Ice or Frosted;
    public static Look Material(int index)
    {
        if(index<=Soft)return Preset(index);
        var l=Preset(index==Frosted?1:0);
        (l.BodyColor,l.Metal,l.Roughness,l.Coat,l.Pearl,l.Transparency)=index switch{
            Liquid=>("#CBD6EE",96,8,92,5,0),
            Frosted=>("#E6F5FF",0,64,25,14,72),
            Titanium=>("#8C99AF",84,45,25,15,0),
            Obsidian=>("#32364D",41,16,88,5,0),
            Rose=>("#E3AA91",82,23,54,14,0),
            AuroraId=>("#BAC6FA",26,18,71,88,0),
            Jade=>("#A7DBBF",0,46,48,34,45),
            _=>throw new ArgumentOutOfRangeException(nameof(index))
        };
        l.Ears=l.Shell=index;
        l.EarRoughness=l.Roughness;
        l.EarColor=l.BodyColor;
        l.Transmission=index switch {Jade=>64,Frosted=>71,_=>24};
        if(index==Frosted){l.ShellDepth=5.4;l.ShellIor=1.48;l.EarIor=1.48;l.ShellDispersion=l.EarDispersion=11;}
        return l;
    }
    public void UsePart(int target,int material)
    {
        var l=Material(material);
        switch(target){
            case 0:
                Shell=l.Shell;BodyColor=l.BodyColor;Metal=l.Metal;Transparency=l.Transparency;
                ShellTransmission=l.ShellTransmission;ShellDispersion=l.ShellDispersion;
                ShellDepth=l.ShellDepth;ShellIor=l.ShellIor;
                Roughness=l.Roughness;Coat=l.Coat;Pearl=l.Pearl;
                break;
            case 1:
                Visor=l.Visor;Thickness=l.Thickness;Ior=l.Ior;
                Reflection=l.Reflection;Frost=l.Frost;Dispersion=l.Dispersion;Clarity=l.Clarity;
                GlassColor=l.GlassColor;break;
            case 2:
                EarRoughness=l.EarRoughness;EarDispersion=l.EarDispersion;
                EarDepth=l.EarDepth;EarIor=l.EarIor;
                Ears=l.Ears;Transmission=l.Transmission;EarGlow=l.EarGlow;
                EarColor=l.EarColor;EarLightColor=l.EarLightColor;break;
            case 3:
                EyeColor=l.EyeColor;EyeGradient=l.EyeGradient;EyePower=l.EyePower;EyeGlow=l.EyeGlow;HaloRadius=l.HaloRadius;break;
            case 4:
                RingColor=l.RingColor;RingPower=l.RingPower;RingSpeed=l.RingSpeed;RingPulse=l.RingPulse;break;
            case 5:
                ShadePower=l.ShadePower;ShadeSoft=l.ShadeSoft;ShadeSize=l.ShadeSize;break;
        }
    }
    public void UseLighting(int index)
    {
        Lights=index switch{
            0 or 1 or 2=>Preset(index).Lights,
            3=>[new(320,54,59,6800,98),new(37,48,54,7450,100),new(111,10,37,8000,88)],
            4=>[new(260,14,144,2350,54),new(42,27,43,6000,76),new(110,4,96,3500,36)],
            5=>[new(50,42,36,11200,84),new(314,17,27,8100,92),new(250,26,68,11500,68)],
            6=>[new(312,27,76,7400,72){UseTint=true,Tint="#AC8EF9"},new(51,20,61,8500,62){UseTint=true,Tint="#73F2ED"},new(139,32,101,11000,52)],
            7=>Preset(0).Lights,
            _=>throw new ArgumentOutOfRangeException(nameof(index))
        };
        Ambient=index switch{2=>25,3=>76,4=>31,5=>17,6=>24,_=>40};
        Environment=index switch{3=>71,4=>87,5=>38,6=>83,_=>100};
        Rotation=index switch{3=>58,4=>112,5=>231,6=>280,_=>0};
        Smart=index==7;Aurora=index==6;
        Map="";
    }
    internal int LightingIndex(){
        if(Smart)return 7;
        if(Aurora)return 6;
        if(Map.Length!=0)return -1;
        for(int i=0;i<6;i++){
            var l=styles[i];
            if(l.Ambient==Ambient&&l.Rotation==Rotation&&l.Environment==Environment&&l.Lights.SequenceEqual(Lights))return i;
        }
        return -1;
    }
    static readonly Look[] styles=Enumerable.Range(0,6).Select(i=>{var l=new Look();l.UseLighting(i);return l;}).ToArray();

    internal static bool ValidHex(string? color)=>color is {Length:7} && color[0]=='#' && color[1..].All(Uri.IsHexDigit);
    internal static bool Digest(string? hash)=>hash is {Length:64} && hash.All(Uri.IsHexDigit);
    internal static bool Valid(Look? l)
    {
        if(l==null || !l.ValidParts() || l.Shell is <0 or >9 || l.Ears is <0 or >9 || l.Visor is <0 or >2 ||
           l.Map!="" && !Digest(l.Map) || l.Smart&&l.Aurora || l.Lights is not {Length:3})return false;
        if(!new[]{l.BodyColor,l.EarColor,l.EarLightColor,l.GlassColor,l.EyeColor,l.EyeGradient,l.RingColor}.All(ValidHex))return false;
        static bool Range(double v,double lo,double hi)=>v>=lo&&v<=hi;
        if(!l.Lights.All(x=>x!=null&&Range(x.Az,0,360)&&Range(x.El,-90,90)&&Range(x.Power,0,200)&&
            Range(x.Soft,0,100)&&Range(x.Kelvin,2000,12000)&&ValidHex(x.Tint)))return false;
        return new[]{l.Roughness,l.Metal,l.Transparency,l.Coat,l.Pearl,l.Transmission,l.RingSpeed,l.RingPulse,l.ShellTransmission,
                    l.ShellDispersion,l.EarDispersion,l.EarRoughness,l.Reflection,l.Dispersion,l.Frost,l.Clarity,l.ShadePower,l.ShadeSoft}.All(x=>Range(x,0,100))
            && new[]{l.EarGlow,l.EyeGlow,l.EyePower,l.RingPower,l.Ambient,l.Environment,l.Shine,l.Bloom}.All(x=>Range(x,0,200))
            && new[]{l.ShellIor,l.EarIor,l.Ior}.All(x=>Range(x,1,2.4))
            && Range(l.HaloRadius,20,200)&&Range(l.ShadeSize,20,200)&&Range(l.Rotation,0,360)
            && Range(l.ShellDepth,.5,8)&&Range(l.EarDepth,.5,5)&&Range(l.Thickness,.5,6);
    }
}
