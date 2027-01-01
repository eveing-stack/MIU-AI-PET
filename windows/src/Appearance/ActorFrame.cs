#nullable enable
using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using static System.Math;

namespace MiuStudio;

internal sealed record RenderPlan(int Quality=4,int Samples=8,bool Temporal=false,int Shadows=2,int Reflections=2,
    int Refraction=2,int Glow=2,int Particles=2,double Scale=1,double Physics=1,bool Reduce=false,bool Enabled=true)
{
    internal static readonly RenderPlan Cinema=new();
    internal static RenderPlan At(int level)=>level switch{
        0=>new(0,1,false,1,0,0,1,1,.75),
        1=>new(1,2,false,1,1,1,1,1,.9),
        2=>new(2,4,false,2,1,1,2,2),
        3=>new(3,4,false,2,2,2,2,2),
        _=>Cinema
    };
}
internal sealed class ActorFrame
{
    internal delegate int SetLighting(IntPtr device,byte[] data,int size);
    internal static readonly string BuiltIn=Path.Combine(AppContext.BaseDirectory,"assets","appearance","Studio.ibl");
    static byte[]? studio;
    internal readonly float[] Values=new float[184];
    internal LookBook? Book;
    internal byte[]? Temp;
    internal RenderPlan Plan=RenderPlan.Cinema;
    internal int Solo=-1;
    internal bool Reduced,Dark;
    internal double Jitter,OffsetY;
    internal double? FixedHour {get;set;}
    string? lastMap;
    internal string?[]? LightSlots;
    int nextSlot;
    byte[]? lastTemp;
    double adaptive=-1;
    int phase;
    Look? previous;
    Pose last;
    readonly float[] previousData=new float[184];
    void Light(IntPtr device,string map,SetLighting load)
    {
        if(lastMap==map&&lastTemp==Temp)return;
        if(LightSlots!=null&&Temp==null){
            int index=Array.IndexOf(LightSlots,map);
            if(index>=0&&Optics.OpticsMapSlot(device,index,0)==1){
                lastMap=map;lastTemp=null;previous=null;return;
            }
        }
        var texture=Temp;
        if(texture==null&&map!="")texture=Book?.ReadLighting(map);
        texture??=studio??=File.ReadAllBytes(BuiltIn);
        if(texture.Length!=LookBook.TextureBytes||load(device,texture,texture.Length)==0)throw new InvalidOperationException("D3D11 environment unavailable");
        if(LightSlots!=null&&Temp==null&&Optics.OpticsMapSlot(device,nextSlot,1)==1){
            LightSlots[nextSlot]=map;
            nextSlot=(nextSlot+1)%LightSlots.Length;
        }
        lastMap=map;lastTemp=Temp;previous=null;
    }
    void Put(int n,double a,double b,double c,double d)
    {
        int p=n*4;
        Values[p]=(float)a; Values[p+1]=(float)b; Values[p+2]=(float)c; Values[p+3]=(float)d;
    }
    void Color(int n,string hex,double alpha)
    {
        var rgb=int.Parse(hex.AsSpan(1),NumberStyles.HexNumber,CultureInfo.InvariantCulture);
        Put(n,(rgb>>16)/255.0,((rgb>>8)&255)/255.0,(rgb&255)/255.0,alpha);
    }
    internal static double SmartFactor(double hour,bool dark)
    {
        var daylight=.5+.5*Cos((hour-13)*PI/12);
        return (.42+.63*daylight)*(dark?.78:1);
    }
    internal void Pack(IntPtr device,SetLighting set,int w,int h,Look l,Pose m,int bg,double zoom,int samples,
                       bool director=false,double night=0,double facePower=1,double boot=1)
    {
        Light(device,l.Map,set);
        var plan=Plan;
        double now=m.Time;
        if(Reduced||plan.Reduce){now=0;m.Breath=0;}
        double smart=1;
        if(l.Smart&&!director){
            double target=SmartFactor(FixedHour??DateTime.Now.TimeOfDay.TotalHours,Dark);
            if(adaptive<0||Reduced||plan.Reduce)adaptive=target;
            else adaptive+=(target-adaptive)*(1-Exp(-Clamp(m.Time-last.Time,0,.1)*1.6));
            smart=adaptive;
        }
        double flow=l.Aurora&&!director?now:0;
        double shine=l.UseReflection&&plan.Reflections>0?l.Shine*.01:0;
        double glow=l.UseBloom&&plan.Glow>0?l.Bloom*.01:0;
        double scale=director?1.0:smart;
        // Clothing already adds clearance in framing091. The standalone headset spans both edges.
        if(!director&&l.Cape==0&&l.Garment==0&&l.Neck==0){
            double edge=l.Hat==3&&l.EarStyle<=2?.15:0;
            zoom*=1-Max(edge,m.Padding);
        }
        Put(0,w,h,now,zoom);
        Put(1,m.Yaw,m.Pitch,m.Roll,m.Stretch);
        Put(2,m.X,m.Y,m.EarL,m.EarR);
        Put(3,m.Blink,m.Expression,m.GazeX,m.GazeY);
        Put(4,l.Shell,l.Ears,l.Visor,bg);
        Color(5,l.BodyColor,l.Pearl*.01);
        Color(6,l.EarColor,l.Transmission*.01);
        Color(7,l.GlassColor,l.Clarity*.01);
        Color(8,l.EyeColor,l.EyePower*.01);
        Color(9,l.RingColor,l.RingPower*.01);
        Put(10,l.Roughness*.01,l.Coat*.01,l.EarGlow*.01*(.17+.83*boot)*(1-.28*m.Sleep),director?.38-.18*night:l.Ambient*.01*smart);
        Put(11,l.Thickness,l.Ior,l.Dispersion*.01,l.Frost*.01);
        Put(12,l.Reflection*.01*shine,l.EyeGlow*.01*glow,l.RingSpeed*.01,samples);
        for(int i=0;i<3;i++){
            var light=director?sceneLights[i]:l.Lights[i];
            double az=light.Az+Sin(flow*.33)*23*(i==0?1:-1);
            double a=az*PI/180,e=light.El*PI/180;
            double power=(Solo<0?light.Enabled:Solo==i)?light.Power*.01:0;
            if(director)power*=i==0?1.13-.49*night:.91+.22*night;
            Put(13+2*i,Sin(a)*Cos(e),Sin(e),Cos(a)*Cos(e),power*scale);
            if(light.UseTint)Color(14+2*i,light.Tint,light.Soft*.01);
            else{
                double t=(light.Kelvin+(director?1800*night:l.Smart?(1-smart)*1770:0)-6500)/4500;
                Put(14+2*i,Clamp(1-.62*t,.25,1),Clamp(1-.39*Abs(t),.4,1),Clamp(1+.91*t,.11,1),light.Soft*.01);
            }
        }
        Values[78]=(float)OffsetY;
        Put(20,m.Smile,m.Sleep,m.Think,m.Heart);
        bool taa=plan.Temporal&&!director&&bg!=-2&&Jitter==0;
        Put(21,m.Breath,l.Rotation*PI/180+flow*.11,director?1-.37*night:l.Environment*.01*smart,taa?1+(phase++&3):Jitter);
        Put(22,l.ShellDepth,l.ShellIor,l.EarDepth,l.EarIor);
        Put(23,l.ShellTransmission*.01,l.ShellDispersion*.01,l.EarDispersion*.01,l.EarRoughness*.01);
        Color(24,l.EarLightColor,glow);
        Color(25,l.EyeGradient,l.HaloRadius*.01);
        Put(26,l.Metal*.01,l.Transparency*.01,l.RingPulse*.01,shine);
        Put(27,l.ShadePower*.01,l.ShadeSoft*.01,l.ShadeSize*.01,plan.Quality);
        Put(28,m.Wide,m.Wink,m.Scowl,Clamp(m.Blush+.23,0,1));
        Put(29,m.Voice,m.Joy,m.Stars,m.Scanning);
        Put(30,m.Listening,m.Sad,m.Surprise,m.Greeting);
        Put(31,plan.Shadows,plan.Reflections,plan.Refraction,plan.Particles);
        Put(32,plan.Glow,facePower,boot,flow);
        Put(33,l.EyeStyle,l.EarStyle,l.DotSpacing*.01,l.DotSize*.01);
        Put(34,l.EarLength*.01,l.EarSpread*.01,l.EarPitch*.01,l.EarSpring*.01);
        Put(35,l.EyeGlow*.01,l.EyeMood,m.Check,Reduced||plan.Reduce?0:plan.Physics);
        Put(36,0,l.Glasses,l.Cape,l.Garment);
        Put(37,l.Hat,l.Neck,0,0);
        Put(38,l.Cord?1:0,l.CapeStyle,l.GarmentStyle,91);
        Color(39,l.FrameColor,m.PhysicsTime>0||m.Period>0?m.PhysicsTime:now);
        Color(40,l.CapeColor,m.Period);
        Color(41,l.GarmentColor,l.EyeSize*.01);
        Color(42,l.HatColor,l.EyeSpacing*.01);
        Color(43,l.TrimColor,1);
        Put(44,m.TipL.X,m.TipR.X,m.TipL.Y,m.TipR.Y);
        Put(45,m.TravelX,m.TravelY,0,0);
        if(taa){
            // On a frozen pose there is no subpixel movement to reconstruct. Keep one stable sample grid.
            bool frozen=Values.AsSpan(0,16).SequenceEqual(previousData.AsSpan(0,16))
                &&Values.AsSpan(80,7).SequenceEqual(previousData.AsSpan(80,7))
                &&Values.AsSpan(112,12).SequenceEqual(previousData.AsSpan(112,12));
            bool canBlend=!frozen&&ReferenceEquals(l,previous)&&Abs(m.Yaw-last.Yaw)+Abs(m.Pitch-last.Pitch)<.024
                &&Abs(m.X-last.X)+Abs(m.Y-last.Y)<.025&&Abs(m.Blink-last.Blink)<.12
                &&Abs(m.Roll-last.Roll)+Abs(m.Stretch-last.Stretch)<.021
                &&Abs(m.GazeX-last.GazeX)+Abs(m.GazeY-last.GazeY)<.18
                &&Values[3]==previousData[3]&&Values[78]==previousData[78]
                &&Values[85]==previousData[85]&&Values[86]==previousData[86]
                &&Values.AsSpan(16,60).SequenceEqual(previousData.AsSpan(16,60))
                &&Values.AsSpan(88,24).SequenceEqual(previousData.AsSpan(88,24))
                &&Values.AsSpan(124,35).SequenceEqual(previousData.AsSpan(124,35))
                &&Values.AsSpan(160,20).SequenceEqual(previousData.AsSpan(160,20));
            Values[79]=canBlend?1:0;
            Array.Copy(Values,previousData,Values.Length);
        }
        if(bg!=-2){last=m;previous=l;}
    }
    static readonly Lamp[] sceneLights=[new(313,41,99,4350,70),new(36,26,60,8200,72),new(121,-11,115,10300,45)];
}
