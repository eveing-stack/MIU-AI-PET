using System;
using System.Windows;
using static System.Math;

namespace MiuStudio;

internal struct Pose
{
    public double Time,Yaw,Pitch,Roll,Stretch,X,Y,EarL,EarR,Blink,Expression,GazeX,GazeY;
    public double Smile,Sleep,Think,Heart,Breath;
    public double Check,PhysicsTime,Period,TravelX,TravelY,Padding;
    public Vector TipL,TipR;
    public double Wide,Wink,Scowl,Blush,Voice,Joy,Stars,Scanning,Listening,Sad,Surprise,Greeting;
    internal static Pose From(float[] p){
        double split=p[26]*.76;
        double curl=p[16]*.67;
        return new Pose{
            Time=p[1],Yaw=p[2],Pitch=p[3],Roll=p[4],Y=p[5],Stretch=p[6]-1,Blink=Clamp(1-p[7],0,1),
            EarL=curl-split,EarR=curl+split,
            Smile=Clamp(p[17]*.79+p[27]*.13,0,1)*(1-p[20])*(1-p[21])*(1-p[10]),
            Wide=p[9],Wink=p[10],Scowl=p[11],Blush=p[12]-.23,Voice=p[13],Think=p[14],Sleep=p[15],
            Joy=p[17],GazeX=p[18],GazeY=p[19],Heart=p[20],Stars=p[21],Scanning=p[22],Listening=p[23],
            Sad=p[24],Surprise=p[25],Greeting=p[27],Breath=Sin(p[1]*2.06)
        };
    }
}

// Displacement is measured in head radii. The ears share the air flow, but have
// slightly different natural frequencies. Keep this state on the moving pet, not the renderer.
internal struct EarInertia
{
    Vector travel,wind,left,right,vl,vr;
    double yaw,pitch;
    int style;
    bool ready;

    internal void Advance(ref Pose pose,double dt,Look look,double physics)
    {
        var position=new Vector(pose.TravelX,pose.TravelY);
        double spring=look.EarSpring*.01;
        if(!ready||style!=look.EarStyle||dt<=0||dt>.25||physics<=0||spring<=0){
            this=new EarInertia{ready=physics>0&&spring>0,travel=position,yaw=pose.Yaw,pitch=pose.Pitch,style=look.EarStyle};
            return;
        }
        double length=look.EarLength*.01;
        var flow=(position-travel)*(.105/dt);
        if(flow.LengthSquared>1.69)flow*=1.3/flow.Length;
        double spin=Clamp((pose.Yaw-yaw)/dt,-8,8),nod=Clamp((pose.Pitch-pitch)/dt,-6,6);
        travel=position;yaw=pose.Yaw;pitch=pose.Pitch;
        double gain=style switch{1=>.104,2=>.157,3=>.346,4=>.262,5=>.086,_=>.213};
        double frequency=(style==3?14.8:style==5?30:21)*(1.27-.4*spring)/Sqrt(length);
        double damping=style==5?.68:.65-.33*spring;
        double range=gain*Sqrt(length)*Min(1.2,spring*1.28)*Min(1.15,physics);
        int steps=(int)Ceiling(dt*240);
        double h=dt/steps,sn=Sin(yaw),cs=Cos(yaw);
        for(int i=0;i<steps;i++){
            Vector impulse=(flow-wind)*(1-Exp(-h*36));
            wind+=impulse;
            Vector force=wind+impulse*(.056/h);
            double x=-cs*force.X+.026*spin;
            double y=.61*force.Y;
            double depth=-sn*force.X*.65+.36*force.Y+.061*nod;
            void Move(ref Vector bend,ref Vector velocity,double side,double w){
                var target=new Vector(side*x+y,depth+.034*spin*side);
                velocity+=((target-bend)*(w*w)-velocity*(2*damping*w))*h;
                bend+=velocity*h;
            }
            Move(ref left,ref vl,-1,frequency);
            Move(ref right,ref vr,1,frequency*.928);
        }
        pose.TipL=new Vector(Tanh(left.X)*range,Tanh(left.Y)*range*.69);
        pose.TipR=new Vector(Tanh(right.X)*range,Tanh(right.Y)*range*.69);
    }
}

internal sealed class Motion
{
    EarInertia ears;
    struct Spring
    {
        public double X,V;
        public void Step(double target,double omega,double damping,double dt)
        {
            V+=((target-X)*omega*omega-2*damping*omega*V)*dt;
            X+=V*dt;
        }
    }
    Spring x,y,tilt,squash,earL,earR,gazeX,gazeY,headX,headY,blink,smile,sleep,think,heart;
    public double Yaw,Pitch;
    public Point Cursor;
    public Vector Drag;
    Vector travel;
    public void Pull(Vector offset)
    {
        travel+=offset-Drag;
        Drag=offset;
    }
    public double Time;

    readonly Random rng;
    double blinkAt=2.1,lidsUntil,clickAt=-10,reactionUntil,impulse,bank,flickAt=1.48,flick,turn,turnSpeed,turnTarget;
    int clicks;
    bool dragging;
    public Motion(int seed=9003) => rng=new Random(seed);

    public void Blink()
    {
        lidsUntil=Time+.073+.026*rng.NextDouble();
        blinkAt=Time+2.85+2.3*rng.NextDouble();
    }
    public void Bounce() => impulse=Min(8,impulse+4.8);
    public void Click()
    {
        clicks=Time-clickAt>.65?1:Min(5,clicks+1);
        clickAt=Time;
        reactionUntil=Time+.19+.11*rng.NextDouble();
        double lift=clicks switch {1=>4.3,2=>5.65,3=>6.25,4=>4.85,_=>3.4};
        impulse=Min(8,impulse+lift*(.91+.18*rng.NextDouble()));
        bank=(clicks%2==1?1:-1)*(.055+.065*rng.NextDouble());
        if(clicks is 1 or 3 or 5) Blink();
    }
    public void Spin()
    {
        turnTarget=(Floor((turn+.08)/(2*PI))+1)*2*PI;
        if(Time-clickAt>.05) Bounce();
    }
    public void Reset()
    {
        Yaw=Pitch=turn=turnSpeed=turnTarget=0;
        Drag=default;
    }

    public Pose Tick(double dt,int expression,bool reduced,Look? look=null,double physics=1)
    {
        double dx=Clamp(Drag.X,-.56,.56),dy=Clamp(Drag.Y,-.37,.37);
        if(reduced)
        {
            ears=default;
            x=new(){X=dx};y=new(){X=dy};
            tilt=squash=earL=earR=gazeX=gazeY=headX=headY=blink=default;
            impulse=bank=turn=turnTarget=turnSpeed=reactionUntil=lidsUntil=flick=0;
            smile=new(){X=expression==1?1:0};sleep=new(){X=expression==2?1:0};
            think=new(){X=expression==3?1:0};heart=new(){X=expression==4?1:0};
            return new Pose {X=dx,Y=dy,Yaw=Yaw,Pitch=Pitch,Expression=expression,
                Smile=smile.X,Sleep=sleep.X,Think=think.X,Heart=heart.X};
        }

        // A new drag brakes the spin toward the nearer forward orientation, preserving momentum.
        bool held=dx!=0 || dy!=0;
        if(held && !dragging) turnTarget=Round((turn+.08*turnSpeed)/(2*PI))*2*PI;
        dragging=held;
        // Subdivide by elapsed seconds. Include the fractional tail even at non-integral refresh rates.
        int steps=(int)Ceiling(Clamp(dt,0,.075)*720-1e-9);
        double h=steps>0?Min(dt,.075)/steps:0;
        for(int i=0;i<steps;i++)
        {
            Time+=h;
            if(Time>=blinkAt) Blink();
            if(Time>=flickAt)
            {
                flick=(rng.Next(2)==0?1:-1)*(.08+.06*rng.NextDouble());
                flickAt=Time+2.25+3.25*rng.NextDouble();
            }
            double reaction=expression==0 && !dragging?Clamp((reactionUntil-Time)/h+1,0,1):0;
            double joy=reaction*(clicks switch {1=>.28,2=>.58,3=>.92,4=>.62,_=>.16});
            double curious=reaction*(clicks switch {4=>.16,5=>.61,_=>0});
            smile.Step(expression==1?1:joy,24,1,h);
            sleep.Step(expression==2?1:0,24,1,h);
            think.Step(expression==3?1:curious,24,1,h);
            heart.Step(expression==4?1:0,24,1,h);
            blink.Step(Clamp((lidsUntil-Time)/h+1,0,1),68,1,h);

            // The head follows the already moving eyes. Ear response includes angular velocity.
            gazeX.Step(Clamp(Cursor.X,-1,1)*(1-sleep.X),41,.9,h);
            gazeY.Step(Clamp(Cursor.Y,-1,1)*(1-sleep.X),38,.92,h);
            headX.Step(gazeX.X,14,.82,h);
            headY.Step(gazeY.X,13,.84,h);
            turnSpeed+=(Clamp((turnTarget-turn)*8,-7.6,7.6)-turnSpeed)*(17*h);
            turn+=turnSpeed*h;

            // Spread the tap impulse over several frames instead of replacing the current velocity.
            double push=impulse*(1-Exp(-h/.024));
            impulse-=push;
            y.V+=push;
            x.Step(dx,24,.66,h);
            y.Step(dy,24,.62,h);
            tilt.Step(Clamp(x.V*.051+bank-.045*headX.X,-.335,.335),21,.68,h);
            squash.Step(Clamp((Abs(y.V)-Abs(x.V))*.017-impulse*.014,-.106,.09),24,.64,h);
            double lag=.55*tilt.X+.012*tilt.V+.013*headX.V+.012*turnSpeed;
            double drop=.083*sleep.X-.04*smile.X-.034*y.V;
            earL.Step(Clamp(drop+lag+Max(0,flick),-.246,.246),16,.45,h);
            earR.Step(Clamp(drop-lag+Max(0,-flick),-.246,.246),13.4,.475,h);
            bank*=Exp(-h/.135);
            flick*=Exp(-h/.090);
        }
        double phase=Time*2.06+.19*Sin(Time*.73);
        double breath=Sin(phase+.145*Sin(phase));
        var pose=new Pose {
            Time=Time, TravelX=travel.X, TravelY=travel.Y, X=x.X, Y=y.X+.034*Sin(Time*1.88)+.005*breath,
            Roll=tilt.X+.014*Sin(1.18*Time), Stretch=squash.X+.012*breath,
            EarL=earL.X+.016*breath, EarR=earR.X+.014*Sin(phase-.16)+.0022,
            GazeX=gazeX.X,GazeY=gazeY.X,Blink=blink.X,Expression=expression,
            Yaw=Yaw+turn+.157*headX.X+.033*Sin(Time*.96),
            Pitch=Pitch+.103*headY.X+.021*Sin(Time*1.35)-.067*sleep.X,
            Breath=breath,Smile=smile.X,Sleep=sleep.X,Think=think.X,Heart=heart.X
        };
        if(look!=null)ears.Advance(ref pose,dt,look,physics);
        return pose;
    }
}
