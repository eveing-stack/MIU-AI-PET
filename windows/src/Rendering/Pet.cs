using System;using System.IO;using System.Linq;using System.Collections.Generic;using System.Threading;using System.Threading.Tasks;using System.IO.Compression;using System.Windows;using System.Windows.Controls;using System.Windows.Input;using System.Windows.Media;using System.Windows.Media.Imaging;using System.Windows.Threading;using System.Diagnostics;using System.Windows.Interop;using Forms=System.Windows.Forms;
namespace Miu {sealed class Pet:Window {readonly Store s;readonly Vault vault;readonly Action<string> action;internal readonly System.Windows.Controls.Image image=new(){Stretch=Stretch.Uniform};readonly ScaleTransform scale=new(1,1);readonly RotateTransform tilt=new();readonly TranslateTransform move=new();readonly Stopwatch watch=Stopwatch.StartNew();readonly Dictionary<string,(string state,int rank,double until)> states=new();readonly LinkedList<(string name,BitmapSource source)> cache=new();ZipArchive hd;BitmapSource atlas;string lastName="";string active="Idle";double lastTime,meterTime,lastInteraction,switchedAt;int presented,hdChanges,serial;bool decoding,drag;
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
 internal Image Portrait;
 double nextPreview;
 IntPtr nativeWindow;
 RealtimePet gpu;
 internal RealtimePet MotionSource=>IsVisible?gpu:null;
 double gazeX,gazeY,nextMouse,nextFrame;
 internal bool Accelerated=>gpu?.Ready==true;
 internal void RendererPreference(){
    serial++;lastName="";
    gpu?.Dispose();gpu=null;
    if(s.Bool("realtime3d"))gpu=new RealtimePet();
    Mode=Accelerated?"Direct3D 11":hd!=null?"HD":"Atlas";
    scale.ScaleX=scale.ScaleY=1;tilt.Angle=move.Y=0;
 }
 Point down,start;public double FPS,PoseFPS;public string State=>active;public static string ClipFor(string state)=>Clip(state);public bool Pass,Fixed;public string Error="";public string Mode="HD";public bool Dead{get;private set;} public bool EverShown;public long RenderPulse;public BitmapSource LiveFrame=>Accelerated?gpu.Snapshot():image.Source as BitmapSource;
 internal int Resolution=>gpu?.Resolution??0;
 public void RefreshRenderer(){CompositionTarget.Rendering-=Render;if(IsVisible&&!Dead)CompositionTarget.Rendering+=Render;}public Pet(Store st,Vault v,Action<string> a){s=st;vault=v;action=a;Sounds=new PetSounds(s);Title=Words.T("MIU AI PET · 悬浮伙伴");WindowStyle=WindowStyle.None;AllowsTransparency=true;Background=Brushes.Transparent;ResizeMode=ResizeMode.NoResize;ShowInTaskbar=false;Topmost=s.Bool("top");UseLayoutRounding=true;SnapsToDevicePixels=true;image.SnapsToDevicePixels=true;Content=image;var group=new TransformGroup();group.Children.Add(scale);group.Children.Add(tilt);group.Children.Add(move);image.RenderTransformOrigin=new Point(.5,.5);image.RenderTransform=group;RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);using(var f=File.OpenRead(v.Asset("assets/character/atlas.png")))atlas=Read(f);try{hd=ZipFile.OpenRead(v.Asset("assets/character/hd-frames.zip"));}catch(IOException){Mode="原生图集回退";}image.Source=Crop(0,0);RendererPreference();ApplySize();var area=SystemParameters.WorkArea;Left=double.TryParse(s.Get("x"),out var x)&&double.IsFinite(x)&&Math.Abs(x)<100000?x:area.Right-Width-26;Top=double.TryParse(s.Get("y"),out var y)&&double.IsFinite(y)&&Math.Abs(y)<100000?y:area.Bottom-Height-18;MouseEnter+=(_,_)=>{if(active!="Sleep"){Interact();Set("hover","Curious",6,1.1);}};
 MouseLeftButtonDown+=(_,ev)=>{
    openBubble.Stop();wasAsleep=active=="Sleep"||states.TryGetValue("manual",out var sleep)&&sleep.state=="Sleep";
    down=PointToScreen(ev.GetPosition(this));start=new Point(Left,Top);drag=false;CaptureMouse();
 };
 MouseMove+=(_,ev)=>{
    if(!IsMouseCaptured&&ev.LeftButton==MouseButtonState.Released)Stroke(ev.GetPosition(this));
    if(!IsMouseCaptured||ev.LeftButton!=MouseButtonState.Pressed)return;
    var now=PointToScreen(ev.GetPosition(this));var delta=now-down;
    var dpi=VisualTreeHelper.GetDpi(this);
    if(!drag&&delta.Length>5*dpi.DpiScaleX){drag=true;Interact();taps=0;}
    if(drag&&!Fixed){Left=start.X+delta.X/dpi.DpiScaleX;Top=start.Y+delta.Y/dpi.DpiScaleY;Set("drag","Relaxed",11,.2);}
 };
 MouseLeftButtonUp+=(_,ev)=>{
    if(!IsMouseCaptured)return;
    bool moved=drag;drag=false;ReleaseMouseCapture();
    if(moved){if(!Fixed){ScreenClamp(true);SavePos();}return;}
    Tap(wasAsleep,watch.Elapsed.TotalSeconds);
 };
 openBubble.Tick+=(_,_)=>{openBubble.Stop();if(!Dead&&IsVisible&&!IsMouseCaptured)action("bubble");};
 LostMouseCapture+=(_,_)=>drag=false;
 MouseRightButtonUp+=(_,_)=>{openBubble.Stop();Sounds.Play("Menu");Interact();action("menu");};
 IsVisibleChanged+=(o,e)=>{if(!IsVisible){Sounds.Stop();openBubble.Stop();}RefreshRenderer();};
 Closed+=(o,e)=>{Dead=true;openBubble.Stop();Sounds.Dispose();CompositionTarget.Rendering-=Render;gpu?.Dispose();SavePos();lock(cache){hd?.Dispose();hd=null;}};}
 readonly DispatcherTimer openBubble=new(){Interval=TimeSpan.FromMilliseconds(310)};
 bool wasAsleep;
 int taps,expression;
 double lastTap=-1;
 static readonly string[] expressions={"Happy","Wink","Curious","Surprised","Greeting"};
 internal string Tap(bool wake,double now){
    Interact();openBubble.Stop();
    taps=wake||now-lastTap>.31?1:taps+1;lastTap=now;
    string reaction=wake?"WakeUp":taps switch{1=>expressions[expression++%expressions.Length],2=>"Greeting",3=>"Excited",_=>taps%2==0?"Wink":"Happy"};
    states.Remove("wake");Set("touch",reaction,12,wake?2.2:taps>=3?2.4:1.6);
    Sounds.Play(wake?"WakeUp":taps==1?"Tap":reaction);
    if(!wake&&taps==1)openBubble.Start();
    return reaction;
 }
 void SavePos(){s.S["x"]=Left;s.S["y"]=Top;}public void ApplySize(){double size=Math.Clamp(s.Int("size",100),40,500)/100d;Width=220*size;Height=240*size;}public void ScreenClamp(bool snap){var h=new WindowInteropHelper(this).Handle;if(h==IntPtr.Zero)return;var screens=Forms.Screen.AllScreens;var current=Forms.Screen.FromHandle(h);var rect=current.WorkingArea;var dpi=VisualTreeHelper.GetDpi(this);var loc=PointToScreen(new Point(0,0));if(!screens.Any(sc=>sc.WorkingArea.IntersectsWith(new System.Drawing.Rectangle((int)loc.X,(int)loc.Y,(int)(Width*dpi.DpiScaleX),(int)(Height*dpi.DpiScaleY))))){Left=SystemParameters.WorkArea.Right-Width;Top=SystemParameters.WorkArea.Bottom-Height;}if(snap&&s.Bool("snap")){if(Math.Abs(loc.X-rect.Left)<30)Left+=(rect.Left-loc.X)/dpi.DpiScaleX;else if(Math.Abs(loc.X+Width*dpi.DpiScaleX-rect.Right)<30)Left+=(rect.Right-loc.X)/dpi.DpiScaleX-Width;}}public void NextScreen(){var h=new WindowInteropHelper(this).Handle;var screens=Forms.Screen.AllScreens;var other=screens[(Array.FindIndex(screens,x=>x.DeviceName==Forms.Screen.FromHandle(h).DeviceName)+1)%screens.Length];var r=other.WorkingArea;Win.MoveWindow(h,r.Left+30,r.Top+50,(int)(Width*VisualTreeHelper.GetDpi(this).DpiScaleX),(int)(Height*VisualTreeHelper.GetDpi(this).DpiScaleY),true);SavePos();}public void Through(bool on){var h=new WindowInteropHelper(this).Handle;Win.SetStyle(h,-20,new IntPtr(on?Win.GetStyle(h,-20).ToInt64()|0x20:Win.GetStyle(h,-20).ToInt64()&~0x20L));Pass=on;}public void Set(string channel,string state,int rank,double seconds){if(!U.States.Contains(state))return;if(seconds<=0)states.Remove(channel);else{
    states[channel]=(state,rank,watch.Elapsed.TotalSeconds+seconds);
    if(channel=="preview")Sounds.Play(state);
 }}static BitmapSource Read(Stream st){var im=new BitmapImage();im.BeginInit();im.CacheOption=BitmapCacheOption.OnLoad;im.StreamSource=st;im.EndInit();var b=new WriteableBitmap(im);b.Freeze();return b;}BitmapSource Crop(int row,int col){var b=new CroppedBitmap(atlas,new Int32Rect(col*192,row*208,192,208));b.Freeze();return b;}
 static string Clip(string state)=>state switch{"Happy"=>"happy","Excited"=>"excited","Thinking" or "Seeing" or "Confused"=>"thinking","Listening" or "Waiting"=>"waiting","Speaking" or "Greeting"=>"greeting","Working" or "Searching"=>"working","Sleep"=>"sleep","WakeUp"=>"wake-up","Surprised" or "Curious"=>"surprised","Angry"=>"angry","Sad" or "Failed"=>"failed","Success"=>"success","Wink"=>"wink","Relaxed"=>"deep-idle",_=>"idle"};readonly Dictionary<string,int> counts=new();async void Fetch(string name,string clip,int frame,int token){decoding=true;try{var bmp=await Task.Run(()=>{lock(cache){if(hd==null)return null;if(!counts.TryGetValue(clip,out int count))counts[clip]=count=hd.Entries.Count(e=>e.FullName.StartsWith(clip+"/",StringComparison.Ordinal));var entry=hd.GetEntry(clip+"/"+(frame%Math.Max(count,1)).ToString("D4")+".png");if(entry==null)return null;var item=cache.FirstOrDefault(x=>x.name==entry.FullName);if(item.source!=null)return item.source;using var st=entry.Open();using var mem=new MemoryStream((int)entry.Length);st.CopyTo(mem);mem.Position=0;var im=Read(mem);cache.AddLast((entry.FullName,im));while(cache.Count>12)cache.RemoveFirst();return im;}});if(!Dead&&bmp!=null&&token==serial){if(image.Source!=bmp)hdChanges++;image.Source=bmp;lastName=name;}}catch(Exception e)when(e is IOException or NotSupportedException or InvalidOperationException){Error=e.Message;}finally{decoding=false;}}
 void Render(object o,EventArgs e){RenderPulse=Environment.TickCount64;double t=watch.Elapsed.TotalSeconds;int fps=Math.Clamp(s.Int("fps",144),15,160);if((active=="Sleep"&&!Accelerated)||!BubbleMotion.Animate)fps=Math.Min(fps,20);if(t+.001<nextFrame)return;nextFrame=Math.Max(t+.25/fps,nextFrame+1d/fps);foreach(var k in states.Where(v=>v.Value.until<t).Select(v=>v.Key).ToArray())states.Remove(k);var state=states.Count==0?(t-lastInteraction>=60*Math.Clamp(s.Int("sleep",10),1,240)?"Sleep":"Idle"):states.Values.OrderByDescending(v=>v.rank).First().state;if(state!=active){
    active=state;switchedAt=t;serial++;
 }var phase=(t-switchedAt)*Math.Clamp(s.Int("speed",100),25,200)/100d;if(Accelerated){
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
    gpu.Motion(state,phase,t-lastTime,speed,Math.Clamp(s.Int("hoverAmplitude",3),0,10),
        gazeX,gazeY,drag,Left,BubbleMotion.Animate,Top);
    lastTime=t;
    var dpi=VisualTreeHelper.GetDpi(this);
    int physical=(int)Math.Ceiling(Math.Min(ActualWidth*dpi.DpiScaleX,ActualHeight*dpi.DpiScaleY));
    // Compact sizes benefit from extra samples. At large sizes resolve directly to the display pixel grid.
    int pixels=Math.Clamp(Math.Max(physical,Math.Min(512,(int)Math.Ceiling(physical*1.5/8)*8)),256,6144);
    if(nativeWindow==IntPtr.Zero)nativeWindow=new WindowInteropHelper(this).Handle;
    if(gpu.Paint(nativeWindow,pixels,(int)Math.Round(ActualWidth*dpi.DpiScaleX),(int)Math.Round(ActualHeight*dpi.DpiScaleY))){
        ImageSource frame=gpu.Composited?hitShape:gpu.Frame;
        if(image.Source!=frame)image.Source=frame;
        Mode=gpu.Composited?"Direct3D 11 · DXGI":"Direct3D 11";
        hdChanges++;
    }
    if(gpu.Composited&&Portrait!=null&&t>=nextPreview){
        nextPreview=t+1d/60-.0015;
        if(gpu.Draw(384))Portrait.Source=gpu.Frame;
    }
    if(!Accelerated){Mode=hd!=null?"HD":"Atlas";lastName="";}
 }else{
 var clip=Clip(state);int f=(int)(phase*60);string name=clip+f;if(hd!=null&&name!=lastName&&!decoding)Fetch(name,clip,f,serial);else if(hd==null&&name!=lastName){int row=active switch{"Working"=>7,"Failed"=>5,"Greeting"=>3,"Success"=>4,"Waiting"=>6,"Thinking"=>8,_=>0};image.Source=Crop(row,(int)(phase*5)%4);lastName=name;hdChanges++;}double smooth=1-Math.Exp(-Math.Min(.15,t-lastTime)*9);lastTime=t;double wob=active=="Angry"?Math.Sin(t*17)*2:Math.Sin(t*1.7)*1.1;tilt.Angle+=(wob-tilt.Angle)*smooth;move.Y+=((active=="Sad"?3:active is "Happy" or "Success"?-Math.Abs(Math.Sin(t*5))*6:Math.Sin(t*1.65)*Math.Clamp(s.Int("hoverAmplitude",2),0,10))-move.Y)*smooth;double sc=active=="Speaking"?1+.009*Math.Sin(t*8):1;scale.ScaleX=scale.ScaleY=sc;}
 if(Portrait!=null&&image.Source!=hitShape&&Portrait.Source!=image.Source)Portrait.Source=image.Source;
 presented++;if(t-meterTime>=1){FPS=presented/(t-meterTime);PoseFPS=hdChanges/(t-meterTime);DisplayHz=RefreshRate();presented=hdChanges=0;meterTime=t;}}
}}

