using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Miu;

// Animate the visual layer only. The HWND, caret and monitor anchor keep their real coordinates.
static class BubbleMotion {
    internal static bool Reduced;
    internal static bool Animate=>!Reduced&&SystemParameters.ClientAreaAnimation;
    internal static bool Enabled=>Animate&&!SystemParameters.HighContrast&&RenderCapability.Tier>0;
    internal static void Settle(ScaleTransform scale,DependencyProperty axis,double from,int duration,double overshoot) {
        var track=new DoubleAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop};
        KeyTime At(double portion)=>KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(duration*portion));
        track.KeyFrames.Add(new DiscreteDoubleKeyFrame(from,At(0)));
        track.KeyFrames.Add(new SplineDoubleKeyFrame(1+overshoot,At(.57),new KeySpline(.16,.73,.3,1)));
        track.KeyFrames.Add(new SplineDoubleKeyFrame(1-overshoot*.24,At(.8),new KeySpline(.36,0,.52,1)));
        track.KeyFrames.Add(new SplineDoubleKeyFrame(1,At(1),new KeySpline(.35,0,.54,1)));
        scale.BeginAnimation(axis,track);
    }
    static void Reveal(FrameworkElement target,int ms){
        target.Opacity=1;
        target.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(.01,1,TimeSpan.FromMilliseconds(ms)){
            EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
    }
    // Analytic damped spring, sampled by WPF at the display cadence.
    sealed class DewSpring : EasingFunctionBase {
        readonly double stretch;
        internal DewSpring(double stretch){this.stretch=stretch;EasingMode=EasingMode.EaseIn;}
        protected override Freezable CreateInstanceCore()=>new DewSpring(stretch);
        protected override double EaseInCore(double progress){
            double t=.54*progress;
            return 1-Math.Exp(-9.9*t)*(Math.Cos(18*t)+(.55+stretch)*Math.Sin(18*t));
        }
    }
    internal static void Arrive(FrameworkElement row,bool outgoing,bool compact=true){
        if(!Enabled)return;
        var scale=new ScaleTransform();var move=new TranslateTransform();
        var group=new TransformGroup();group.Children.Add(scale);group.Children.Add(move);
        row.RenderTransformOrigin=new Point(outgoing?.88:.12,compact?.93:.12);
        row.RenderTransform=group;
        DoubleAnimation Spring(double from,double to,double stretch=0)=>new(from,to,TimeSpan.FromMilliseconds(540)){
            EasingFunction=new DewSpring(stretch),FillBehavior=FillBehavior.Stop};
        scale.BeginAnimation(ScaleTransform.ScaleXProperty,Spring(compact?.84:.985,1,compact?-.56:0));
        scale.BeginAnimation(ScaleTransform.ScaleYProperty,Spring(compact?.84:.99,1,compact?.56:0));
        move.BeginAnimation(TranslateTransform.XProperty,Spring(outgoing?5:-5,0));
        move.BeginAnimation(TranslateTransform.YProperty,Spring(compact?18:9,0));
        Reveal(row,110);
    }
    internal static void Message(FrameworkElement element,bool outgoing=false,bool compact=false){
        if(!Enabled)return;
        element.RenderTransformOrigin=new Point(outgoing?.94:.06,.84);
        var group=new TransformGroup();
        var scale=new ScaleTransform();
        var rise=new TranslateTransform();
        group.Children.Add(scale);group.Children.Add(rise);element.RenderTransform=group;
        Settle(scale,ScaleTransform.ScaleXProperty,compact?.75:.96,270,compact?.018:.003);
        Settle(scale,ScaleTransform.ScaleYProperty,compact?.66:.92,305,compact?.03:.008);
        rise.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(outgoing?13:8,0,TimeSpan.FromMilliseconds(230)){
            EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop
        });
        Reveal(element,145);
    }
}

sealed partial class CompanionBubble {
    readonly Grid surface=new();
    readonly ScaleTransform pop=new();
    readonly Ellipse near=new(){Width=11,Height=11},far=new(){Width=5.5,Height=5.5};
    readonly ScaleTransform nearScale=new(),farScale=new();
    DispatcherTimer motionEnd;
    internal bool Dismissing{get;private set;}
    internal ScaleTransform ShellScale=>pop;
    void InitSurface(Grid outer){
        surface.RenderTransform=pop;
        outer.Children.Add(surface);
        var shadow=new Border{Margin=new Thickness(9),CornerRadius=frame.CornerRadius,IsHitTestVisible=false};
        shadow.SetResourceReference(Border.BackgroundProperty,"bubble");
        if(!SystemParameters.HighContrast&&RenderCapability.Tier>0)
            shadow.Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=15,ShadowDepth=2,Opacity=.24,Color=Material.C("#132541")};
        surface.Children.Add(shadow);
        frame.Margin=new Thickness(9);
        surface.Children.Add(frame);
        foreach(var pearl in new[]{near,far}){
            pearl.SetResourceReference(Shape.FillProperty,"bubble");
            pearl.SetResourceReference(Shape.StrokeProperty,"glint");
            pearl.StrokeThickness=1;pearl.IsHitTestVisible=false;
            pearl.HorizontalAlignment=HorizontalAlignment.Left;pearl.VerticalAlignment=VerticalAlignment.Top;
            pearl.RenderTransformOrigin=new Point(.5,.5);
            pearl.RenderTransform=new TransformGroup{Children={pearl==near?nearScale:farScale,new TranslateTransform()}};
            surface.Children.Add(pearl);
        }
    }
    Size dotSize;
    void PointToPet(){
        var hwnd=new WindowInteropHelper(this).Handle;
        if(hwnd==IntPtr.Zero||!PetGeometry(out var pet,out _)||!Win.GetWindowRect(hwnd,out var box))return;
        double w=box.Ri-box.L,h=box.B-box.T;
        if(w<1||h<1)return;
        double x=(pet.Left+pet.Width*.5-box.L)/w,y=(pet.Top+pet.Height*.5-box.T)/h;
        bool side=Math.Abs(x-.5)>Math.Abs(y-.5);
        double ax=side?(x<.5?0:1):Math.Clamp(x,.22,.78);
        double ay=side?Math.Clamp(y,.22,.78):(y<.5?0:1);
        var pivot=new Point(ax,ay);
        bool visible=anchorPet?.IsVisible==true&&(x<0||x>1||y<0||y>1);
        var dots=visible?Visibility.Visible:Visibility.Hidden;
        if(surface.RenderTransformOrigin==pivot&&near.Visibility==dots&&dotSize==RenderSize)return;
        dotSize=RenderSize;
        surface.RenderTransformOrigin=pivot;
        near.Visibility=far.Visibility=dots;
        void Dot(Ellipse p,double edge,double offset){
            double left=side?(ax==0?edge:Width-edge):ax*Width+offset;
            double top=side?ay*Height+offset:(ay==0?edge:Height-edge);
            var offsetXY=(TranslateTransform)((TransformGroup)p.RenderTransform).Children[1];
            offsetXY.X=left-p.Width/2;offsetXY.Y=top-p.Height/2;
        }
        Dot(near,10,-4);Dot(far,3.6,5);
    }
    // A background or occluded window may not get a compositor completion callback on time.
    void EndAfter(int milliseconds){
        motionEnd?.Stop();
        var timer=motionEnd=new DispatcherTimer(DispatcherPriority.Render,Dispatcher){
            Interval=TimeSpan.FromMilliseconds(milliseconds)
        };
        timer.Tick+=(_,_)=>{
            timer.Stop();
            if(motionEnd!=timer)return;
            if(Dismissing&&IsVisible)Hide();else FinishMotion();
        };
        timer.Start();
    }
    void FinishMotion(){
        motionEnd?.Stop();motionEnd=null;
        Dismissing=false;
        surface.BeginAnimation(OpacityProperty,null);surface.Opacity=1;
        static void Reset(ScaleTransform scale){
            scale.BeginAnimation(ScaleTransform.ScaleXProperty,null);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty,null);
        }
        Reset(pop);Reset(nearScale);Reset(farScale);
    }
    void Present(bool resize=false){
        bool reverse=Dismissing;
        double x=pop.ScaleX,y=pop.ScaleY,alpha=surface.Opacity;
        FinishMotion();PointToPet();
        if(!BubbleMotion.Enabled)return;
        bool side=surface.RenderTransformOrigin.X is 0 or 1;
        int ms=resize?245:reverse?235:320;
        // Continue from the current frame on reversal. Keep the bounce inside the shadow inset.
        void Grow(DependencyProperty axis,double value,bool along,double extent){
            double start=reverse?value:resize?(along?.946:.975):(along?.79:.89);
            double bounce=Math.Min(3.5/Math.Max(210,extent),(1-start)*.085);
            BubbleMotion.Settle(pop,axis,start,along?ms:ms-28,Math.Max(0,bounce));
        }
        Grow(ScaleTransform.ScaleXProperty,x,side,ActualWidth);
        Grow(ScaleTransform.ScaleYProperty,y,!side,ActualHeight);
        if(!resize){
            surface.BeginAnimation(OpacityProperty,new DoubleAnimation(reverse?alpha:.09,1,TimeSpan.FromMilliseconds(reverse?90:125)){
                EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
            if(!reverse&&near.Visibility==Visibility.Visible){
                void Pearl(ScaleTransform scale,int duration){
                    BubbleMotion.Settle(scale,ScaleTransform.ScaleXProperty,.35,duration,.11);
                    BubbleMotion.Settle(scale,ScaleTransform.ScaleYProperty,.35,duration,.11);
                }
                Pearl(farScale,158);Pearl(nearScale,224);
            }
        }
        EndAfter(ms+26);
    }
    internal void Dismiss(){
        if(!IsVisible||Dismissing)return;
        if(!BubbleMotion.Enabled||engine.Shutting){Hide();return;}
        Dismissing=true;
        EndAfter(158);
        bool side=surface.RenderTransformOrigin.X is 0 or 1;
        void Retreat(DependencyProperty axis,double from,bool along)=>pop.BeginAnimation(axis,
            new DoubleAnimation(from,from*(along?.84:.92),TimeSpan.FromMilliseconds(142)){
                EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseIn}});
        Retreat(ScaleTransform.ScaleXProperty,pop.ScaleX,side);
        Retreat(ScaleTransform.ScaleYProperty,pop.ScaleY,!side);
        surface.BeginAnimation(OpacityProperty,new DoubleAnimation(surface.Opacity,0,TimeSpan.FromMilliseconds(142)){
            EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}});
    }
}
