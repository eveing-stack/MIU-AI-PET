using System;using System.Linq;using System.Collections.Generic;using System.Windows;using System.Windows.Controls;using System.Windows.Input;using System.Windows.Media;using System.Windows.Media.Imaging;using System.Windows.Threading;using System.Diagnostics;using System.Windows.Interop;using Forms=System.Windows.Forms;using MiuStudio;
namespace Miu {sealed class Pet:Window {readonly Store s;readonly Action<string> action;internal readonly System.Windows.Controls.Image image=new(){Stretch=Stretch.Uniform};readonly Stopwatch watch=Stopwatch.StartNew();readonly Dictionary<string,(string state,int rank,double until)> states=new();string active="Idle";double lastTime,meterTime,lastInteraction,switchedAt;int presented,completions;bool drag;
 internal FrameBudget Budget{get;private set;}
 internal bool HighPressure{get;private set;}
 internal double LocalMemory{get;private set;}
 internal double LastFrameMs{get;private set;}
 double retry,nextCheck,lastFrame;
 bool longPress;
 readonly DispatcherTimer hold=new(){Interval=TimeSpan.FromMilliseconds(540)};
 internal readonly PetSounds Sounds;
 internal int DisplayHz{get;private set;}
 [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Explicit,Size=220)]
 struct DisplayMode {
    [System.Runtime.InteropServices.FieldOffset(68)]internal ushort size;
    [System.Runtime.InteropServices.FieldOffset(184)]internal uint hz;
 }
 [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="EnumDisplaySettingsW",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
 static extern bool DisplaySettings(string device,int index,ref DisplayMode mode);
 int RefreshRate(){
    var mode=new DisplayMode{size=220};
    var screen=Forms.Screen.FromHandle(new WindowInteropHelper(this).Handle);
    return DisplaySettings(screen.DeviceName,-1,ref mode)?(int)mode.hz:0;
 }
 internal double IdleSeconds=>watch.Elapsed.TotalSeconds-lastInteraction;
 internal void Interact(){
    lastInteraction=watch.Elapsed.TotalSeconds;
    if(frameClock!=null&&nextFrame-lastInteraction>.016){nextFrame=0;frameClock.Schedule(0);}
    states.Remove("manual");
    if(active=="Sleep"&&!states.ContainsKey("wake"))Set("wake","WakeUp",7,1.25);
 }
 double lastStroke,petDistance,restUntil;
 Point previousTouch;
 void Stroke(Point point){
    if(!Accelerated||!s.Bool("followPointer")||Pass||active=="Sleep")return;
    double now=watch.Elapsed.TotalSeconds;
    if(now-lastStroke>.28)petDistance=0;
    else petDistance+=(point-previousTouch).Length;
    previousTouch=point;lastStroke=now;Interact();
    if(now<restUntil||petDistance<Width*1.45)return;
    restUntil=now+2.8;petDistance=0;Set("nuzzle","Happy",7,2.2);
 }
 // DirectComposition supplies the visible pixels, WPF retains a hit area for petting and dragging.
 static readonly ImageSource hitShape=HitShape();
 static ImageSource HitShape(){
    var g=new DrawingGroup();
    using(var dc=g.Open()){
        var brush=new SolidColorBrush(Color.FromArgb(1,0,0,0));
        dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,100,100));
        dc.DrawEllipse(brush,null,new Point(50,54),41,34);
        dc.DrawGeometry(brush,null,Geometry.Parse("M 15,33 L 14,11 Q 17,7 36,23 Z M 85,33 L 86,11 Q 83,7 64,23 Z"));
    }
    var shape=new DrawingImage(g);shape.Freeze();return shape;
 }
 Image portrait;
 internal Image Portrait {get=>portrait;set{portrait=value;RefreshRenderer();}}
 double nextPreview;
 IntPtr nativeWindow;
 RealtimePet gpu;
 internal RealtimePet MotionSource=>IsVisible?gpu:null;
 double gazeX,gazeY,nextMouse,nextFrame;
 internal bool Accelerated=>gpu?.Ready==true;
 internal void RendererPreference(){
    s.UpdatePlan();
    gpu?.Dispose();gpu=null;
    if(s.Appearance.Plan.Enabled)gpu=new RealtimePet(false,s.Appearance);
    Mode=Accelerated?"Direct3D 11":StaticLabel();
    if(!Accelerated)image.Source=Emergency.Still(Clip(active));
    retry=watch.Elapsed.TotalSeconds+12;
    lastTime=nextFrame=0;
 }
 Point down,start;public double FPS,PoseFPS;public string State=>active;public static string ClipFor(string state)=>Clip(state);public bool Pass,Fixed;public string Error="";public string Mode="";public bool Dead{get;private set;} public bool EverShown;public long RenderPulse;public BitmapSource LiveFrame=>Accelerated?gpu.Snapshot():image.Source as BitmapSource;
 internal int Resolution=>gpu?.Resolution??0;
 FrameClock frameClock;
 bool timerFallback;
 void Pump(){
    Render(this,EventArgs.Empty);
    if(frameClock==null)return;
    double delay=DisplayPower.Paused?.2:nextFrame-watch.Elapsed.TotalSeconds;
    if(IsVisible&&gpu?.Composited==true&&frameClock.Schedule(delay))return;
    RefreshRenderer();
 }
 public void RefreshRenderer(){
    CompositionTarget.Rendering-=Render;
    if(IsVisible&&!Dead&&!timerFallback&&gpu?.Composited==true){
        frameClock??=new FrameClock(Dispatcher,Pump);
        if(frameClock.Schedule(0))return;
        timerFallback=true;
    }
    frameClock?.Dispose();frameClock=null;
    if((IsVisible||Portrait!=null)&&!Dead)CompositionTarget.Rendering+=Render;
 }
 public Pet(Store st,Vault v,Action<string> a){s=st;action=a;Sounds=new PetSounds(s);Title=Words.T("MIU AI PET · 悬浮伙伴");WindowStyle=WindowStyle.None;AllowsTransparency=true;Background=Brushes.Transparent;ResizeMode=ResizeMode.NoResize;ShowInTaskbar=false;Topmost=s.Bool("top");UseLayoutRounding=true;SnapsToDevicePixels=true;image.SnapsToDevicePixels=true;Content=image;RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);image.Source=Emergency.Still();RendererPreference();ApplySize();var area=SystemParameters.WorkArea;Left=double.TryParse(s.Get("x"),out var x)&&double.IsFinite(x)&&Math.Abs(x)<100000?x:area.Right-Width-26;Top=double.TryParse(s.Get("y"),out var y)&&double.IsFinite(y)&&Math.Abs(y)<100000?y:area.Bottom-Height-18;MouseEnter+=(_,_)=>{if(active!="Sleep"){Interact();Set("hover","Curious",6,1.1);}};
 hold.Tick+=(_,_)=>{hold.Stop();if(Dead||!IsVisible||!IsMouseCaptured||drag||wasAsleep)return;longPress=true;Set("hold","Curious",11,2.4);};
 MouseLeftButtonDown+=(_,ev)=>{
    longPress=false;hold.Start();
    openBubble.Stop();wasAsleep=active=="Sleep"||states.TryGetValue("manual",out var sleep)&&sleep.state=="Sleep";
    down=PointToScreen(ev.GetPosition(this));start=new Point(Left,Top);drag=false;CaptureMouse();
 };
 MouseMove+=(_,ev)=>{
    if(!IsMouseCaptured&&ev.LeftButton==MouseButtonState.Released)Stroke(ev.GetPosition(this));
    if(!IsMouseCaptured||ev.LeftButton!=MouseButtonState.Pressed)return;
    var now=PointToScreen(ev.GetPosition(this));var delta=now-down;
    var dpi=VisualTreeHelper.GetDpi(this);
    if(!drag&&delta.Length>5*dpi.DpiScaleX){drag=true;hold.Stop();states.Remove("hold");Interact();taps=0;}
    if(drag&&!Fixed){Left=start.X+delta.X/dpi.DpiScaleX;Top=start.Y+delta.Y/dpi.DpiScaleY;Set("drag","Relaxed",11,.2);}
 };
 MouseLeftButtonUp+=(_,ev)=>{
    if(!IsMouseCaptured)return;
    hold.Stop();bool moved=drag;drag=false;ReleaseMouseCapture();
    if(moved){if(!Fixed){ScreenClamp(true);SavePos();}return;}
    if(!longPress)Tap(wasAsleep,watch.Elapsed.TotalSeconds);
 };
 openBubble.Tick+=(_,_)=>{openBubble.Stop();if(!Dead&&IsVisible&&!IsMouseCaptured)action("bubble");};
 LostMouseCapture+=(_,_)=>{hold.Stop();drag=false;states.Remove("drag");};
 MouseRightButtonUp+=(_,_)=>{openBubble.Stop();Sounds.Play("Menu");Interact();action("menu");};
 IsVisibleChanged+=(o,e)=>{if(!IsVisible){Sounds.Stop();openBubble.Stop();hold.Stop();}RefreshRenderer();};
 SourceInitialized+=(_,_)=>{nativeWindow=new WindowInteropHelper(this).Handle;DisplayHz=RefreshRate();power=new DisplayPower(nativeWindow);};
 DpiChanged+=(_,_)=>nextCheck=0;
 Closed+=(o,e)=>{Dead=true;frameClock?.Dispose();frameClock=null;power?.Dispose();hold.Stop();openBubble.Stop();Sounds.Dispose();CompositionTarget.Rendering-=Render;gpu?.Dispose();SavePos();};}
 readonly DispatcherTimer openBubble=new(){Interval=TimeSpan.FromMilliseconds(310)};
 bool wasAsleep;
 int taps,expression;
 double lastTap=-1;
 static readonly string[] expressions={"Happy","Wink","Curious","Surprised","Greeting"};
 internal string Tap(bool wake,double now){
    Interact();openBubble.Stop();
    taps=wake||now-lastTap>.31?1:taps+1;lastTap=now;
    string reaction=wake?"WakeUp":taps switch{1=>expressions[expression++%expressions.Length],2=>"Greeting",3=>"Excited",4=>"Wink",_=>"Confused"};
    gpu?.life.Tap(taps,wake);
    states.Remove("wake");Set("touch",reaction,12,wake?2.2:taps>=3?2.4:1.6);
    Sounds.Play(wake?"WakeUp":taps==1?"Tap":reaction);
    if(!wake&&taps==1)openBubble.Start();
    return reaction;
 }
 void SavePos(){s.S["x"]=Left;s.S["y"]=Top;}public void ApplySize(){double size=Math.Clamp(s.Int("size",100),40,500)/100d;Width=220*size;Height=240*size;}public void ScreenClamp(bool snap){var h=new WindowInteropHelper(this).Handle;if(h==IntPtr.Zero)return;var screens=Forms.Screen.AllScreens;var current=Forms.Screen.FromHandle(h);var rect=current.WorkingArea;var dpi=VisualTreeHelper.GetDpi(this);var loc=PointToScreen(new Point(0,0));if(!screens.Any(sc=>sc.WorkingArea.IntersectsWith(new System.Drawing.Rectangle((int)loc.X,(int)loc.Y,(int)(Width*dpi.DpiScaleX),(int)(Height*dpi.DpiScaleY))))){Left=SystemParameters.WorkArea.Right-Width;Top=SystemParameters.WorkArea.Bottom-Height;}if(snap&&s.Bool("snap")){if(Math.Abs(loc.X-rect.Left)<30)Left+=(rect.Left-loc.X)/dpi.DpiScaleX;else if(Math.Abs(loc.X+Width*dpi.DpiScaleX-rect.Right)<30)Left+=(rect.Right-loc.X)/dpi.DpiScaleX-Width;}}public void NextScreen(){var h=new WindowInteropHelper(this).Handle;var screens=Forms.Screen.AllScreens;var other=screens[(Array.FindIndex(screens,x=>x.DeviceName==Forms.Screen.FromHandle(h).DeviceName)+1)%screens.Length];var r=other.WorkingArea;Win.MoveWindow(h,r.Left+30,r.Top+50,(int)(Width*VisualTreeHelper.GetDpi(this).DpiScaleX),(int)(Height*VisualTreeHelper.GetDpi(this).DpiScaleY),true);SavePos();}public void Through(bool on){var h=new WindowInteropHelper(this).Handle;Win.SetStyle(h,-20,new IntPtr(on?Win.GetStyle(h,-20).ToInt64()|0x20:Win.GetStyle(h,-20).ToInt64()&~0x20L));Pass=on;}public void Set(string channel,string state,int rank,double seconds){if(!U.States.Contains(state))return;if(seconds<=0)states.Remove(channel);else{
    states[channel]=(state,rank,watch.Elapsed.TotalSeconds+seconds);
    if(channel!="preview"&&state is "Thinking" or "Working" or "Searching")states.Remove("hold");
 }}
 static string Clip(string state)=>state switch{"Happy"=>"happy","Excited"=>"excited","Thinking" or "Seeing" or "Confused"=>"thinking","Listening" or "Waiting"=>"waiting","Speaking" or "Greeting"=>"greeting","Working" or "Searching"=>"working","Sleep"=>"sleep","WakeUp"=>"wake-up","Surprised" or "Curious"=>"surprised","Angry"=>"angry","Sad" or "Failed"=>"failed","Success"=>"success","Wink"=>"wink","Relaxed"=>"deep-idle",_=>"idle"}; 
 DisplayPower power;
 string StaticLabel()=>s.Bool("realtime3d")?(Words.English?"Static · GPU unavailable":"静态 · GPU 暂不可用"):(Words.English?"Static · 3D off":"静态 · 3D 已关闭");
 internal void ResumeRendering(){nextCheck=nextFrame=lastTime=0;RenderPulse=Environment.TickCount64;RefreshRenderer();}
 void Render(object o,EventArgs e){
    RenderPulse=Environment.TickCount64;
    if(Dead||DisplayPower.Paused||(!IsVisible&&Portrait==null))return;
    double t=watch.Elapsed.TotalSeconds;
    if(t>=nextCheck){
        nextCheck=t+1;
        if(nativeWindow!=IntPtr.Zero)DisplayHz=RefreshRate();
        LocalMemory=gpu?.VideoMB??-1;
        HighPressure=gpu?.Pressure>=.85;
        if(HighPressure)Portraits.Release();
        if(!Accelerated&&s.Bool("realtime3d")&&t>=retry)RendererPreference();
    }
    bool interacting=drag||IsMouseCaptured||IdleSeconds<2||states.Count>0;
    Budget=FrameBudget.Select(s.TargetHz(DisplayHz),IdleSeconds,interacting,active=="Sleep",!BubbleMotion.Animate,
                            s.Bool("renderPower"),s.Bool("renderLoad"),Health.BlenderBusy,HighPressure,s.Bool("renderVariable"));
    int fps=Accelerated?Budget.Rate:10;
    if(t+.001<nextFrame)return;
    nextFrame=t-nextFrame>1d/fps?t+1d/fps:nextFrame+1d/fps;
    if(states.Count!=0){
        foreach(var k in states.Where(v=>v.Value.until<t).Select(v=>v.Key).ToArray())states.Remove(k);
    }
    var state=states.Count==0?(IdleSeconds>=60*Math.Clamp(s.Int("sleep",10),1,240)?"Sleep":"Idle"):states.Values.MaxBy(v=>v.rank).state;
    bool changed=state!=active;
    if(changed){active=state;switchedAt=t;}
    var phase=(t-switchedAt)*Math.Clamp(s.Int("speed",100),25,200)/100d;
    if(Accelerated){
    if(t>=nextMouse){
        nextMouse=t+.005;gazeX=gazeY=0;
        if(s.Bool("followPointer")&&!Pass&&IsVisible&&PresentationSource.FromVisual(this)!=null){
            var cursor=Forms.Cursor.Position;
            var p=PointFromScreen(new Point(cursor.X,cursor.Y));
            var dx=p.X-Width/2;var dy=Height/2-p.Y;
            double distance=Math.Sqrt(dx*dx+dy*dy);
            double factor=Math.Clamp((720-distance)/360,0,1)/Math.Max(100,distance);
            gazeX=dx*factor;gazeY=dy*factor;
        }
    }
    double speed=Math.Clamp(s.Int("speed",100),25,200)/100d;
    gpu.Motion(state,phase,lastTime>0?t-lastTime:1d/fps,speed,Math.Clamp(s.Int("hoverAmplitude",3),0,10),
        gazeX,gazeY,drag,Left,BubbleMotion.Animate,Top);
    lastTime=t;
    var dpi=VisualTreeHelper.GetDpi(this);
    int physical=(int)Math.Ceiling(Math.Min(ActualWidth*dpi.DpiScaleX,ActualHeight*dpi.DpiScaleY));
    int pixels=Math.Clamp((int)Math.Ceiling(physical*s.Appearance.Plan.Scale*Budget.Size),64,6144);
    if(IsVisible&&nativeWindow!=IntPtr.Zero&&physical>0&&gpu.Paint(nativeWindow,pixels,(int)Math.Round(ActualWidth*dpi.DpiScaleX),(int)Math.Round(ActualHeight*dpi.DpiScaleY))){
        ImageSource frame=gpu.Composited?hitShape:gpu.Frame;
        if(image.Source!=frame)image.Source=frame;
        Mode=gpu.Composited?"Direct3D 11 · DXGI":"Direct3D 11";
        if(lastFrame>0)LastFrameMs=(t-lastFrame)*1000;
        lastFrame=t;completions++;
    }
    if((gpu.Composited||!IsVisible)&&Portrait!=null&&t>=nextPreview){
        nextPreview=t+1d/Math.Max(1,Budget.Rate)-.001;
        if(gpu.Draw((int)Math.Clamp(320*s.Appearance.Plan.Scale,128,512)))Portrait.Source=gpu.Frame;
    }
    if(!Accelerated){Mode=StaticLabel();retry=t+12;changed=true;}
    }
    if(!Accelerated&&(changed||image.Source==hitShape||image.Source==null)){
        image.Source=Emergency.Still(Clip(state));completions++;
    }
    if(Portrait!=null&&(!Accelerated||IsVisible&&!gpu.Composited)&&Portrait.Source!=image.Source)Portrait.Source=image.Source;
    if(frameClock==null&&!timerFallback&&IsVisible&&gpu?.Composited==true)RefreshRenderer();
    presented++;
    if(t-meterTime>=1){
        FPS=presented/(t-meterTime);PoseFPS=completions/(t-meterTime);
        presented=completions=0;meterTime=t;
    }
 }
}}
