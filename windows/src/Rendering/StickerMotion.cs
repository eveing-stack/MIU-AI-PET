namespace Miu {
using System;
using static System.Math;

// Phase drives both the in-chat renderer and the packaged compatibility animation.
internal static class StickerMotion {
    internal static double Duration(string id)=>id switch {
        "idle"=>4,"deep-idle" or "sleep"=>6,"thinking" or "coding" or "failed" or "waiting"=>3,
        "success"=>2.5,"surprised" or "wink"=>1.5,_=>2
    };
    internal static void Sample(float[] pose,string mood,int size,double u){
        // u follows the loop, all movements and expressions are resolved in model space.
        double a=u*2*PI,s=Sin(a),c=Cos(a),bob=Sin(2*a);
        double Pulse(double at,double width){
            double d=Abs(u-at);return .5+.5*Cos(PI*Min(1,Min(d,1-d)/width));
        }
        double time=2+.8*s, x=.06*s, y=.025*c, tilt=.024*c, lift=.018*s, stretch=1+.008*bob;
        double lid=1-.95*Pulse(.71,.042),smile=1,wide=0,wink=0,scowl=0,blush=.28;
        double voice=0,think=0,sleep=0,ear=.035*s,joy=0,gx=.4*s,gy=.25*c;
        double love=0,stars=0,scan=0,listen=0,sad=0,wow=0,ears=.024*bob,hello=0;
        switch(mood){
            case "greeting": tilt=.18*bob;lift=.04*c;blush=.96;hello=1;joy=1;time=1+u*2/1.14;ear=-.065;break;
            case "wink": tilt=-.164+.036*s;wink=.95*(1-Pulse(.68,.25));lid=1;blush=1;hello=.79;ears=.078*c;time=1+u*2/1.14;break;
            case "happy": love=1;lift=.047*c;blush=1;ear=-.12+.055*s;joy=1;stretch=1-.028*c;break;
            case "success": stars=1;hello=1;lift=.056*bob;blush=.73;tilt=-.084*s;joy=1;time=1+u*3/1.14;break;
            case "sleep": sleep=1;smile=0;blush=.17;tilt=.091+.026*s;lift=-.044+.018*bob;y=-.101+.024*bob;ear=.33+.036*s;gx=gy=0;time=.8+u/.234;break;
            case "thinking": think=1;gy=.61;gx=.63*c;wide=.85;x=.13*c;y=.115;tilt=.12+.045*s;time=2+u*PI;break;
            case "excited": stars=.95;joy=1;tilt=.18*s;blush=1;lift=.067*bob;ear=-.109-.07*bob;stretch=1+.041*bob;time=1+u*2/1.14;break;
            case "surprised": wide=1;wow=1;blush=.64;lift=.053*c;y=.095*c;ear=-.09;ears=.063*s;time=1+u/1.14;break;
            case "working": scan=1;gx=.63*bob;wide=.89;gy=-.17;tilt=.022*bob;time=1+u*4*PI/3.5;break;
            case "coding": wide=.73;think=1;scan=.38;gx=.83*Sin(3*a);gy=-.53;y=-.105;tilt=-.13+.043*bob;time=1+u*PI;break;
            case "failed": smile=-.78;sad=1;ear=.28;tilt=.112+.026*c;lift=-.046+.018*bob;gx=-.5;gy=-.34;time=1+u*2/.71;break;
            case "waiting": wide=.67;tilt=-.083*c;gx=.82*c;ear=.095;gy=.41*s;x=.18*c;break;
            case "wake-up": wide=.83;lid=.04+.96*(1-Pulse(.87,.255));lift=.036*c;ear=.14-.18*c;tilt=.16*s;blush=.51;break;
            case "angry": scowl=1;smile=.17;blush=.89;ear=.07+.07*bob;tilt=.04*Sin(5*a);gx=.12*s;lift=.02*c;break;
            case "deep-idle": lid=.42+.33*c;smile=.36;tilt=-.138+.048*c;ear=.2+.032*bob;lift=-.03+.03*bob;break;
            case "idle": blush=.3;break;
            default:throw new ArgumentException(mood);
        }
        ReadOnlySpan<double> samples=stackalloc double[]{size,time,x,y,tilt,lift,stretch,lid,smile,wide,wink,scowl,blush,voice,think,sleep,ear,joy,gx,gy,love,stars,scan,listen,sad,wow,ears,hello};
        for(int i=0;i<samples.Length;i++)pose[i]=(float)samples[i];
    }
 }
}
