#nullable enable
using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static System.Math;

namespace MiuStudio;

public sealed class Preview : Image
{
    static Optics? thumbs;
    Optics? engine;
    static readonly ImageSource?[] icons=new ImageSource[4];
    internal int Solo=-1;
    internal static ImageSource Thumbnail(Look look,LookBook? book=null)
    {
        if(book?.Plan.Enabled==false)return Emergency.Still();
        try{
            var gpu=thumbs??=Optics.TryOpen();
            if(gpu==null)return Emergency.Still();
            gpu.Uniform.Book=book;
            gpu.Uniform.Dark=book?.Dark==true;
            gpu.Uniform.LightSlots??=new string?[8];
            var image=gpu.Frame(192,192,look,new Pose(),-1,1.02);
            image.Freeze();return image;
        }catch(Exception e)when(Optics.DeviceError(e)){Release();return Emergency.Still();}
    }
    internal static ImageSource Thumbnail(int index,LookBook? book=null)
    {
        if(icons[index]!=null)return icons[index]!;
        var frame=Thumbnail(Look.Preset(index),book);
        if(frame is WriteableBitmap)icons[index]=frame;
        return frame;
    }
    internal static void Release(){thumbs?.Dispose();thumbs=null;}
    internal bool Fallback {get;private set;}
    internal event Action? StateChanged;
    double retry,next;
    void Notice(bool fallback){
        if(Fallback==fallback)return;
        Fallback=fallback;Stretch=fallback?Stretch.Uniform:Stretch.Fill;StateChanged?.Invoke();
    }
    void Disconnect(){
        if(sharedW>0||UsingShared){
            try{
                shared.Lock();
                try{shared.SetBackBuffer(D3DResourceType.IDirect3DSurface9,IntPtr.Zero);}
                finally{shared.Unlock();}
            }catch(Exception e)when(Optics.DeviceError(e)){}
        }
        if(UsingShared)Source=null;
        sharedW=sharedH=0;unavailable=false;
        engine?.Dispose();engine=null;
    }
    internal void Protect(){
        Disconnect();Source=Emergency.Still();
        retry=clock.Elapsed.TotalSeconds+5;
        Notice(true);
    }
    internal LookBook? Book;
    internal byte[]? TempLighting;
    public Look Look {get;set;}=Look.Preset(0);
    public Look Applied {get;set;}=Look.Preset(0);
    internal bool English;
    public bool Dark {get;set;}
    public bool Reduced {get;set;}
    public bool Compare {get;set;}
    internal int Samples=Optics.Samples;
    public int Tool {get;set;}
    public int LightIndex {get;set;}
    public int Expression {get;set;}
    public double Zoom {get;set{field=Clamp(value,.4,5);ZoomChanged?.Invoke();}}=1;
    public event Action<int>? Picked;
    public event Action? LightStart,LightMoved,LightEnd,ZoomChanged;

    internal Motion Motion=new();
    internal Pose Current;
    internal bool Manual=false,CaptureFrames=false;
#if VERIFY
    sealed class CheckedSurface : D3DImage {public BitmapSource Read()=>CopyBackBuffer();}
    readonly CheckedSurface shared=new();
    internal BitmapSource Snapshot()=>shared.Read();
#else
    readonly D3DImage shared=new();
#endif
    bool unavailable;
    internal bool UsingShared=>Source==shared;
    int sharedW,sharedH;
    readonly Stopwatch clock=Stopwatch.StartNew();
    double last;
    Point start,previous;
    int action,hit;
    bool moved;
    const double Fit=.865;
    public Preview(){
        Stretch=Stretch.Fill;
        Focusable=true;
        Cursor=Cursors.Hand;
        Loaded+=(_,_)=>{CompositionTarget.Rendering+=Render;last=clock.Elapsed.TotalSeconds;next=0;};
        Unloaded+=(_,_)=>{CompositionTarget.Rendering-=Render;Disconnect();Source=null;retry=0;};
        shared.IsFrontBufferAvailableChanged+=(_,_)=>sharedW=0;
        MouseLeave+=(_,_)=>Motion.Cursor=default;
        LostMouseCapture+=(_,_)=>EndGesture();
    }
    protected override Size MeasureOverride(Size constraint)=>new(0,0);
    protected override Size ArrangeOverride(Size arrangeSize)=>arrangeSize;
    protected override void OnRender(DrawingContext dc)
    {
        // Keep the full viewport for the first live frame after a still.
        if(Stretch!=Stretch.Uniform||Source is not {Width:>0,Height:>0} still){base.OnRender(dc);return;}
        var size=RenderSize;
        double scale=Min(size.Width/still.Width,size.Height/still.Height);
        double w=still.Width*scale,h=still.Height*scale;
        dc.DrawImage(still,new Rect((size.Width-w)/2,(size.Height-h)/2,w,h));
    }
    void Render(object? sender,EventArgs e)
    {
        if(Manual || !IsVisible || Window.GetWindow(this)?.WindowState==WindowState.Minimized)return;
        double now=clock.Elapsed.TotalSeconds;
        if(Book?.Paused?.Invoke()==true||Source!=null&&(now-last<.001||now+.0005<next))return;
        int hz=Book?.MaximumHz??0;
        if(Reduced||Fallback)hz=15;
        if(hz>0)next=Max(now,next+1d/hz);
        Draw(now-last);last=now;
    }
    internal void Draw(double dt)
    {
        if(Book?.Plan.Enabled==false){if(!Fallback||Source==null)Protect();retry=0;return;}
        if(engine==null&&clock.Elapsed.TotalSeconds<retry)return;
        try{
            var r=engine??=Optics.TryOpen();
            if(r==null){Protect();return;}
            DrawFrame(r,dt);Notice(false);
        }catch(Exception e)when(Optics.DeviceError(e)){Protect();}
    }
    double PixelScale(){
        var dpi=VisualTreeHelper.GetDpi(this);
        double limit=6144/Max(1,Max(ActualWidth*dpi.DpiScaleX,ActualHeight*dpi.DpiScaleY));
        return Min(limit,Book?.Plan.Scale??1);
    }
    void DrawFrame(Optics r,double dt)
    {
        var dpi=VisualTreeHelper.GetDpi(this);
        double factor=PixelScale();
        int w=(int)Round(ActualWidth*dpi.DpiScaleX*factor),h=(int)Round(ActualHeight*dpi.DpiScaleY*factor);
        if(Min(w,h)<4)return;
        if(!Compare)Current=Motion.Tick(dt,Expression,Reduced);
        r.Solo=Compare?-1:Solo;
        r.Uniform.Book=Book;
        r.Uniform.Plan=Book?.Plan??RenderPlan.Cinema;
        r.Uniform.Dark=Dark;r.Uniform.Reduced=Reduced;
        r.Uniform.Temp=Compare?null:TempLighting;
        r.OffsetY=Min(h*.045,17*dpi.DpiScaleY*factor);
        if(!Manual && !CaptureFrames && !unavailable && shared.IsFrontBufferAvailable){
            shared.Lock();
            try{
                if(sharedW!=w||sharedH!=h){
                    shared.SetBackBuffer(D3DResourceType.IDirect3DSurface9,IntPtr.Zero);
                    IntPtr surface=r.Surface(w,h);
                    if(surface==IntPtr.Zero)unavailable=true;
                    else{
                        shared.SetBackBuffer(D3DResourceType.IDirect3DSurface9,surface);
                        sharedW=w;sharedH=h;
                    }
                }
                if(!unavailable){
                    r.Draw(w,h,Compare?Applied:Look,Current,Dark?1:0,Fit*Zoom,samples:Samples);
                    shared.AddDirtyRect(new Int32Rect(0,0,w,h));
                }
            }finally{shared.Unlock();}
            if(!unavailable){if(!UsingShared)Source=shared;return;}
        }
        var bitmap=r.Frame(w,h,Compare?Applied:Look,Current,Dark?1:0,Fit*Zoom,Source as WriteableBitmap,Samples);
        if(bitmap!=Source)Source=bitmap;
    }
    public void Blink()=>Motion.Blink();
    public void Spin()=>Motion.Spin();
    public void Bounce()=>Motion.Bounce();
    public void ResetCamera(){Zoom=1;Motion.Reset();}
    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        if(Fallback)return;
        Zoom=Clamp(Round(Zoom*Pow(1.12,e.Delta/120.0),2),.4,5);
        e.Handled=true;
    }
    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        if(e.ChangedButton!=MouseButton.Left && e.ChangedButton!=MouseButton.Right)return;
        Focus();
        start=previous=e.GetPosition(this);moved=false;
        var dpi=VisualTreeHelper.GetDpi(this);
        if(engine==null||Fallback)return;
        var factor=PixelScale();
        try{
            hit=engine.Pick((int)Round(ActualWidth*dpi.DpiScaleX*factor),(int)Round(ActualHeight*dpi.DpiScaleY*factor),
                start.X*dpi.DpiScaleX*factor,start.Y*dpi.DpiScaleY*factor,Look,Current,Fit*Zoom);
        }catch(Exception ex)when(Optics.DeviceError(ex)){Protect();return;}
        action=e.ChangedButton==MouseButton.Right || (Tool==2&&hit<0)?0:Tool;
        if(e.ClickCount==2){
            if(hit<0)ResetCamera();else if(action==2){Motion.Click();Spin();}
            return;
        }
        CaptureMouse();
        if(action==1)LightStart?.Invoke();
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        Point p=e.GetPosition(this);
        double scale=Min(ActualWidth,ActualHeight)*Fit*Zoom/2.431;
        if(scale<=0||Fallback)return;
        if(!IsMouseCaptured){
            if(Tool==2)Motion.Cursor=new Point((p.X-ActualWidth*.5)/scale,(ActualHeight*.5-p.Y)/scale);
            return;
        }
        Vector delta=p-previous,total=p-start;previous=p;
        if(!moved && total.Length<3)return;
        moved=true;
        if(action==0){Motion.Yaw+=delta.X/scale;Motion.Pitch=Clamp(Motion.Pitch-delta.Y/scale,-1.4,1.4);}
        if(action==1){
            var lamp=Look.Lights[LightIndex];
            lamp.Az=(lamp.Az+delta.X*.55+3600)%360;
            lamp.El=Clamp(lamp.El-delta.Y*.55,-90,90);
            LightMoved?.Invoke();
        }
        if(action==2)Motion.Drag=new Vector(total.X,-total.Y)/scale;
    }
    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        if(!IsMouseCaptured)return;
        ReleaseMouseCapture();
        if(!moved && hit>=0 && e.ChangedButton==MouseButton.Left){
            if(action==0)Picked?.Invoke(hit);
            if(action==2)Motion.Click();
        }
    }
    void EndGesture(){
        Motion.Drag=default;
        if(action==1)LightEnd?.Invoke();
    }
}