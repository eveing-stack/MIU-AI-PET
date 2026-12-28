using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Miu;

// A closed-form underdamped spring keeps the same response across refresh rates.
internal struct DropSpring
{
    internal double Position;
    double speed;
    internal void Advance(double target,double dt)
    {
        const double drag=15,frequency=26;
        double x=Position-target, q=(speed+drag*x)/frequency;
        double envelope=Math.Exp(-drag*dt),s=Math.Sin(frequency*dt),c=Math.Cos(frequency*dt);
        double next=(x*c+q*s)*envelope;
        speed=frequency*(q*c-x*s)*envelope-drag*next;
        Position=target+next;
    }
}

// Discrete keyboard and automation values, continuous pointer feedback.
internal sealed class EffortSlider : Slider
{
    static readonly DependencyProperty TravelProperty=DependencyProperty.Register("Travel",typeof(double),typeof(EffortSlider),
        new FrameworkPropertyMetadata(4d,FrameworkPropertyMetadataOptions.AffectsRender));
    readonly EffortWater water=new();
    internal event Action<int> Commit;
    DropSpring stretch,tilt,contact;
    double time,previous,full,release=-2,lit=-2,offset;
    bool dragging,ready;
    ScrollViewer viewport;
    double Travel=>(double)GetValue(TravelProperty);

    internal EffortSlider(int index){
        OverridesDefaultStyle=true;Template=null;Minimum=0;Maximum=4;SmallChange=LargeChange=TickFrequency=1;
        Height=80;Cursor=Cursors.Hand;IsSnapToTickEnabled=true;Focusable=true;ClipToBounds=true;
        SetResourceReference(FocusVisualStyleProperty,"keyFocus");
        SetResourceReference(BackgroundProperty,"tint");
        AutomationProperties.SetName(this,WorkView.L("思考强度","Reasoning effort"));
        AutomationProperties.SetHelpText(this,WorkView.L("点击或拖动滑块，左右键调整档位。","Click or drag the slider, or use the arrow keys."));
        Value=index;SetValue(TravelProperty,(double)index);previous=index;full=index==4?1:0;ready=true;
        IsVisibleChanged+=(_,_)=>Sync();
        Loaded+=(_,_)=>{
            for(var p=VisualTreeHelper.GetParent(this);p!=null;p=VisualTreeHelper.GetParent(p)){
                if(p is ScrollViewer scroller){viewport=scroller;viewport.ScrollChanged+=Scrolled;break;}
            }
            Sync();
        };
        Unloaded+=(_,_)=>{
            if(viewport!=null)viewport.ScrollChanged-=Scrolled;
            viewport=null;Animate(false);
        };
    }
    void Scrolled(object sender,ScrollChangedEventArgs e)=>Sync();
    void Sync()=>Animate(IsVisible&&(viewport==null||IsDescendantOf(viewport)&&
        TransformToAncestor(viewport).TransformBounds(new Rect(RenderSize)).IntersectsWith(new Rect(viewport.RenderSize))));
    void Animate(bool visible){
        CompositionTarget.Rendering-=Frame;
        if(IsLoaded&&visible&&BubbleMotion.Enabled)CompositionTarget.Rendering+=Frame;
    }
    void Frame(object sender,EventArgs args){
        if(Window.GetWindow(this)?.WindowState==WindowState.Minimized)return;
        Advance(((RenderingEventArgs)args).RenderingTime.TotalSeconds);
    }
    void Advance(double now){
        if(now<=time)return;
        double dt=Math.Min(.1,now-time);time=now;
        double pos=Travel;
        double motion=Math.Clamp((pos-previous)*ActualWidth/(5*dt*960),-1,1);
        previous=pos;
        tilt.Advance(motion,dt);stretch.Advance(Math.Abs(motion),dt);
        contact.Advance(dragging?2.9:IsMouseOver?1.25:0,dt);
        double goal=Value==4&&Travel>3.63?1:0;
        full=goal+(full-goal)*Math.Exp(-dt*14);
        InvalidateVisual();
    }
    void Settle(){
        double start=Travel;
        BeginAnimation(TravelProperty,null);
        SetValue(TravelProperty,Value);
        if(!BubbleMotion.Enabled){full=Value==4?1:0;InvalidateVisual();return;}
        release=time;if(Value==4)lit=time;
        if(Math.Abs(start-Value)>.001)
            BeginAnimation(TravelProperty,new DoubleAnimation(start,Value,TimeSpan.FromMilliseconds(240)){
                EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
    }
    protected override void OnValueChanged(double oldValue,double newValue){
        base.OnValueChanged(oldValue,newValue);
        if(!ready||dragging)return;
        Settle();Commit?.Invoke((int)newValue);
    }
    double At(Point p)=>p.X/Math.Max(1,ActualWidth)*5-.5;
    protected override void OnPreviewMouseLeftButtonDown(MouseButtonEventArgs e){
        e.Handled=true;Focus();if(!CaptureMouse())return;
        double hit=At(e.GetPosition(this));
        dragging=true;offset=Math.Abs(hit-Travel)*ActualWidth/5<22?Travel-hit:0;
    }
    protected override void OnMouseMove(MouseEventArgs e){
        if(!dragging)return;
        MoveTo(e.GetPosition(this));e.Handled=true;
    }
    void MoveTo(Point point){
        double pos=Math.Clamp(At(point)+offset,0,4);
        if(HasAnimatedProperties)BeginAnimation(TravelProperty,null);
        SetValue(TravelProperty,pos);Value=Math.Round(pos);
    }
    protected override void OnPreviewMouseLeftButtonUp(MouseButtonEventArgs e){
        if(!dragging)return;
        Value=Math.Round(Math.Clamp(At(e.GetPosition(this))+offset,0,4));ReleaseMouseCapture();e.Handled=true;
    }
    protected override void OnLostMouseCapture(MouseEventArgs e){
        base.OnLostMouseCapture(e);
        if(!dragging)return;
        dragging=false;Settle();Commit?.Invoke((int)Value);
    }
    protected override void OnRender(DrawingContext dc){
        if(ActualWidth<80)return;
        dc.DrawRectangle(Brushes.Transparent,null,new Rect(RenderSize));
        if(SystemParameters.HighContrast){
            double step=ActualWidth/5,y=ActualHeight*.5;
            dc.DrawRoundedRectangle(SystemColors.GrayTextBrush,null,new Rect(step*.5,y-2,4*step,4),2,2);
            for(int i=0;i<5;i++)dc.DrawEllipse(SystemColors.WindowTextBrush,null,new Point(step*(i+.5),y),4,4);
            dc.DrawEllipse(SystemColors.HighlightBrush,new Pen(SystemColors.WindowTextBrush,2),new Point(step*(Travel+.5),y),15,15);
            return;
        }
        double age=time-release;
        double ripple=age is >=0 and <.72?Math.Sin(age*21)*Math.Exp(-age*6.4):0;
        water.Draw(dc,RenderSize,VisualTreeHelper.GetDpi(this).PixelsPerDip,Travel,time,full,ripple,
            contact.Position,tilt.Position,stretch.Position,time-lit);
    }
}
