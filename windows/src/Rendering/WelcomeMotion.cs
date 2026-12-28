using System;
using static System.Math;

namespace Miu;

// Sample the choreography from media time, independent of display refresh.
internal static class WelcomeMotion {
    internal const double Duration=28;
    internal static double Ease(double t,double a,double b){
        double u=Clamp((t-a)/(b-a),0,1);
        return u*u*u*(10+u*(6*u-15));
    }
    internal static void Sample(float[] p,double t,int w,int h,bool dark,double dockX=0,double dockY=0,double dockSize=0){
        double S(double a,double b)=>Ease(t,a,b);
        double Pulse(double a,double b,double c,double d)=>S(a,b)-S(c,d);
        double Kick(double at,double rate){
            double u=Max(0,t-at)*rate;
            return Sin(2.8*u)*Exp(-1.52*u);
        }
        void V(int i,double v)=>p[i]=(float)v;
        double aspect=(double)w/h,fit=Min(1,aspect/1.49);
        bool narrow=aspect<1.31;
        double reveal=S(.03,2.15),name=Pulse(2.24,3.91,6.1,7.62);
        double conversation=Pulse(7.29,9.38,13.97,15.69);
        double flight=Pulse(5.91,7.32,7.32,9.04);
        double closeup=Pulse(13.71,15.51,15.74,17.36);
        double vista=Pulse(15.81,17.81,18.74,20.39);
        double finale=S(21.47,23.31);
        // A quick lift and a longer, soft approach to the actual portrait.
        double u=dockSize>0?Clamp((t-26)/1.41,0,1):0;
        double land=1-Pow(1-u,4)*(1+4*u);
        double star=Pulse(19.22,19.61,20.12,20.48),hearts=Pulse(20.38,20.75,21.55,21.94);
        double sparkle=Pulse(6.24,6.57,8.61,9.18);
        double pop=Kick(1.12,2.55)+.58*Kick(3.27,2.65)+.65*Kick(10.79,3.51)+.7*Kick(17.11,2.74)+.79*Kick(20.48,3.03);
        double dip=Pulse(2.1,2.56,2.56,3.1)+.6*Pulse(5.79,6.19,6.19,6.71)+.73*Pulse(25.36,25.94,25.94,26.49);
        double az=-.415+.51*reveal-.119*name+.428*flight-.389*conversation+.333*closeup+.544*vista-.094*finale;
        double el=.24-.199*reveal+.144*conversation-.167*closeup-.107*vista+.022*finale;
        double radius=3.22+3.62*name+1.81*conversation-.46*closeup+4.07*vista+2.76*finale;
        double scale=.33+.701*S(1.03,2.48)+(3.58/fit-1.031)*name+.52*flight+.565*conversation
            -.402*closeup+2.983*vista+.261*Pulse(18.75,19.79,19.79,20.81)+1.128*finale;
        double cx=.765*(1-S(.04,1.93))+.29*fit*Sin((t-5.82)*1.86)*flight;
        cx+=Min(aspect,1.72)*((narrow?0:-.396)*conversation+.414*vista+.137*star);
        double cy=-1.388*(1-S(-.34,1.02))+.362*Pulse(.16,1.23,1.23,2.19)+.428*fit*name;
        cy+=.056*flight+.054*conversation+.096*closeup-.353*vista+.177*finale+.012*Sin(t*1.91);
        if(narrow){cy+=.287*conversation;scale+=.449*conversation;}
        double Blend(double a,double b)=>a+land*(b-a);
        double k=1/Blend(1/scale,dockSize);
        double night=Pulse(13.68,16.46,21.28,23.58);
        double daylight=(S(2.21,3.42)-night)*(1-(dark?.92:0)*S(25.86,27.03));

        double idea=Pulse(10.668,11.01,12.07,12.5),listen=Pulse(9.18,9.67,10.62,10.93);
        double hello=Pulse(3.17,3.75,5.78,6.41)+.89*Pulse(23.57,24.18,25.31,25.92);
        double a=(t-6.5)*2.03-2.26;
        double gaze=Sin(a),watch=Pulse(14.18,15.19,19.94,20.37);
        double blink=1-.971*(Pulse(2.09,2.18,2.199,2.33)+Pulse(6.07,6.17,6.19,6.32)
            +Pulse(10.47,10.57,10.59,10.73)+Pulse(13.96,14.067,14.085,14.23)
            +Pulse(18.96,19.08,19.10,19.27)+Pulse(22.12,22.23,22.25,22.4)+Pulse(25.89,26.03,26.05,26.2));
        double wink=Pulse(5.056,5.2,5.57,5.76)+Pulse(24.21,24.38,24.75,24.95);
        double wide=Pulse(.85,1.46,2.59,3.34)+.956*sparkle+.93*listen+.857*idea+watch;
        double tilt=.163*Sin(4.61*(t-3.29))*hello-.173*wink+.245*flight*gaze-.143*hearts-.17*listen;
        tilt+=.231*Sin(3.08*(t-17.07))*vista-.166*star+.106*Kick(24.16,2.38);
        double speech=Pulse(12.44,12.73,13.46,13.79)*(1-.71*Pulse(12.69,12.83,12.85,13.01));
        V(0,h/k);V(1,t);
        V(2,.274*az-.212*conversation+.168*sparkle*gaze+.043*Sin(1.71*t)+.14*watch+.15*vista);
        V(3,.24*el-.135*(1-reveal)+.026*Sin(2.24*t)+.137*idea+.058*Sin(13*t)*speech+.116*pop-.174*dip+.154*watch);
        V(4,tilt+.019*Sin(1.91*t));
        V(5,(.038*Sin(t*2.16)+.009*Sin(t*4.41)+.16*pop-.116*dip)*(1-land)+.059*idea+.031*hearts);
        V(6,1+.01*Sin(2.417*t)+.069*pop-.044*dip);V(7,blink*S(1.117,1.49));V(8,1+.169*hello);
        V(9,wide);V(10,wink);V(11,0);V(12,.246+.64*Max(hello,Max(hearts,speech)));V(13,speech);
        V(14,idea);V(15,0);V(16,-.096*Max(idea,hello)+.11*(1-reveal)+.198*dip-.24*pop);V(17,Max(hello,hearts));
        V(18,Clamp(.394*conversation+.856*sparkle*gaze+listen*(.53*S(9.52,10.31)-.25)-watch*(.66-.292*Cos(t*3.73)),-1,1));
        V(19,.63*idea+sparkle*(.388+.324*Cos(a*1.16))+.28*listen-.31*dip+.68*watch);
        V(20,hearts);V(21,star);V(22,0);V(23,listen);V(24,0);V(25,Max(pop,0));
        V(26,.12*Sin(6.6*t)*hello+.117*wink+.145*Sin(8*t)*sparkle);V(27,hello);
        V(28,w);V(29,h);V(30,t);V(31,night);
        V(32,az*(1-land));V(33,el*(1-land));V(34,1/Blend(1/radius,1.0/42));V(35,k);
        V(36,Blend(cx,dockX));V(37,Blend(cy,dockY)+.053*Sin(PI*land));V(38,daylight);V(39,S(.09,2.26));
        V(40,1.47*gaze);V(41,.644+.181*Cos(a*1.16));V(42,.18+.92*Cos(a));
        V(43,sparkle);V(44,S(1.008,1.281));V(45,dockSize>0?S(26.084,27.32):0);
        V(46,dockSize>0?S(27.159,27.98):S(26.07,27.931));V(47,land);
    }
}