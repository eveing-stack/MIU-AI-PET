#nullable enable
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace MiuStudio;

// A native child owns the flip-model chain. The parent handles gestures without reading screen pixels.
internal sealed class Stage : Grid, IDisposable
{
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr CreateWindowEx(int ex,string cls,string text,uint style,int x,int y,int w,int h,IntPtr parent,IntPtr menu,IntPtr module,IntPtr param);
    [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr hwnd);
    sealed class Surface : HwndHost
    {
        protected override HandleRef BuildWindowCore(HandleRef parent)=>new(this,
            CreateWindowEx(0,"STATIC","",0x58000000,0,0,2,2,parent.Handle,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero));
        protected override void DestroyWindowCore(HandleRef hwnd)=>DestroyWindow(hwnd.Handle);
    }
    readonly Surface surface=new(){IsHitTestVisible=false};
    readonly Action close;
    readonly Stopwatch time=Stopwatch.StartNew();
    readonly Preview source;
    readonly Motion motion=new();
    Optics? renderer;
    Look look;
    bool dark,twice,moved;
    double zoom=1,last;
    Point anchor,prev;
    int w,h;
    public Stage(Preview preview,Action close)
    {
        this.close=close;
        source=preview;look=source.Look.Copy();dark=source.Dark;
        motion.Yaw=source.Motion.Yaw;motion.Pitch=source.Motion.Pitch;zoom=source.Zoom;
        Background=Brushes.Transparent;
        Focusable=true;
        Children.Add(surface);
        Loaded+=(_,_)=>{
            try{
            if(surface.Handle==IntPtr.Zero)throw new InvalidOperationException("DXGI surface unavailable");
            renderer=new Optics(surface.Handle);
            renderer.Uniform.Book=source.Book;renderer.Uniform.Plan=source.Book?.Plan??RenderPlan.Cinema;
            renderer.Uniform.Reduced=source.Reduced;renderer.Solo=source.Solo;last=time.Elapsed.TotalSeconds;
            renderer.Uniform.Temp=source.TempLighting;
            Render();
            }catch(Exception ex)when(Optics.DeviceError(ex)){source.Protect();close();}
        };
        MouseDown+=(_,e)=>{Focus();anchor=prev=e.GetPosition(this);moved=false;CaptureMouse();twice=e.ClickCount==2;};
        MouseUp+=(_,e)=>{
            if(!IsMouseCaptured)return;
            Point pos=e.GetPosition(this);
            if(!moved&&(anchor-pos).Length<3){motion.Click();if(twice)motion.Spin();}
            else if(e.ChangedButton==MouseButton.Left)Pull(pos);
            ReleaseMouseCapture();
        };
        LostMouseCapture+=(_,_)=>motion.Drag=default;
        MouseWheel+=(_,e)=>zoom=Math.Clamp(zoom*Math.Pow(1.12,e.Delta/120.0),.4,5);
        MouseMove+=(_,e)=>{
            Point pos=e.GetPosition(this);
            double s=2.431/(Math.Min(ActualWidth,ActualHeight)*zoom);
            if(IsMouseCaptured){
                moved|=(pos-anchor).Length>=3;
                if(e.RightButton==MouseButtonState.Pressed){
                    motion.Yaw+=(pos.X-prev.X)*s;motion.Pitch=Math.Clamp(motion.Pitch-(pos.Y-prev.Y)*s,-1.4,1.4);
                }else if(moved)Pull(pos);
            }else motion.Cursor=new Point((pos.X-ActualWidth/2)*s,(ActualHeight/2-pos.Y)*s);
            prev=pos;
        };
    }
    void Pull(Point pos){
        double size=Math.Min(ActualWidth,ActualHeight)*zoom;
        if(size>0)motion.Pull(new Vector(pos.X-anchor.X,anchor.Y-pos.Y)*(2.431/size));
    }
    public void Dispose(){
        renderer?.Dispose();renderer=null;
        surface.Dispose();
    }
    internal void KeyPressed(KeyEventArgs e){
        if(Keyboard.Modifiers!=ModifierKeys.None)return;
        if(e.Key is Key.Escape or Key.F11)close();
        else if(e.Key==Key.D0)look=source.Look.Copy();
        else if(e.Key is >=Key.D1 and <=Key.D4)look=Look.Preset(e.Key-Key.D1);
        else if(e.Key==Key.D)dark=!dark;
        else if(e.Key==Key.R){motion.Reset();zoom=1;}
        else if(e.Key==Key.Space)motion.Spin();
        else return;
        e.Handled=true;
    }
#if VERIFY
    internal System.Windows.Media.Imaging.BitmapSource Capture(int x,int y,Look model,Pose pose,bool bg,double offset,double scale,int samples){
        renderer!.OffsetY=offset;
        try{return renderer.Frame(x,y,model,pose,bg?1:0,scale,samples:samples);}
        finally{renderer.OffsetY=0;}
    }
    internal void SimDrag(Vector drag){if(drag==default)motion.Drag=default;else motion.Pull(drag);}
    internal Action? Sample;
    internal int DisplayCounters(uint[] v)=>renderer!.DisplayCounters(v);
    internal int WidthPx=>w;
    internal int HeightPx=>h;
#endif
    void Render()
    {
        if(renderer==null)return;
        try{
        if(!IsVisible||Window.GetWindow(this)?.WindowState==WindowState.Minimized||source.Book?.Paused?.Invoke()==true){Dispatcher.InvokeAsync(async()=>{await System.Threading.Tasks.Task.Delay(200); Render();});return;}
        var dpi=VisualTreeHelper.GetDpi(this);
        var size=surface.RenderSize;
        int x=Math.Max(1,(int)Math.Round(size.Width*dpi.DpiScaleX));
        int y=Math.Max(1,(int)Math.Round(size.Height*dpi.DpiScaleY));
        w=x;h=y;
        double now=time.Elapsed.TotalSeconds;
        double rest=(source.Reduced?1d/15:source.Book?.MaximumHz>0?1d/source.Book.MaximumHz:0)-(now-last);
        if(rest>.001){
            Dispatcher.InvokeAsync(async()=>{await System.Threading.Tasks.Task.Delay((int)(rest*1000));Render();});return;
        }
        renderer.Uniform.Dark=dark;
        int ready=renderer.Draw(w,h,look,motion.Tick(now-last,source.Expression,source.Reduced,look,source.Book?.Plan.Physics??1),dark?1:0,zoom,samples:source.Samples);
#if VERIFY
        if(ready>0)Sample?.Invoke();
#endif
        last=now;
        if(ready==0){
            Dispatcher.InvokeAsync(async()=>{await System.Threading.Tasks.Task.Delay(180);Render();});
            return;
        }
        Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(Render));
        }catch(Exception ex)when(Optics.DeviceError(ex)){source.Protect();close();}
    }
}