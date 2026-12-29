#nullable enable
using System;
using System.Linq;

namespace MiuStudio;

public sealed record Lamp(double Az=315,double El=35,double Power=80,double Kelvin=5200,double Soft=65,bool Enabled=true)
{
    public bool UseTint {get;set;}
    public string Tint {get;set;}="#FDF6EC";
    public double Az {get;set;} = Az;
    public double El {get;set;} = El;
    public double Power {get;set;} = Power;
    public double Kelvin {get;set;} = Kelvin;
    public double Soft {get;set;} = Soft;
    public bool Enabled {get;set;} = Enabled;
}

public sealed partial class Look
{
    public int Shell {get;set;}
    public int Ears {get;set;}
    public int Visor {get;set;}
    public string BodyColor {get;set;}="#FAFAFF";
    public string EarColor {get;set;}="#F8F7FF";
    public string GlassColor {get;set;}="#09152E";
    public string EyeColor {get;set;}="#16CDFF";
    public string RingColor {get;set;}="#54DFFF";
    public string EarLightColor {get;set;}="#35AEFF";
    public string EyeGradient {get;set;}="#CBFAFF";
    public double Metal {get;set;}
    public double Transparency {get;set;}
    public double HaloRadius {get;set;}=100;
    public double RingPulse {get;set;}=17;
    public double ShadePower {get;set;}=80;
    public double ShadeSoft {get;set;}=60;
    public double ShadeSize {get;set;}=100;
    public double Bloom {get;set;}=100;
    public double Shine {get;set;}=100;
    public bool UseReflection {get;set;}=true;
    public bool UseBloom {get;set;}=true;
    public bool Smart {get;set;}
    public bool Aurora {get;set;}
    public string Map {get;set;}="";
    public double Roughness {get;set;}=23;
    public double Coat {get;set;}=65;
    public double Pearl {get;set;}=52;
    public double Transmission {get;set;}=38;
    public double EarGlow {get;set;}=90;
    public double EyeGlow {get;set;}=90;
    public double EyePower {get;set;}=100;
    public double RingPower {get;set;}=95;
    public double RingSpeed {get;set;}=65;
    public double Ambient {get;set;}=40;
    public double Rotation {get;set;}
    public double Environment {get;set;}=100;
    public double ShellDepth {get;set;}=4.6;
    public double ShellIor {get;set;}=1.62;
    public double EarDepth {get;set;}=2.8;
    public double EarIor {get;set;}=1.62;
    public double ShellTransmission {get;set;}=95;
    public double ShellDispersion {get;set;}=48;
    public double EarDispersion {get;set;}=48;
    public double EarRoughness {get;set;}=7;
    public double Thickness {get;set;}=2.4;
    public double Ior {get;set;}=1.52;
    public double Reflection {get;set;}=65;
    public double Dispersion {get;set;}=12;
    public double Frost {get;set;}=8;
    public double Clarity {get;set;}=35;
    public Lamp[] Lights {get;set;}=[new(),new(48,24,52,8500,72),new(125,-21,105,9500,50)];
    public Look Copy()
    {
        var copy=(Look)MemberwiseClone();
        copy.Lights=Lights.Select(l=>l with {}).ToArray();
        return copy;
    }

    public static Look Preset(int index)
    {
        var look=new Look();
        if(index==1 || index==3)
        {
            look.Ears=look.Visor=1;
            look.Transmission=88; look.Ior=1.62; look.Thickness=4.5;
            look.Dispersion=48; look.Reflection=78; look.Frost=4; look.Clarity=78;
            if(index==1){
                look.Shell=1; look.Transparency=92;look.Roughness=7; look.Coat=90;
                look.Lights=[new(303,33,96,6800,28),new(36,54,78,7600,40),new(110,-24,118,9700,30)];
            }
        }
        if(index==2 || index==3)
        {
            look.Lights=[new(278,32,130,2650,68),new(45,36,54,10000,68),new(110,-7,134,12000,40)];
            look.Ambient=25;
            if(index==2){
                look.Shell=look.Visor=look.Ears=2;
                look.Frost=17; look.Roughness=32; look.EarGlow=72;
            }
        }
        return look;
    }
}