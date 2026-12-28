using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace Miu;

// Animate the visual layer only. The HWND, caret and monitor anchor keep their real coordinates.
static class BubbleMotion {
    internal static bool Enabled=>SystemParameters.ClientAreaAnimation&&!SystemParameters.HighContrast&&RenderCapability.Tier>0;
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
        target.BeginAnimation(UIElement.OpacityProperty,null);target.Opacity=.01;
        target.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(.01,1,TimeSpan.FromMilliseconds(ms)));
    }
    internal static void Open(FrameworkElement surface,ScaleTransform scale,bool resize=false){
        if(!Enabled)return;
        double maxX=5/Math.Max(320,surface.ActualWidth),maxY=5/Math.Max(240,surface.ActualHeight);
        Settle(scale,ScaleTransform.ScaleXProperty,resize?.94:.54,resize?285:405,maxX);
        Settle(scale,ScaleTransform.ScaleYProperty,resize?.9:.38,resize?315:440,maxY);
        if(!resize)Reveal(surface,145);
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
            surface.Children.Add(pearl);
        }
    }
    void PointToPet(){
        var hwnd=new WindowInteropHelper(this).Handle;
        if(hwnd==IntPtr.Zero||!PetGeometry(out var pet,out _)||!Win.GetWindowRect(hwnd,out var box))return;
        double w=box.Ri-box.L,h=box.B-box.T;
        if(w<1||h<1)return;
        double x=(pet.Left+pet.Width*.5-box.L)/w,y=(pet.Top+pet.Height*.5-box.T)/h;
        bool side=Math.Abs(x-.5)>Math.Abs(y-.5);
        double ax=side?(x<.5?0:1):Math.Clamp(x,.22,.78);
        double ay=side?Math.Clamp(y,.22,.78):(y<.5?0:1);
        surface.RenderTransformOrigin=new Point(ax,ay);
        bool visible=anchorPet?.IsVisible==true&&(x<0||x>1||y<0||y>1);
        near.Visibility=far.Visibility=visible?Visibility.Visible:Visibility.Hidden;
        void Dot(Ellipse p,double edge,double offset){
            double left=side?(ax==0?edge:Width-edge):ax*Width+offset;
            double top=side?ay*Height+offset:(ay==0?edge:Height-edge);
            p.RenderTransform=new TranslateTransform(left-p.Width/2,top-p.Height/2);
        }
        Dot(near,10,-4);Dot(far,3.6,5);
    }
    void FinishMotion(){
        Dismissing=false;
        surface.BeginAnimation(OpacityProperty,null);surface.Opacity=1;
        pop.BeginAnimation(ScaleTransform.ScaleXProperty,null);pop.BeginAnimation(ScaleTransform.ScaleYProperty,null);
    }
    void Present(){
        FinishMotion();PointToPet();BubbleMotion.Open(surface,pop);
    }
    internal void Dismiss(){
        if(!IsVisible||Dismissing)return;
        if(!BubbleMotion.Enabled||engine.Shutting){Hide();return;}
        Dismissing=true;
        void Retreat(DependencyProperty axis,double from,double end)=>pop.BeginAnimation(axis,
            new DoubleAnimation(from,end,TimeSpan.FromMilliseconds(155)){EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseIn}});
        Retreat(ScaleTransform.ScaleXProperty,pop.ScaleX,.76);
        Retreat(ScaleTransform.ScaleYProperty,pop.ScaleY,.65);
        var exit=new DoubleAnimation(surface.Opacity,0,TimeSpan.FromMilliseconds(155)){
            EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}
        };
        exit.Completed+=(_,_)=>{if(Dismissing&&IsVisible)Hide();};
        surface.BeginAnimation(OpacityProperty,exit);
    }
}