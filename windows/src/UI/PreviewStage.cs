using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Miu;

// Lightweight backdrop for the sticker inspector and machines without D3D11.
sealed class PreviewStage : Border {
    internal PreviewStage(FrameworkElement portrait,double height){
        Child=portrait;Height=height;CornerRadius=new CornerRadius(14);
        portrait.HorizontalAlignment=HorizontalAlignment.Center;
        portrait.VerticalAlignment=VerticalAlignment.Center;
        SetResourceReference(BackgroundProperty,"hero");
    }
    protected override void OnDpiChanged(DpiScale oldDpi,DpiScale newDpi){
        base.OnDpiChanged(oldDpi,newDpi);InvalidateVisual();
    }
    protected override void OnRender(DrawingContext dc){
        double w=ActualWidth,h=ActualHeight;
        if(w<1||h<1||SystemParameters.HighContrast)return;
        bool dark=Material.Dark;
        var bounds=new Rect(RenderSize);
        dc.PushClip(new RectangleGeometry(bounds,14,14));
        dc.DrawRectangle(new LinearGradientBrush(Material.C(dark?"#172342":"#CADCFC"),
            Material.C(dark?"#10385B":"#C2EBFC"),15),null,bounds);
        void Glow(double x,double y,double rx,double ry,string hex){
            var color=Material.C(hex);var clear=color;clear.A=0;
            dc.DrawEllipse(new RadialGradientBrush(color,clear),null,new Point(w*x,h*y),w*rx,h*ry);
        }
        Glow(.12,.85,.56,.96,dark?"#9D6650BC":"#B6B9ADFE");
        Glow(.85,.2,.42,.75,dark?"#7C167DBC":"#B181D9FF");
        Glow(.52,.46,.42,.74,dark?"#6A4276DA":"#DFFFFFFF");
        dc.PushTransform(new ScaleTransform(w/600,h/240));
        void Light(string curve,string start,string end,string edge){
            var fill=new LinearGradientBrush(Material.C(start),Material.C(end),90);
            dc.DrawGeometry(fill,new Pen(Material.B(edge),.8),Geometry.Parse(curve));
        }
        Light("M-4,95 C100,206 340,224 604,57 L604,244 -4,244 Z",
            dark?"#4538AEFF":"#85E8FDFF",dark?"#002EB4FF":"#00D9FBFF",dark?"#4959B6EE":"#ADFFFFFF");
        Light("M-4,144 C161,67 397,276 604,141 L604,244 -4,244 Z",
            dark?"#365D79EB":"#60E6EAFF",dark?"#004171DB":"#00FFFFFF",dark?"#46528CE5":"#98FFFFFF");
        dc.Pop();
        Glow(.51,.91,.43,.11,dark?"#5A3FCCFF":"#AEFFFFFF");
        Glow(.5,1.2,.9,.44,dark?"#A8091839":"#6D86ABFC");
        var spark=Material.B(dark?"#BAD4F7FF":"#EBFFFFFF");
        foreach(var (u,v,r) in new[]{(.075,.24,1.1),(.15,.65,1.5),(.21,.36,3.8),(.27,.21,.9),(.72,.61,1.1),(.82,.26,1.4),(.875,.48,3.3),(.93,.15,.8)}){
            double x=u*w,y=v*h;
            dc.DrawEllipse(spark,null,new Point(x,y),Math.Min(r,1.5),Math.Min(r,1.5));
            if(r<2)continue;
            dc.PushTransform(new TranslateTransform(x,y));
            dc.PushTransform(new ScaleTransform(r,r));
            dc.DrawGeometry(spark,null,Geometry.Parse("M0,-1.5 Q.13,-.12 1.2,0 Q.13,.12 0,1.5 Q-.13,.12 -1.2,0 Q-.13,-.12 0,-1.5Z"));
            dc.Pop();dc.Pop();
        }
        dc.PushOpacity(.45);
        dc.DrawRectangle(GlassLight.Dither(this),null,bounds);
        dc.Pop();
        dc.Pop();
    }
}

sealed class CloudView : Grid {
    readonly Engine e;
    readonly ScrollViewer viewport;
    readonly PreviewStage fallback;
    readonly Image mirror=new(){Width=224,Height=224,Stretch=Stretch.Uniform};
    readonly Image still=new(){Width=224,Height=224,Stretch=Stretch.Uniform};
    double availableHeight=620;
    internal void ResizeFor(double available){
        availableHeight=available;
        Height=fallback.Height=Math.Min(Math.Clamp(ActualWidth/2.22,142,245),Math.Clamp(availableHeight-317,90,245));
        mirror.Width=mirror.Height=still.Width=still.Height=Height-4;
    }
    readonly Image scene=new(){Stretch=Stretch.Fill};
    RealtimePet renderer;
    double time,last,next,sample,x,y,night;
    long previewUntil;
    int frames;
    string preview="Idle";
    Point aim;
    internal bool Live=>renderer?.Presented==true;
    internal double Fps{get;private set;}
    internal string Resolution=>renderer?.Frame is {} f?$"{f.PixelWidth} × {f.PixelHeight}":"";

    internal CloudView(Engine engine,ScrollViewer scroll){
        e=engine;viewport=scroll;Height=228;
        e.Visibility.Mirror(mirror);
        RenderOptions.SetBitmapScalingMode(mirror,BitmapScalingMode.HighQuality);
        RenderOptions.SetBitmapScalingMode(still,BitmapScalingMode.HighQuality);
        RenderOptions.SetBitmapScalingMode(scene,BitmapScalingMode.HighQuality);
        fallback=new PreviewStage(mirror,228);
        Children.Add(fallback);Children.Add(scene);
        SizeChanged+=(_,_)=>{
            ResizeFor(availableHeight);
            Clip=new RectangleGeometry(new Rect(RenderSize),14,14);
        };
        MouseMove+=(_,args)=>Look(args.GetPosition(this));
        MouseLeave+=(_,_)=>aim=default;
        IsVisibleChanged+=(_,_)=>Sync();
        Unloaded+=(_,_)=>Stop();
    }
    internal void Look(Point point){
        aim=new Point(Math.Clamp(2*point.X/ActualWidth-1,-1,1),Math.Clamp(1-2*point.Y/ActualHeight,-1,1));
    }
    internal bool BasicSample {get;private set;}
    internal string StillPreview=>fallback.IsVisible&&fallback.Child==still?preview:null;
    internal void Play(string state){
        preview=state;previewUntil=Environment.TickCount64+3500;
        still.Source=null;SyncStill();
    }
    void SyncStill(){
        // Keep the desktop binding intact while the inspector shows a different action.
        if(fallback.IsVisible&&previewUntil>Environment.TickCount64){
            if(still.Source==null){
                still.Source=MiuStudio.Emergency.ActionSample(e.S.Appearance.Applied,Pet.ClipFor(preview),out bool basic);
                BasicSample=basic;
            }
            fallback.Child=still;
        }else if(fallback.Child==still){
            fallback.Child=mirror;still.Source=null;
        }
    }
    internal void Sync(){
        if(!IsVisible||!IsLoaded||Window.GetWindow(this)?.WindowState==WindowState.Minimized||!IsDescendantOf(viewport)||
            !TransformToAncestor(viewport).TransformBounds(new Rect(RenderSize)).IntersectsWith(new Rect(viewport.RenderSize))){
            Stop();return;
        }
        if(!e.Pet.Accelerated||SystemParameters.HighContrast){
            Stop(true);return;
        }
        if(renderer!=null){SyncStill();return;}
        fallback.Visibility=Visibility.Visible;
        renderer=new RealtimePet(true,e.S.Appearance);
        night=Material.Dark?1:0;
        if(renderer.Ready)CompositionTarget.Rendering+=Render;
    }
    void Stop(bool showPortrait=false){
        fallback.Visibility=showPortrait?Visibility.Visible:Visibility.Collapsed;SyncStill();
        if(renderer==null)return;
        CompositionTarget.Rendering-=Render;
        renderer.Dispose();renderer=null;
        scene.Source=null;aim=default;
        last=next=sample=frames=0;Fps=0;
    }
    void Render(object sender,EventArgs args){
        if(renderer==null||ActualWidth<48||ActualHeight<48||DisplayPower.Paused)return;
        double now=((RenderingEventArgs)args).RenderingTime.TotalSeconds;
        bool motion=BubbleMotion.Enabled;
        if(now+.0005<next)return;
        double period=1d/(motion?e.S.TargetHz(e.Pet.DisplayHz):10);
        next=Math.Max(now+.25*period,next+period);
        double dt=last==0?1d/60:Math.Clamp(now-last,0,.1);
        last=now;
        double ease=motion?1-Math.Exp(-dt*6):1;
        x+=((motion?aim.X:0)-x)*ease;y+=((motion?aim.Y:0)-y)*ease;
        night+=((Material.Dark?1:0)-night)*ease;
        if(motion)time+=dt;
        var dpi=VisualTreeHelper.GetDpi(this);
        double scale=Math.Min(e.S.Appearance.Plan.Scale*dpi.DpiScaleX,6144/ActualWidth);
        int w=(int)Math.Round(ActualWidth*scale),h=(int)Math.Round(ActualHeight*scale);
        var actor=previewUntil>Environment.TickCount64?null:e.Pet.MotionSource;
        if(actor==null){
            double remaining=(previewUntil-Environment.TickCount64)*.001;
            renderer.Motion(remaining>0?preview:"Idle",remaining>0?3.5-remaining:time,dt,
                Math.Clamp(e.S.Int("speed",100),25,200)/100d,Math.Clamp(e.S.Int("hoverAmplitude",3),0,10),x,y,false,0,motion);
        }
        if(renderer.Cabin(actor,w,h,time,x,y,night)){
            if(scene.Source!=renderer.Frame)scene.Source=renderer.Frame;
            fallback.Visibility=Visibility.Collapsed;
            if(sample==0)sample=now;else frames++;
            if(now-sample>=1){Fps=frames/(now-sample);frames=0;sample=now;}
        }else if(!renderer.Ready){
            CompositionTarget.Rendering-=Render;
            scene.Source=null;fallback.Visibility=Visibility.Visible;
        }
    }
}
