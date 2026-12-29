using System;
using System.Windows;
using MiuStudio;
using static System.Math;

namespace Miu;

// Short-lived, per-actor activity. No storage, chat, network or shared playback clock.
internal sealed class LocalResponse
{
    readonly MiuStudio.Motion movement;
    readonly Random random;
    double energy,spin,release,fastDrag,observeAt=4.5,observeUntil,attention;
    int variation;
    bool wasDragging;
    Pose layer;
    internal double Energy=>energy;
    internal double Dizzy=>spin;
    internal LocalResponse(int seed=9003){
        random=new Random(seed);movement=new MiuStudio.Motion(seed);
    }
    internal void Tap(int count,bool wake){
        if(wake)return;
        energy=Min(1,energy+.25);
        movement.Click();
        if(count is 2 or 4)movement.Spin();
    }
    internal void Update(string state,double age,double dt,double speed,bool drag,double pull,double vertical,double x,double y,bool animate)
    {
        energy*=Exp(-dt/5.8);spin*=Exp(-dt/1.04);fastDrag*=Exp(-dt/.20);release+=dt;
        bool task=state is "Thinking" or "Listening" or "Speaking" or "Searching" or "Working" or "Seeing" or "Failed" or "Success";
        if(drag)fastDrag=Max(fastDrag,Min(1,Abs(pull)*3.9+Abs(vertical)*4.8));
        if(wasDragging&&!drag){spin=fastDrag;release=0;}
        wasDragging=drag;
        if(task)spin*=Exp(-dt/.08);
        if(!animate)energy=spin=fastDrag=0;
        double t=movement.Time;
        if(t>=observeAt){
            variation=random.Next(6);
            observeUntil=t+1.7+random.NextDouble()*1.2;
            observeAt=observeUntil+4.2+random.NextDouble()*7.8;
        }
        bool idle=state=="Idle"&&!drag&&Abs(x)+Abs(y)<.15;
        attention+=(idle&&t<observeUntil?1-attention:-attention)*(1-Exp(-dt*4.2));
        if(idle){
            x+=attention*(variation==0?.78:variation==1?-.76:0);
            y+=attention*(variation is 0 or 1?.36:variation==2?-.44:0);
        }
        movement.Cursor=new Point(x,y);
        movement.Drag=drag?new Vector(pull*.46,vertical*.46):default;
        double elapsed=dt*speed;
        int expression=state=="Sleep"?2:0;
        if(elapsed>.075){movement.Tick(.075,expression,!animate);elapsed-=.075;}
        layer=movement.Tick(elapsed,expression,!animate);
    }
    internal void Blend(ref Pose p,string state,double age,double physics){
        double t=layer.Time;
        double fatigue=state=="Idle"?Clamp((age-48)/112,0,1):0;
        double yawn=variation==3?attention:0,stretch=variation==4?attention:0,curious=variation==5?attention:0;
        double residual=spin*sinDecay(release);
        p.X+=physics*layer.X;
        p.Y+=physics*(layer.Y-.034*Sin(t*1.88)-.005*layer.Breath)*.66+.011*stretch;
        p.Roll+=physics*(layer.Roll*.46+.14*residual)+.13*curious;
        p.Yaw+=layer.Yaw+physics*.05*residual;
        p.Pitch+=.43*layer.Pitch-.072*yawn;
        p.Stretch+=physics*layer.Stretch*.83+.042*stretch;
        p.EarL+=physics*layer.EarL*.82+.076*fatigue;
        p.EarR+=physics*layer.EarR*.77+.066*fatigue;
        p.GazeX=Clamp(.70*layer.GazeX+.30*p.GazeX+.41*residual,-1,1);
        p.GazeY=Clamp(.70*layer.GazeY+.30*p.GazeY+.19*spin*Cos(release*8),-1,1);
        double lids=Max(layer.Blink,.78*yawn+.16*fatigue);
        p.Blink=Max(p.Blink,Min(.998,lids));
        p.Smile=Max(p.Smile,layer.Smile);
        p.Think=Max(p.Think,Max(layer.Think,spin));
        p.Scowl+=(-.66-p.Scowl)*spin;
        p.Blush+=.25*energy;
        p.Breath=layer.Breath;
        if(state=="WakeUp"){
            p.Stretch+=.08*Sin(Min(1,age/1.27)*PI);
            p.Smile=Max(p.Smile,.92*Max(0,Sin(Clamp((age-.4)/1.34,0,1)*PI)));
        }
        if(state is "Thinking" or "Searching")p.Scanning=Max(p.Scanning,p.Think*.57);
        if(state=="Failed"&&age>2.6)p.Sad*=Max(.25,Exp(-(age-2.6)));
        static double sinDecay(double s)=>Sin(s*11)*Exp(-s*1.4);
    }
}
