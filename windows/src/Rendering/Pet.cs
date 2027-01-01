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
 internal int DragHz{get;private set;}=60;
 internal event Action<bool> DragChanged;
 string displayName;
 DisplayMode displayMode;
 [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Explicit,Size=220)]
 struct DisplayMode {
    [System.Runtime.InteropServices.FieldOffset(68)]internal ushort size;
    [System.Runtime.InteropServices.FieldOffset(168)]internal uint bits;
    [System.Runtime.InteropServices.FieldOffset(172)]internal uint width;
    [System.Runtime.InteropServices.FieldOffset(176)]internal uint height;
    [System.Runtime.InteropServices.FieldOffset(180)]internal uint flags;
    [System.Runtime.InteropServices.FieldOffset(184)]internal uint hz;
 }
 [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="EnumDisplaySettingsW",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
 static extern bool DisplaySettings(string device,int index,ref DisplayMode mode);
 int RefreshRate(){
    var mode=new DisplayMode{size=220};
    var name=Forms.Screen.FromHandle(nativeWindow).DeviceName;
    if(!DisplaySettings(name,-1,ref mode))return DisplayHz;
    // Only motion sampling uses the fastest progressive mode at the current resolution.
    if(displayName!=name||displayMode.width!=mode.width||displayMode.height!=mode.height||
       displayMode.bits!=mode.bits||displayMode.hz!=mode.hz){
        displayName=name;displayMode=mode;
        int rate=mode.hz>1?(int)mode.hz:60;
        var other=new DisplayMode{size=220};
        for(int i=0;DisplaySettings(name,i,ref other);i++)
            if(other.width==mode.width&&other.height==mode.height&&other.bits==mode.bits&&(other.flags&2)==0)
                rate=Math.Max(rate,(int)other.hz);
        DragHz=Math.Clamp(rate,24,500);
    }
    return (int)mode.hz;
 }
 internal double IdleSeconds=>watch.Elapsed.TotalSeconds-lastInteraction;
 internal void Interact(){
    lastInteraction=watch.Elapsed.TotalSeconds;
    if(frameClock!=null&&nextFrame-lastInteraction>.016){nextFrame=0;frameClock.Schedule(0);}
    states.Remove("manual");CancelIdleSticker();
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
 Look stillLook;
 ImageSource hitShape;
 Look hitLook;
 double settleHitAt=double.PositiveInfinity;
 ImageSource HitShape(Look look){
    // Refresh on release and after the hem settles. Avoid a GPU readback on every mouse move.
    if(ReferenceEquals(hitLook,look)&&watch.Elapsed.TotalSeconds<settleHitAt)return hitShape;
    const int size=192;
    if(!gpu.Draw(size))return hitShape;
    var bytes=new byte[size*size*4];
    gpu.Frame.CopyPixels(bytes,size*4,0);
    for(int i=0;i<bytes.Length;i+=4){
        bytes[i]=bytes[i+1]=bytes[i+2]=0;
        bytes[i+3]=(byte)(bytes[i+3]>=72?1:0);
    }
    var shape=BitmapSource.Create(size,size,96,96,PixelFormats.Pbgra32,null,bytes,size*4);
    if(watch.Elapsed.TotalSeconds>=settleHitAt)settleHitAt=double.PositiveInfinity;
    shape.Freeze();hitLook=look;return hitShape=shape;
 }
 Image portrait;
 internal Image Portrait {get=>portrait;set{
    portrait=value;
    if(portrait!=null&&!Accelerated&&image.Source!=null&&image.Source!=hitShape)portrait.Source=image.Source;
    RefreshRenderer();
 }}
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
    if(!Accelerated)image.Source=Still(s.Appearance.Applied,active);
    retry=watch.Elapsed.TotalSeconds+12;
    lastTime=nextFrame=0;
 }
 Point down,start,previousPointer;
 bool movePending;
 FrameClock dragClock;
 double nextMove;
 void DragFrame(){
    if(drag&&IsMouseCaptured){
        var cursor=Forms.Cursor.Position;
        MoveCaptured(new Point(cursor.X,cursor.Y),VisualTreeHelper.GetDpi(this));
        FlushMove();
        double now=watch.Elapsed.TotalSeconds,period=1d/DragHz;
        nextMove+=period;
        if(nextMove<now-period)nextMove=now;
        if(dragClock!=null&&!dragClock.Schedule(nextMove-now)){dragClock.Dispose();dragClock=null;}
    }
 }
 void EndDrag(){
    dragClock?.Dispose();dragClock=null;
    FlushMove();hold.Stop();
    if(drag){drag=false;states.Remove("drag");DragChanged?.Invoke(false);}
 }
 [System.Runtime.InteropServices.DllImport("user32.dll")]
 static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int w,int h,uint flags);
 void FlushMove(){
    if(!movePending)return;
    movePending=false;
    if(Fixed||Dead)return;
    const uint moveOnly=0x0415; // NOSIZE | NOZORDER | NOACTIVATE | NOSENDCHANGING
    if(!SetWindowPos(nativeWindow,IntPtr.Zero,(int)start.X,(int)start.Y,0,0,moveOnly)){
        var dpi=VisualTreeHelper.GetDpi(this);
        Left=start.X/dpi.DpiScaleX;Top=start.Y/dpi.DpiScaleY;
    }
    Set("drag","Relaxed",11,.2);
 }
 Vector travel;
 public double FPS,PoseFPS;public string State=>active;public static string ClipFor(string state)=>Clip(state);public bool Pass,Fixed;public string Error="";public string Mode="";public bool Dead{get;private set;} public bool EverShown;public long RenderPulse;public BitmapSource LiveFrame=>Accelerated?gpu.Snapshot():image.Source as BitmapSource;
 internal int Resolution=>gpu?.Resolution??0;
 FrameClock frameClock;
 bool timerFallback;
 void Pump(){
    Render(this,EventArgs.Empty);
    if(frameClock==null)return;
    double delay=DisplayPower.Paused?.2:nextFrame-watch.Elapsed.TotalSeconds;
    if(gpu?.InFlight==true)delay=Math.Max(.002,delay);
    if(IsVisible&&(!Accelerated||gpu.Composited)&&frameClock.Schedule(delay))return;
    RefreshRenderer();
 }
 public void RefreshRenderer(){
    CompositionTarget.Rendering-=Render;
    if(IsVisible&&!Dead&&!timerFallback&&(!Accelerated||gpu.Composited)){
        frameClock??=new FrameClock(Dispatcher,Pump);
        if(frameClock.Schedule(0))return;
        timerFallback=true;
    }
    frameClock?.Dispose();frameClock=null;
    if((IsVisible||Portrait!=null)&&!Dead)CompositionTarget.Rendering+=Render;
 }
 public Pet(Store st,Vault v,Action<string> a,StickerEngine stickers){s=st;library=stickers;action=a;Sounds=new PetSounds(s);Title=Words.T("MIU AI PET · 悬浮伙伴");WindowStyle=WindowStyle.None;AllowsTransparency=true;Background=Brushes.Transparent;ResizeMode=ResizeMode.NoResize;ShowInTaskbar=false;Topmost=s.Bool("top");UseLayoutRounding=true;SnapsToDevicePixels=true;image.SnapsToDevicePixels=true;Content=image;RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);image.Source=Emergency.Still();RendererPreference();ApplySize();var area=SystemParameters.WorkArea;Left=double.TryParse(s.Get("x"),out var x)&&double.IsFinite(x)&&Math.Abs(x)<100000?x:area.Right-Width-26;Top=double.TryParse(s.Get("y"),out var y)&&double.IsFinite(y)&&Math.Abs(y)<100000?y:area.Bottom-Height-18;MouseEnter+=(_,_)=>{if(active!="Sleep"){Interact();Set("hover","Curious",6,1.1);}};
 hold.Tick+=(_,_)=>{hold.Stop();if(Dead||!IsVisible||!IsMouseCaptured||drag||wasAsleep)return;longPress=true;Set("hold","Curious",11,2.4);};
 MouseLeftButtonDown+=(_,ev)=>{
    if(drag)EndDrag();
    longPress=false;hold.Start();
    openBubble.Stop();wasAsleep=active=="Sleep"||states.TryGetValue("manual",out var sleep)&&sleep.state=="Sleep";
    down=previousPointer=PointToScreen(ev.GetPosition(this));drag=false;CaptureMouse();
 };
 MouseMove+=(_,ev)=>{
    if(!IsMouseCaptured&&ev.LeftButton==MouseButtonState.Released)Stroke(ev.GetPosition(this));
    if(!IsMouseCaptured||ev.LeftButton!=MouseButtonState.Pressed)return;
    if(!drag||dragClock==null)MoveCaptured(PointToScreen(ev.GetPosition(this)),VisualTreeHelper.GetDpi(this));
 };
 MouseLeftButtonUp+=(_,ev)=>{
    if(!IsMouseCaptured)return;
    MoveCaptured(PointToScreen(ev.GetPosition(this)),VisualTreeHelper.GetDpi(this));
    FlushMove();
    hold.Stop();bool moved=drag;ReleaseMouseCapture();
    if(moved){if(!Fixed){ScreenClamp(true);SavePos();}return;}
    if(!longPress)Tap(wasAsleep,watch.Elapsed.TotalSeconds);
 };
 openBubble.Tick+=(_,_)=>{openBubble.Stop();if(!Dead&&IsVisible&&!IsMouseCaptured)action("bubble");};
 LostMouseCapture+=(_,_)=>{
    if(drag&&!Fixed){
        hitLook=null;settleHitAt=watch.Elapsed.TotalSeconds+.72;
    }
    EndDrag();
 };
 MouseRightButtonUp+=(_,_)=>{openBubble.Stop();Sounds.Play("Menu");Interact();action("menu");};
 IsVisibleChanged+=(o,e)=>{if(!IsVisible){Sounds.Stop();openBubble.Stop();EndDrag();ResetReactions();}RefreshRenderer();};
 SourceInitialized+=(_,_)=>{nativeWindow=new WindowInteropHelper(this).Handle;DisplayHz=RefreshRate();power=new DisplayPower(nativeWindow);};
 DpiChanged+=(_,_)=>nextCheck=0;
 Closed+=(o,e)=>{Dead=true;EndDrag();frameClock?.Dispose();frameClock=null;power?.Dispose();hold.Stop();openBubble.Stop();Sounds.Dispose();CompositionTarget.Rendering-=Render;gpu?.Dispose();SavePos();};}
 void MoveCaptured(Point now,DpiScale dpi){
    var delta=now-down;
    bool first=!drag&&delta.Length>5*dpi.DpiScaleX;
    if(first){
        start=PointToScreen(new Point());drag=true;hold.Stop();states.Remove("hold");Interact();taps=0;
        if(!Fixed){
            DragChanged?.Invoke(true);
            // Move immediately on threshold crossing. Subsequent ticks need not wait for a WPF repaint.
            double period=1d/DragHz;
            nextMove=watch.Elapsed.TotalSeconds+period;
            dragClock=new FrameClock(Dispatcher,DragFrame,DispatcherPriority.Normal);
            if(!dragClock.Schedule(period)){dragClock.Dispose();dragClock=null;}
        }
    }
    if(!drag)return;
    var move=now-previousPointer;
    previousPointer=now;
    if(Fixed||move==default)return;
    // Convert each segment once at the current DPI. Snapping is not part of the gesture.
    var step=new Vector(move.X/dpi.DpiScaleX,move.Y/dpi.DpiScaleY);
    travel+=step;
    start+=move;
    movePending=true;
    if(first||dragClock==null)FlushMove();
 }
 readonly DispatcherTimer openBubble=new(){Interval=TimeSpan.FromMilliseconds(310)};
 bool wasAsleep;
 readonly StickerEngine library;
 readonly Queue<string> remaining=new();
 string[] lastPool;
 string lastSticker;
 double nextIdleSticker;
 string NextSticker(double availableSeconds=double.PositiveInfinity){
    var pool=library.Reactions;
    if(pool.Length==0)return null;
    if(lastPool==null||!pool.SequenceEqual(lastPool)){
        remaining.Clear();lastPool=pool;
    }
    if(remaining.Count==0){
        var shuffled=pool.ToArray();
        Random.Shared.Shuffle(shuffled);
        if(shuffled.Length>1&&shuffled[0]==lastSticker)(shuffled[0],shuffled[1])=(shuffled[1],shuffled[0]);
        foreach(var id in shuffled)remaining.Enqueue(id);
    }
    if(StickerSeconds(remaining.Peek())>availableSeconds)return null;
    return lastSticker=remaining.Dequeue();
 }
 double StickerSeconds(string id)=>StickerMotion.Duration(id[4..])*100/Math.Clamp(s.Int("speed",100),25,200);
 void CancelIdleSticker(){
    nextIdleSticker=0;
    states.Remove("ambientSticker");
    Sounds.StopIdle();
 }
 internal void ResetReactions(){
    CancelIdleSticker();
    if(!s.Bool("tapStickers")&&states.TryGetValue("touch",out var tap)&&tap.state.StartsWith("miu-",StringComparison.Ordinal)){
        states.Remove("touch");Sounds.Stop();
    }
 }
 void IdleSticker(double now,double untilSleep){
    if(!IsVisible||drag||IsMouseCaptured||!BubbleMotion.Animate||!s.Bool("idleStickers")||untilSleep<=0){
        CancelIdleSticker();return;
    }
    if(states.Count>0){nextIdleSticker=0;return;}
    if(nextIdleSticker<=0){
        int min=15<<Math.Clamp(s.Int("idleStickerRange",1),0,3);
        nextIdleSticker=now+min*(1+Random.Shared.NextDouble());
    }
    if(now<nextIdleSticker)return;
    nextIdleSticker=0;
    var id=NextSticker(untilSleep);
    if(id==null)return;
    Set("ambientSticker",id,1,StickerSeconds(id));
    if(s.Bool("idleStickerSounds"))Sounds.PlayIdle(id);
 }
 int taps,expression;
 double lastTap=-1;
 static readonly string[] expressions={"Happy","Wink","Curious","Surprised","Greeting"};
 internal string Tap(bool wake,double now){
    Interact();openBubble.Stop();
    taps=wake||now-lastTap>.31?1:taps+1;lastTap=now;
    string sticker=!wake&&s.Bool("tapStickers")?NextSticker():null;
    string reaction=wake?"WakeUp":sticker??taps switch{1=>expressions[expression++%expressions.Length],2=>"Greeting",3=>"Excited",4=>"Wink",_=>"Confused"};
    gpu?.life.Tap(taps,wake);
    states.Remove("wake");Set("touch",reaction,12,sticker!=null?StickerSeconds(sticker):wake?2.2:taps>=3?2.4:1.6);
    Sounds.Play(sticker??(wake?"WakeUp":taps==1?"Tap":reaction));
    if(!wake&&taps==1)openBubble.Start();
    return reaction;
 }
 void SavePos(){s.S["x"]=Left;s.S["y"]=Top;}public void ApplySize(){double size=Math.Clamp(s.Int("size",100),40,500)/100d;Width=220*size;Height=240*size;}public void ScreenClamp(bool snap){var h=new WindowInteropHelper(this).Handle;if(h==IntPtr.Zero)return;var screens=Forms.Screen.AllScreens;var current=Forms.Screen.FromHandle(h);var rect=current.WorkingArea;var dpi=VisualTreeHelper.GetDpi(this);var loc=PointToScreen(new Point(0,0));if(!screens.Any(sc=>sc.WorkingArea.IntersectsWith(new System.Drawing.Rectangle((int)loc.X,(int)loc.Y,(int)(Width*dpi.DpiScaleX),(int)(Height*dpi.DpiScaleY))))){Left=SystemParameters.WorkArea.Right-Width;Top=SystemParameters.WorkArea.Bottom-Height;}if(snap&&s.Bool("snap")){if(Math.Abs(loc.X-rect.Left)<30)Left+=(rect.Left-loc.X)/dpi.DpiScaleX;else if(Math.Abs(loc.X+Width*dpi.DpiScaleX-rect.Right)<30)Left+=(rect.Right-loc.X)/dpi.DpiScaleX-Width;}}public void NextScreen(){var h=new WindowInteropHelper(this).Handle;var screens=Forms.Screen.AllScreens;var other=screens[(Array.FindIndex(screens,x=>x.DeviceName==Forms.Screen.FromHandle(h).DeviceName)+1)%screens.Length];var r=other.WorkingArea;Win.MoveWindow(h,r.Left+30,r.Top+50,(int)(Width*VisualTreeHelper.GetDpi(this).DpiScaleX),(int)(Height*VisualTreeHelper.GetDpi(this).DpiScaleY),true);SavePos();}public void Through(bool on){var h=new WindowInteropHelper(this).Handle;Win.SetStyle(h,-20,new IntPtr(on?Win.GetStyle(h,-20).ToInt64()|0x20:Win.GetStyle(h,-20).ToInt64()&~0x20L));Pass=on;}public void Set(string channel,string state,int rank,double seconds){if(!U.States.Contains(state)&&!((channel is "preview" or "touch" or "ambientSticker")&&StickerEngine.Builtins.Any(b=>b.Id==state)))return;if(seconds<=0)states.Remove(channel);else{
    if(channel!="ambientSticker")CancelIdleSticker();
    states[channel]=(state,rank,watch.Elapsed.TotalSeconds+seconds);
    if(channel!="preview"&&state is "Thinking" or "Working" or "Searching")states.Remove("hold");
    if(channel is "touch" or "preview"){
        // These two explicit requests have equal priority. Do not let an older one mask the new cue.
        string other=channel=="touch"?"preview":"touch";
        if(states.TryGetValue(other,out var pending)&&pending.rank<=rank)states.Remove(other);
        if(channel=="preview")openBubble.Stop();
        // Software composition may be throttled. Submit the still before playing its sound.
        if(!Accelerated&&IsVisible&&!Dead&&!DisplayPower.Paused){nextFrame=0;Render(this,EventArgs.Empty);}
    }
 }}
 static string Clip(string state)=>state.StartsWith("miu-",StringComparison.Ordinal)?state[4..]:state switch{
    "WakeUp"=>"wake-up","Relaxed"=>"deep-idle",
    "Happy" or "Excited" or "Thinking" or "Seeing" or "Confused" or "Listening" or "Waiting" or "Speaking" or
    "Greeting" or "Working" or "Searching" or "Sleep" or "Surprised" or "Curious" or "Angry" or "Sad" or
    "Failed" or "Success" or "Wink"=>state.ToLowerInvariant(),_=>"idle"};
 static BitmapSource Still(Look look,string state){
    string clip=Clip(state);
    var frame=Emergency.Resolve(look,clip,out bool noPose);
    // The companionship sticker shares the resting pose. A cached custom mix may also have only one still.
    if(!state.StartsWith("miu-",StringComparison.Ordinal)||clip!="idle"&&!noPose)return frame;
    var sticker=StickerEngine.Builtins.First(x=>x.Id==state);
    var label=new FormattedText(Words.T(sticker.Name),System.Globalization.CultureInfo.CurrentUICulture,
        FlowDirection.LeftToRight,new Typeface(new FontFamily("Segoe UI, Microsoft YaHei UI"),FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal),27,Brushes.White,1);
    int size=frame.PixelWidth;
    var visual=new DrawingVisual();
    using(var dc=visual.RenderOpen()){
        dc.PushTransform(new ScaleTransform(size/512d,size/512d));
        dc.DrawImage(frame,new Rect(0,0,512,512));
        double width=label.Width+78,left=(512-width)/2;
        dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(238,23,41,74)),new Pen(Brushes.White,2),new Rect(left,451,width,52),26,26);
        dc.DrawImage(Emergency.Still(clip),new Rect(left+5,455,44,44));
        dc.DrawText(label,new Point(left+56,477-label.Height/2));
        dc.Pop();
    }
    var result=new RenderTargetBitmap(size,size,96,96,PixelFormats.Pbgra32);
    result.Render(visual);result.Freeze();return result;
 }
 DisplayPower power;
 internal string StaticLabel()=>s.Bool("realtime3d")?(Words.English?"Static · GPU unavailable":"静态 · GPU 暂不可用"):(Words.English?"Static · 3D off":"静态 · 3D 已关闭");
 internal void ResumeRendering(){nextCheck=nextFrame=lastTime=0;RenderPulse=Environment.TickCount64;RefreshRenderer();}
 void Render(object o,EventArgs e){
    RenderPulse=Environment.TickCount64;
    if(Dead||DisplayPower.Paused||(!IsVisible&&Portrait==null)||gpu?.InFlight==true)return;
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
        foreach(var k in states.Where(v=>v.Value.until<t).Select(v=>v.Key).ToArray()){
            if(k=="ambientSticker")Sounds.StopIdle();
            states.Remove(k);
        }
    }
    double untilSleep=60*Math.Clamp(s.Int("sleep",10),1,240)-IdleSeconds;
    IdleSticker(t,untilSleep);
    var state=states.Count==0?(untilSleep<=0?"Sleep":"Idle"):states.Values.MaxBy(v=>v.rank).state;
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
        gazeX,gazeY,drag&&!Fixed,travel.X,BubbleMotion.Animate,travel.Y);
    lastTime=t;
    var dpi=VisualTreeHelper.GetDpi(this);
    int physical=(int)Math.Ceiling(Math.Min(ActualWidth*dpi.DpiScaleX,ActualHeight*dpi.DpiScaleY));
    int pixels=Math.Clamp((int)Math.Ceiling(physical*s.Appearance.Plan.Scale*Budget.Size),64,6144);
    if(IsVisible&&nativeWindow!=IntPtr.Zero&&physical>0&&gpu.Paint(nativeWindow,pixels,(int)Math.Round(ActualWidth*dpi.DpiScaleX),(int)Math.Round(ActualHeight*dpi.DpiScaleY),drag&&!Fixed)){
        ImageSource frame=gpu.Composited?HitShape(gpu.Look):gpu.Frame;
        if(image.Source!=frame)image.Source=frame;
        Mode=gpu.Composited?"Direct3D 11 · DXGI":"Direct3D 11";
        if(lastFrame>0)LastFrameMs=(t-lastFrame)*1000;
        lastFrame=t;completions++;
    }
    // During a drag keep the last header image so WPF can move the intact chat surface.
    if((gpu.Composited||!IsVisible)&&Portrait!=null&&(!drag||Portrait.Source==null)&&t>=nextPreview){
        nextPreview=t+1d/Math.Clamp(Budget.Rate,1,30)-.001;
        var preview=gpu.PortraitFrame(IsVisible,(int)Math.Clamp(320*s.Appearance.Plan.Scale,128,512));
        if(preview!=null&&Portrait.Source!=preview)Portrait.Source=preview;
    }
    if(!Accelerated){Mode=StaticLabel();retry=t+12;changed=true;}
    }
    if(!Accelerated&&(changed||image.Source==hitShape||image.Source==null||stillLook!=s.Appearance.Applied)){
        stillLook=s.Appearance.Applied;
        image.Source=Still(stillLook,state);completions++;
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
