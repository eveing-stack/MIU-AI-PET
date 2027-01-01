namespace Miu {
using System;
using static System.Math;
using MiuStudio;

// A normalized phase drives chat, personal previews and offline export.
internal static class StickerMotion {
    internal const int Version=2;
    internal static double Keyframe(string id)=>id switch{
        "wink"=>.17, "got-it"=>.36, "nope"=>.34, "thanks"=>.39, "please"=>.53, "sorry"=>.47, "high-five"=>.41, "bye"=>.31, "like"=>.43,
        "shy"=>.42, "giggle"=>.56, "rofl"=>.37, "teary"=>.5, "speechless"=>.51, "sweat"=>.34, "puzzled"=>.57, "dizzy"=>.35,
        "idea"=>.39, "loading"=>.31, "rush"=>.44, "stuck"=>.52, "rendering"=>.36, "slacking"=>.47, "off-work"=>.62, "low-battery"=>.58,
        "hug"=>.55, "nuzzle"=>.44, "heart-hands"=>.47, "cheer"=>.32, "cheers"=>.43, "yawn"=>.53, "pet-me"=>.37, "gift-star"=>.52,
        _=>.21
    };
    internal static Pose Portrait(float[] frame,string clip,int size){
        string key=clip switch{
            "speaking" or "listening" or "confused" or "curious" or "seeing" or "searching"=>"idle",
            "relaxed"=>"deep-idle","sad"=>"failed",_=>clip
        };
        var model=Model(frame,key,size,Keyframe(key));
        switch(clip){
            case "speaking":model.Voice=1;break;
            case "listening":model.Listening=model.Wide=1;model.Roll=-.16;break;
            case "confused":model.Scowl=-.64;model.Roll=.155;model.Wide=.64;break;
            case "curious":model.Roll=.18;model.Wide=1;model.GazeY=.5;break;
            case "seeing":model.Scanning=.6;model.Wide=1;model.Pitch=.075;break;
            case "searching":model.Think=1;model.GazeX=-.74;model.Yaw=-.14;break;
            case "sad":model.Roll=0;model.Sad=1;break;
        }
        return model;
    }
    internal static Pose Model(float[] frame,string clip,int size,double phase,double seconds=0){
        Sample(frame,clip,size,phase);
        var model=Pose.From(frame);
        if(clip=="got-it")model.Check=Envelope(phase,.38,.26);
        // Use one margin throughout the clip so a leap does not pump the camera.
        model.Padding=clip switch{
            "rofl" or "high-five" or "off-work"=>.11,
            "nuzzle" or "excited" or "please" or "dizzy"=>.035,_=>0
        };
        model.Period=seconds>0?seconds:Duration(clip);
        model.PhysicsTime=phase*model.Period;
        return model;
    }
    static double Envelope(double u,double at,double width){
        double d=Abs(u-at);return .5+.5*Cos(PI*Min(1,Min(d,1-d)/width));
    }
    internal static double Duration(string id)=>id switch {
        "idle"=>4,"deep-idle" or "sleep"=>6,"thinking" or "coding" or "failed" or "waiting"=>3,
        "success" or "thanks" or "please" or "bye" or "shy" or "sweat" or "puzzled" or "idea" or "stuck" or "off-work" or "cheer" or "cheers"=>2.5,
        "surprised" or "wink" or "got-it" or "high-five" or "like"=>1.5,
        "sorry" or "rofl" or "teary" or "speechless" or "dizzy" or "rendering" or "hug" or "nuzzle" or "heart-hands" or "pet-me" or "gift-star"=>3,
        "slacking" or "low-battery" or "yawn"=>4,_=>2
    };
    internal static void Sample(float[] pose,string mood,int size,double u){
        // u follows the loop, all movements and expressions are resolved in model space.
        double a=u*2*PI,s=Sin(a),c=Cos(a),bob=Sin(2*a);
        double Pulse(double at,double width)=>Envelope(u,at,width);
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
            case "got-it":{
                var nod=Pulse(.36,.18);
                gx=0;gy=.68*Pulse(.14,.12)-.45*nod;wide=Pulse(.18,.16);y=-.23*nod+.07*Pulse(.56,.15);
                ear=.27*Pulse(.43,.18)-.092*Pulse(.63,.18);hello=.67*Pulse(.45,.26);lift=-.038*nod;break;}
            case "nope":{
                var no=Pulse(.48,.46)*Sin(2.5*a-.65);
                x=.41*no;gx=-.91*no;tilt=-.10*no;lid=.86-.6*Pulse(.52,.32);scowl=.56*Pulse(.42,.35);ears=.12*no;break;}
            case "thanks":{
                var bow=Pulse(.39,.3);
                y=-.29*bow;lift=-.072*bow;ear=.17*Pulse(.47,.24);joy=.94*bow;blush=.36+.62*bow;
                gx=0;gy=-.33*bow;love=.85*Pulse(.71,.16);break;}
            case "please":{
                var bounce=Pulse(.29,.16)+Pulse(.57,.18);
                tilt=.15*s;gy=.77;wide=.89;lift=.056*bounce;stretch+=.052*bounce;ear=.13-.21*bounce;
                sad=.46*Pulse(.74,.21);blush=.87;break;}
            case "sorry":{
                var drop=Pulse(.48,.42);
                lift=-.102*drop;gx=.33*bob;gy=-.79*drop;y=-.18*drop;ear=.37*Pulse(.54,.39);
                sad=drop;lid=1-.85*Pulse(.48,.16);tilt=.05*s;blush=.53;break;}
            case "high-five":{
                var slap=Pulse(.41,.13);
                x=.17*slap;y=.09*slap;tilt=-.23*slap;lift=-.035*Pulse(.19,.12)+.109*slap;stretch+=.075*slap-.056*Pulse(.58,.12);
                joy=Pulse(.42,.29);stars=Pulse(.46,.18);ear=-.22*Pulse(.48,.23);break;}
            case "bye":{
                var wave=Sin(3*a)*Pulse(.46,.48);
                tilt=-.14+.13*wave;x=.13*wave;ears=.12*wave;hello=.91;joy=.86;blush=.95;lift=.03*bob;
                wink=.94*Pulse(.74,.14);break;}
            case "like":{
                var up=Pulse(.43,.27);
                tilt=-.214*up;lift=.061*up;wink=up;joy=.56*up;ears=.17*Pulse(.49,.24);hello=up;gx=-.56*up;break;}
            case "shy":{
                var hide=Pulse(.43,.4);
                x=-.25*hide;y=-.12*hide;gx=-.92*hide;gy=-.65*hide;lid=1-.7*hide;blush=.35+.65*hide;
                ears=.14*hide;ear=.26*hide;joy=.82*Pulse(.73,.2);break;}
            case "giggle":{
                var laugh=Pulse(.47,.44)*(.5-.5*Cos(5*a));
                joy=.92;wink=.86*Pulse(.56,.21);tilt=-.162+.046*laugh;lift=.039*laugh;stretch-=.051*laugh;
                blush=.93;ear=-.12*laugh;gx=.5;break;}
            case "rofl":{
                var laugh=Pulse(.47,.46);
                tilt=.61*Sin(2*a)*laugh;stretch+=.065*Sin(5*a)*laugh;lift=.08*Cos(4*a)*laugh;joy=1;ear=-.14*laugh;
                blush=.98;hello=Pulse(.39,.24);break;}
            case "teary":{
                var cry=Pulse(.5,.44);
                sad=.66+.34*cry;wide=1;gy=.52*cry;ear=.31*cry;tilt=-.14*cry+.023*Sin(7*a);
                lift=-.054*cry;blush=.74;time=1.36+.64*s;break;}
            case "speechless":{
                var stare=Min(1,1.8*Pulse(.5,.44));
                lid=1-.82*stare;gx=-.8*stare;gy=.28;ear=.25*Pulse(.61,.34);tilt=.08*stare;
                lift=-.051*stare;blush=.12;break;}
            case "sweat":{
                var flinch=Pulse(.34,.21);
                gx=.85*flinch;gy=.6*flinch;x=.16*flinch;tilt=-.18*flinch;ears=.18*flinch;
                wink=.66*flinch;blush=.95;sad=.76*Pulse(.49,.28);time=1+1.17*s;break;}
            case "puzzled":{
                var ask=Pulse(.25,.2)-Pulse(.58,.25);
                x=.094*ask;tilt=.248*ask;gx=.81*ask;gy=.53;ears=-.18*ask;think=1;wide=.85;scowl=-.81*ask;break;}
            case "dizzy":{
                var spin=Pulse(.42,.4);
                var turn=2*a-.3;
                tilt=.28*spin*Sin(turn)-.1*Pulse(.73,.18);x=.16*spin*Cos(turn);ear=.17*spin;ears=.13*spin*Sin(turn);
                gx=.97*spin*Sin(2*turn);gy=.95*spin*Cos(2*turn);lid=1-.62*Pulse(.72,.2);wow=.6*spin;break;}
            case "idea":{
                var spark=Pulse(.39,.19);
                think=Pulse(.15,.14);gx=.54*think;gy=.71*think+.29*spark;lift=.093*spark-.04*Pulse(.22,.14);
                stars=Min(1,1.58*Pulse(.45,.31));stretch+=.05*spark;ear=-.22*Pulse(.44,.17);joy=Pulse(.73,.25);break;}
            case "loading":
                gx=.85*Sin(2*a);gy=.71*Cos(2*a);ears=.14*bob;tilt=.078*s;think=.87;scan=.64*Pulse(.63,.23);wide=.52;break;
            case "rush":{
                var dash=Pulse(.5,.47);
                x=.18*dash;gy=-.35;gx=.72*dash;tilt=-.21*dash;scowl=.87*dash;ear=.22*dash;
                lift=.042*Sin(5*a)*dash;stretch+=.036*Cos(5*a)*dash;scan=dash;time=1+1.85*s;break;}
            case "stuck":{
                var stop=Min(1,1.98*Pulse(.48,.36));
                lift=.052*stop;tilt=.17*stop;ear=-.152*Pulse(.32,.17);wide=stop;gx=.79*stop;gy=.44*stop;
                wow=stop;lid=1-.98*Pulse(.72,.085);stretch-=.068*Pulse(.76,.12);break;}
            case "rendering":
                gx=.87*Sin(3*a);gy=-.18+.29*bob;scan=.85+.15*c;ear=.092*Sin(3*a);ears=.046*bob;
                y=-.13+.037*c;tilt=.045*bob;wide=.84;lift=.022*bob;time=2+1.45*s;break;
            case "slacking":{
                var peek=Pulse(.19,.17)+Pulse(.77,.18);
                x=-.11*c;gx=.88*Sin(2*a);gy=.4*peek;lid=.34+.66*peek;tilt=.185-.11*peek;
                ear=.26-.28*peek;lift=-.044+.056*peek;wink=.8*Pulse(.46,.16);break;}
            case "off-work":{
                var hop=Pulse(.61,.23);
                gx=-.68*Pulse(.15,.12);lid=1-.83*Pulse(.26,.14);joy=hop;stars=.95*hop;
                tilt=-.26*hop;ear=.21*Pulse(.29,.18)-.19*hop;lift=.107*hop-.041*Pulse(.39,.13);hello=hop;break;}
            case "low-battery":{
                var drained=Pulse(.58,.42);
                lid=1-.91*drained;tilt=-.18*drained;ear=.39*drained;lift=-.094*drained;
                sleep=.72*drained;scan=Pulse(.21,.065)+Pulse(.36,.055);stretch-=.047*drained;break;}
            case "hug":{
                var squeeze=Pulse(.54,.42);
                y=-.17*squeeze;stretch+=.054*squeeze;ear=.28*Pulse(.59,.34);blush=.33+.67*squeeze;
                joy=Pulse(.34,.19);love=.95*squeeze;gx=0;gy=-.28*squeeze;tilt=.088*s;break;}
            case "nuzzle":{
                var rub=Pulse(.44,.43);
                x=.26*rub;tilt=.268*rub+.077*Sin(3*a)*rub;lift=.051*Cos(3*a)*rub;
                joy=Min(1,1.42*rub);blush=.97;ears=.148*rub;ear=.14*rub;break;}
            case "heart-hands":{
                var heart=Pulse(.46,.35);
                love=Min(1,1.74*heart);tilt=-.103*heart;ear=-.19*heart;
                lift=.053*heart+.016*Sin(4*a);stretch+=.046*Cos(4*a)*heart;blush=1;hello=.74*heart;break;}
            case "cheer":{
                var pump=Pulse(.32,.15)+Pulse(.65,.15);
                lift=.083*pump;tilt=.152*s;scowl=.79*(1-pump);joy=pump;stretch+=.06*pump-.03;
                ears=-.105*s;ear=-.127*pump;hello=pump;break;}
            case "cheers":{
                var clink=Pulse(.43,.2);
                x=-.23*clink;gx=-.62*clink;tilt=.194*clink;lift=.067*clink;y=.113*Pulse(.65,.23);
                stars=Pulse(.5,.17);blush=.83;joy=Pulse(.72,.22);break;}
            case "yawn":{
                var breath=Pulse(.52,.41);
                lid=1-.93*breath;y=.171*breath;ear=.32*Pulse(.66,.29);stretch+=.07*breath;
                lift=.049*breath-.03*Pulse(.81,.15);sleep=.78*breath;voice=breath;wow=breath;break;}
            case "pet-me":{
                var ask=Pulse(.37,.28)+.57*Pulse(.73,.17);
                y=.19*ask;gy=.92*ask;gx=.46*s;tilt=.184*s;ear=-.19*ask;ears=.09*bob;
                lift=.069*ask;blush=.93;wide=.78*ask;love=Pulse(.74,.16);break;}
            case "gift-star":{
                var gift=Pulse(.52,.27);
                gx=-.81*Pulse(.21,.17)+.76*gift;gy=.83*gift;tilt=.175*gift;
                stars=Min(1,gift*1.35);ear=-.19*Pulse(.56,.23);lift=.073*gift;wink=.96*Pulse(.8,.13);blush=.9;break;}
            default:throw new ArgumentException(mood);
        }
        ReadOnlySpan<double> samples=stackalloc double[]{size,time,x,y,tilt,lift,stretch,lid,smile,wide,wink,scowl,blush,voice,think,sleep,ear,joy,gx,gy,love,stars,scan,listen,sad,wow,ears,hello};
        for(int i=0;i<samples.Length;i++)pose[i]=(float)samples[i];
    }
 }
}
