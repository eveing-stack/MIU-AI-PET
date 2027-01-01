using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MiuStudio;
using static System.Math;

namespace Miu;

internal sealed class RealtimePet : IDisposable {
    const DllImportSearchPath Local=DllImportSearchPath.AssemblyDirectory|DllImportSearchPath.System32;
    [DllImport(Optics.Dll),DefaultDllImportSearchPaths(Local)] static extern IntPtr CreateStage36();
    [DllImport(Optics.Dll),DefaultDllImportSearchPaths(Local)] static extern int StageLighting(IntPtr device,byte[] texture,int length);
    [DllImport(Optics.Dll),DefaultDllImportSearchPaths(Local)] static extern int RenderStage36(IntPtr device,int width,int height,[In] float[] pose,[In] float[] actor,IntPtr pixels,int stride);
    [DllImport(Optics.Dll),DefaultDllImportSearchPaths(Local)] static extern void ReleasePet(IntPtr device);

    readonly LookBook book;
    readonly static Look pearl=Look.Preset(0);
    readonly float[] pose;
    readonly ActorFrame stageFrame;
    internal readonly LocalResponse life=new();
    IntPtr device;
    Optics optics;
    Task<int> presenting;
    internal bool InFlight=>presenting is {IsCompleted:false};
    Pose current,transitionStart;
    string motionState;
    double transitionLeft;

    // Interrupt even an unfinished sticker from the pose on screen. Ear physics and
    // the desktop travel clock stay continuous across the change of expression.
    void Transition(ref Pose frame,string state,double dt,bool animate){
        const double duration=.14;
        if(state!=motionState){
            transitionStart=current;
            transitionLeft=motionState!=null&&(state.StartsWith("miu-",StringComparison.Ordinal)||motionState.StartsWith("miu-",StringComparison.Ordinal))?duration:0;
            motionState=state;
        }
        if(!animate)transitionLeft=0;
        if(transitionLeft<=0)return;
        transitionLeft=Max(0,transitionLeft-dt);
        double t=transitionLeft/duration,weight=t*t*(3-2*t);
        void Mix(ref double value,double from)=>value+=(from-value)*weight;
        var a=transitionStart;
        Mix(ref frame.Yaw,a.Yaw);Mix(ref frame.Pitch,a.Pitch);Mix(ref frame.Roll,a.Roll);
        Mix(ref frame.Stretch,a.Stretch);Mix(ref frame.X,a.X);Mix(ref frame.Y,a.Y);
        Mix(ref frame.EarL,a.EarL);Mix(ref frame.EarR,a.EarR);Mix(ref frame.Blink,a.Blink);
        Mix(ref frame.GazeX,a.GazeX);Mix(ref frame.GazeY,a.GazeY);Mix(ref frame.Smile,a.Smile);
        Mix(ref frame.Sleep,a.Sleep);Mix(ref frame.Think,a.Think);Mix(ref frame.Heart,a.Heart);
        Mix(ref frame.Breath,a.Breath);Mix(ref frame.Check,a.Check);Mix(ref frame.Padding,a.Padding);
        Mix(ref frame.Wide,a.Wide);Mix(ref frame.Wink,a.Wink);Mix(ref frame.Scowl,a.Scowl);
        Mix(ref frame.Blush,a.Blush);Mix(ref frame.Voice,a.Voice);Mix(ref frame.Joy,a.Joy);
        Mix(ref frame.Stars,a.Stars);Mix(ref frame.Scanning,a.Scanning);Mix(ref frame.Listening,a.Listening);
        Mix(ref frame.Sad,a.Sad);Mix(ref frame.Surprise,a.Surprise);Mix(ref frame.Greeting,a.Greeting);
    }
    EarInertia ears;
    WriteableBitmap buffer,spare;
    bool useBitmap;
    int sharedSize,misses;
    double time,clothTime,angle,velocity,lastX,lastY,release=10,earBend,earRate,lift,liftRate,swing,swingRate;
    bool held;
    static readonly double[] blinks={2.8,6.6,6.94,10.4,14.3,17.65};
    internal bool Ready=>optics?.Ready==true||device!=IntPtr.Zero;
    internal bool Presented{get;private set;}
    internal BitmapSource Frame=>Presented?buffer:null;
    internal bool Composited=>sharedSize>0;
    internal int Resolution=>Composited?sharedSize:Frame?.PixelWidth??0;
    internal double VideoMB=>optics?.VideoMB??-1;
    internal double Pressure=>optics?.Pressure??-1;
    internal RenderPlan Plan=>book?.Plan??RenderPlan.Cinema;
    internal Look Look=>book?.Applied??pearl;
    internal Pose Current=>current;
    internal RealtimePet(bool stage=false,LookBook library=null){
        book=library;
        pose=new float[stage?36:28];
        pose[6]=pose[7]=pose[8]=1;
        if(!Plan.Enabled)return;
        try{
            if(stage){device=CreateStage36();stageFrame=new ActorFrame{Book=book};}
            else {optics=Optics.TryOpen();if(optics!=null)optics.Uniform.Book=book;}
        }catch(Exception ex)when(Optics.DeviceError(ex)){Dispose();}
    }
    public void Dispose(){
        sharedSize=0;
        if(device!=IntPtr.Zero){ReleasePet(device);device=IntPtr.Zero;}
        var retired=optics;
        if(InFlight)_=presenting.ContinueWith(_=>retired.Dispose(),TaskScheduler.Default);
        else retired?.Dispose();
        optics=null;presenting=null;buffer=spare=null;Presented=false;
    }
    internal BitmapSource Snapshot(){
        if(!Composited)return Frame;
        if(Resolution<1||optics==null||InFlight)return null;
        try{
            var result=optics.Frame(Resolution,Resolution,Look,current,-1,1,samples:Plan.Samples);
            result.Freeze();return result;
        }catch(Exception ex)when(Optics.DeviceError(ex)){Dispose();return null;}
    }
    internal bool Paint(IntPtr hwnd,int size,int width,int height,bool dragging){
        if(optics==null||size<1||InFlight)return false;
        int previous=presenting?.Result??0;
        presenting=null;
        if(previous<0)useBitmap=true;
        optics.Uniform.Plan=Plan;
        optics.Uniform.Dark=book?.Dark==true;
        if(!useBitmap&&(Composited||(RenderCapability.Tier>>16)>0)){
            int status;
            try{
                optics.PrepareDesktop(size,Look,current,Plan.Samples);
                if(dragging&&sharedSize==size){
                    // Only the native present runs off-thread. Do not reuse the context or
                    // its uniforms until this task completes, and never queue stale poses.
                    var renderer=optics;
                    presenting=Task.Run(()=>{
                        try{return renderer.PresentDesktop(hwnd,size,width,height);}
                        catch(Exception ex)when(Optics.DeviceError(ex)){return -1;}
                    });
                    return previous==1;
                }
                status=optics.PresentDesktop(hwnd,size,width,height);
            }
            catch(Exception ex)when(Optics.DeviceError(ex)){status=-1;}
            if(status>=0){
                if(status==1)sharedSize=size;
                return status==1;
            }
        }
        useBitmap=true;sharedSize=0;
        return Draw(size);
    }
    internal void Motion(string state,double age,double dt,double speed,double amplitude,
                         double x,double y,bool drag,double screenX,bool animate,double screenY=0){
        animate&=!Plan.Reduce;
        if(animate)clothTime+=Max(0,dt);
        double elapsed=dt;
        // One head radius is about 100 logical pixels. The desktop solver follows wall time,
        // including the frame of release, independently of the selected expression speed.
        void Transport(ref Pose frame){
            Transition(ref frame,state,elapsed,animate);
            frame.PhysicsTime=clothTime;
            frame.Period=0;
            frame.TravelX=screenX*.01;
            frame.TravelY=-screenY*.01;
            ears.Advance(ref frame,elapsed,Look,animate?Plan.Physics:0);
            if(optics!=null)optics.Uniform.Reduced=!animate;
        }
        if(state.StartsWith("miu-",StringComparison.Ordinal)&&StickerEngine.ValidId(state)){
            string clip=state[4..];
            var sticker=StickerMotion.Model(pose,clip,224,animate&&!Plan.Reduce?age/StickerMotion.Duration(clip)%1:StickerMotion.Keyframe(clip));
            Transport(ref sticker);
            current=sticker;
            held=drag;lastX=screenX;lastY=screenY;
            return;
        }
        dt=Clamp(dt,.0001,.075);
        if(!animate){earBend=earRate=angle=velocity=lift=liftRate=swing=swingRate=0;release=10;held=false;}
        if(animate)time+=dt*speed;
        double t=animate?time:0;
        bool sleepy=state=="Sleep", alert=state is "Curious" or "Surprised" or "Seeing" or "Listening";
        bool smart=state is "Thinking" or "Working" or "Searching",sad=state is "Failed" or "Sad";
        bool happy=state is "Happy" or "Success" or "Excited" or "Greeting";
        if(!animate){x=y=0;age=1;}
        static double S(double a){a=Clamp(a,0,1);return a*a*(3-2*a);}
        static double Pulse(double phase,double begin,double end,double edge=.19)=>S((phase-begin)/edge)*S((end-phase)/edge);
        double look=0;
        if(state=="Idle"&&animate&&!drag){
            double free=1-Sqrt(Min(1,x*x+y*y));
            double left=Pulse(age%23,3.1,4.8),right=Pulse(age%23,11.35,13.65),up=Pulse(age%23,18,19);
            look=free*(left+right+up);
            x+=free*(-.64*left+.75*right+.27*up);y+=free*(.32*left-.19*right+.83*up);
        }
        if(sleepy||drag)x=y=0;
        if(state=="Thinking"){x=.55*Cos(t*1.45);y=.64;}
        if(state=="Working"){x=.35*Sin(t*4);y=-.35;}
        if(state=="Searching"||state=="Waiting")x=.74*Sin(t*(state=="Searching"?3:1.6));
        if(sad)y=-.55;
        if(state=="Wink")x=.27;
        if(state=="Listening")y+=.12*Sin(t*3.8)-.4*Pulse(age%4,.82,1.4,.27);
        if(state=="Confused")x=.38*Sin(age*3);
        if(state=="Greeting")x+=.33*Sin(age*5.6)*Exp(-age*.66);
        if(state=="Happy")x+=.46*Sin(age*6.2)*Exp(-age*.88);
        if(state=="WakeUp")y-=.72*Exp(-age*1.7);
        if(state=="Speaking")y+=.19*Sin(t*7);
        if(state=="Relaxed")y-=.35;
        double wink=state=="Wink"&&(!animate||age%1.65<.8)?1:0;
        double blink=1;
        if(animate&&!sleepy)foreach(double at in blinks){
            double distance=Abs(t%19.2-at);
            if(distance<.119)blink=.05+.95*Pow(Sin(distance*PI/.238),2);
        }
        if(held&&!drag)release=0;
        double physics=Plan.Physics;
        double pull=animate&&drag&&held?Clamp((lastX-screenX)/dt*.00022,-.24,.24):0;
        double vertical=animate&&drag&&held?Clamp((screenY-lastY)/dt*.00014,-.16,.16):0;
        life.Update(state,age,dt,speed,drag,pull,vertical,x,y,animate);
        held=drag;lastX=screenX;lastY=screenY;release+=dt;
        // The ear tips lag behind the shell and settle at a different frequency.
        for(int i=0;i<5;i++){
            void Spring(ref double x,ref double v,double target,double stiffness,double damping){
                v+=((target-x)*stiffness-damping*v)*dt/5;
                x+=v*dt/5;
            }
            Spring(ref lift,ref liftRate,vertical,206,14);
            Spring(ref swing,ref swingRate,pull,286,16);
            Spring(ref earBend,ref earRate,-.85*vertical+.42*Abs(pull),424,17);
        }
        // Damped angular spring, substepped for slow displays.
        // Positive roll tips the ears right. The lower rim lags on the same side as the cloth.
        double roll=-.51*physics*pull+.018*Sin(t*1.83)+x*.043;
        if(state=="Confused"||state=="Curious")roll+=.155;
        if(state=="Wink")roll-=.13;
        if(state=="Angry")roll+=.024*Sin(t*22);
        if(state=="Happy")roll+=.09*Sin(age*6.2)*Exp(-age*.75);
        if(state=="Listening")roll-=.105;
        if(state=="Sleep")roll+=.075+.025*Sin(age*.94);
        if(state=="Working")roll+=.038*Sin(age*7.35);
        if(state=="Waiting")roll-=.082*Cos(age*1.65);
        if(state=="Greeting")roll+=.13*Sin(age*6)*Exp(-age*.74);
        for(int i=0;i<5;i++){
            velocity+=((roll-angle)*185-velocity*17)*dt/5;
            angle+=velocity*dt/5;
        }
        double bounce=Exp(-release*5)*Sin(19*release);
        double rise=(sleepy?.75*Sin(t*1.27):.84*Sin(t*1.8)+.16*Sin(t*3.35))*amplitude/120;
        if(state=="Speaking")rise+=.012*Sin(t*8.6);
        if(state=="Relaxed")rise-=.024;
        if(happy)rise+=(state=="Excited"?.084:.054)*Abs(Sin(age*5))*Exp(-age*.54);
        if(state=="WakeUp"||state=="Surprised")rise+=.078*Sin(7*age)*Exp(-2.2*age);
        if(state=="Greeting")y-=.55*Sin(age*7)*Exp(-age);
        if(sad||sleepy)rise-=.048;
        x=Clamp(x,-1,1);y=Clamp(y,-1,1);
        void To(int i,double value,double rate=11)=>pose[i]+=(float)((value-pose[i])*(animate?1-Exp(-dt*rate):1));
        pose[1]=(float)(t%3600);
        To(2,(animate?.134:.26)*x+.025*Sin(t*.79),7);To(3,.19*y+.022*Cos(t*1.65)-(sleepy?.102:0),sleepy?2.7:8);
        pose[4]=animate?(float)angle:0;To(5,animate?rise+physics*(.41*lift-.056*bounce):0,22);
        To(6,animate?1+.009*Sin(t*2.4)+physics*((drag?.042:0)-.045*bounce+.19*lift):1,20);
        if(state=="WakeUp")blink*=.08+.92*S(age/.44);
        pose[7]=(float)blink;
        To(8,sad?-.72:state=="Angry"||sleepy?0:happy?1.15:1);
        To(9,state=="Listening"?.8:alert?1:smart?.85:state is "Waiting" or "Confused"?.64:look*.94);
        To(10,wink,18);To(11,state=="Angry"?1:state=="Confused"?-.64:0);
        To(12,happy||wink>0?1:.23);To(13,state=="Speaking"?1:0);
        To(14,smart?1:0);To(15,sleepy?1:0,sleepy?2.15:7);
        To(17,happy?1:0);To(16,(sad||sleepy?.35:alert||happy?-.105:0)+(animate?physics*earBend:0),sleepy?2.65:22);
        To(18,x,23);To(19,y,23);
        To(20,state=="Happy"?Pulse(age%4,.16,1.22,.21):0,16);
        To(21,state is "Excited" or "Success"?1:0,14);
        To(22,state=="Working"?1:state=="Seeing"?.6:0);
        To(23,state=="Listening"?1:0);
        To(24,sad?1:0);To(25,state=="Surprised"?1:0);
        To(26,animate?Clamp(physics*.77*swing+.049*x+.09*Sin(age*9)*Exp(-age*1.4),-.22,.22):0);
        To(27,state=="Greeting"||state=="Wink"?1:0);
        var result=Pose.From(pose);
        if(animate)life.Blend(ref result,state,age,physics);
        else {result.Time=result.Roll=result.Stretch=result.Y=result.Breath=0;result.EarL=result.EarR=pose[16]*.67;}
        Transport(ref result);
        current=result;
    }
    internal void BlendInto(float[] target,float amount){
        for(int i=2;i<28;i++)target[i]+=(pose[i]-target[i])*amount;
    }
    internal bool Cabin(RealtimePet actor,int width,int height,double seconds,double x,double y,double night){
        if(device==IntPtr.Zero)return false;
        if(actor!=null){
            Array.Copy(actor.pose,pose,28);
            double awake=1-pose[15];
            pose[2]+=(float)(x*.19*awake);pose[3]+=(float)(y*.116*awake);
            pose[18]=Clamp(pose[18]+(float)(x*awake),-1,1);pose[19]=Clamp(pose[19]+(float)(y*awake),-1,1);
            current=actor.current;
            current.Yaw+=x*.19*awake;current.Pitch+=y*.116*awake;
            current.GazeX=pose[18];current.GazeY=pose[19];
        }
        pose[28]=width;pose[29]=height;pose[30]=(float)seconds;pose[31]=(float)night;
        pose[32]=(float)x;pose[33]=(float)y;
        return Draw(width,height);
    }
    WriteableBitmap portraitFrame;
    bool legacyMirror;
    internal BitmapSource PortraitFrame(bool desktop,int fallbackSize){
        if(InFlight)return null;
        if(desktop&&Composited&&!legacyMirror&&sharedSize<=1024){
            if(portraitFrame?.PixelWidth!=sharedSize)
                portraitFrame=new WriteableBitmap(sharedSize,sharedSize,96,96,PixelFormats.Pbgra32,null);
            if(!portraitFrame.TryLock(new Duration(TimeSpan.Zero)))return null;
            try{
                int status=optics.Mirror(sharedSize,portraitFrame.BackBuffer,portraitFrame.BackBufferStride);
                if(status==0)return null;
                if(status==1){
                    portraitFrame.AddDirtyRect(new Int32Rect(0,0,sharedSize,sharedSize));
                    return portraitFrame;
                }
            }catch(EntryPointNotFoundException){legacyMirror=true;}
            finally{portraitFrame.Unlock();}
        }
        return Draw(fallbackSize)?Frame:null;
    }
    internal bool Draw(int size)=>Draw(size,size);
    bool Draw(int width,int height){
        if(!Ready||InFlight||width<1||height<1)return false;
        if(buffer?.PixelWidth!=width||buffer.PixelHeight!=height){
            buffer=new WriteableBitmap(width,height,96,96,PixelFormats.Pbgra32,null);Presented=false;
        }
        if(!buffer.TryLock(new Duration(TimeSpan.Zero))){
            if(spare?.PixelWidth!=width||spare.PixelHeight!=height)spare=new WriteableBitmap(width,height,96,96,PixelFormats.Pbgra32,null);
            if(!spare.TryLock(new Duration(TimeSpan.Zero)))return false;
            (buffer,spare)=(spare,buffer);
        }
        int status;
        try{
            if(stageFrame!=null){
                pose[0]=height/1.17f;
                stageFrame.Plan=Plan;
                stageFrame.Pack(device,StageLighting,width,height,Look,current,-1,1,Plan.Samples,true,pose[31]);
                status=RenderStage36(device,width,height,pose,stageFrame.Values,buffer.BackBuffer,buffer.BackBufferStride);
            }else{
                optics.Uniform.Plan=Plan;
                optics.Uniform.Dark=book?.Dark==true;
                status=optics.Draw(width,height,Look,current,-1,1,buffer.BackBuffer,buffer.BackBufferStride,Plan.Samples);
            }
            if(status==1){buffer.AddDirtyRect(new Int32Rect(0,0,width,height));Presented=true;}
        }catch(Exception ex)when(Optics.DeviceError(ex)){status=-1;}
        finally{buffer.Unlock();}
        if(!Composited&&(status<0||status==0&&++misses>90))Dispose();
        if(status==1)misses=0;
        return status==1;
    }
}
