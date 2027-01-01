using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Miu;

// Draw underneath the native document so a moving reflection never blurs its text.
internal sealed class DewBubble : Border {
    readonly bool mine;
    readonly TranslateTransform drift=new(), pointer=new();
    readonly TransformGroup light=new();

    internal DewBubble(MessageReader reader,bool outgoing,double dpi,bool compact=false,FrameworkElement media=null){
        mine=outgoing;
        if(media==null)Child=reader;
        else{
            var content=new StackPanel();
            content.Children.Add(media);content.Children.Add(reader);
            Child=content;
        }
        CornerRadius=mine?new(17,17,7,17):new(17,17,17,7);
        Padding=compact?new(9,7,9,7):new(13,10,13,10);
        if(!compact){reader.FontSize=reader.Document.FontSize=15;reader.Document.LineHeight=23;}
        reader.FitBubble(dpi);
        if(media!=null){
            reader.MaxWidth=Math.Min(reader.MaxWidth,compact?242:338);
            reader.HorizontalAlignment=HorizontalAlignment.Left;
        }
        SetResourceReference(BackgroundProperty,mine?"dewOut":"dewIn");
        SetResourceReference(BorderBrushProperty,"dewEdge");
        light.Children.Add(drift);light.Children.Add(pointer);
        // A clipped row is still IsVisible in WPF. Only the hovered highlight needs a clock.
        MouseEnter+=(_,_)=>Animate();
        MouseLeave+=(_,_)=>Animate();
        Unloaded+=(_,_)=>drift.BeginAnimation(TranslateTransform.XProperty,null);
    }

    void Animate(){
        if(!IsMouseOver||!IsVisible||!BubbleMotion.Enabled){
            drift.BeginAnimation(TranslateTransform.XProperty,null);
            return;
        }
        drift.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(mine?-.32:.32,mine?.32:-.32,
            TimeSpan.FromSeconds(mine?3.6:4.1)){
            EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut},
            AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever
        });
    }

    protected override void OnMouseMove(MouseEventArgs e){
        base.OnMouseMove(e);
        if(!BubbleMotion.Enabled||ActualWidth<1)return;
        double offset=(e.GetPosition(this).X/ActualWidth-.5)*.42;
        if(Math.Abs(offset-pointer.X)>.012)Material.Glide(pointer,TranslateTransform.XProperty,offset,135);
    }
    protected override void OnMouseLeave(MouseEventArgs e){
        base.OnMouseLeave(e);
        Material.Glide(pointer,TranslateTransform.XProperty,0,380);
    }

    StreamGeometry Outline(double inset){
        var path=new StreamGeometry();
        double x=ActualWidth-inset,y=ActualHeight-inset;
        double r=Math.Min(CornerRadius.TopLeft-inset,Math.Min(x-inset,y-inset)/2);
        double left=Math.Min(r,CornerRadius.BottomLeft-inset),right=Math.Min(r,CornerRadius.BottomRight-inset);
        using(var g=path.Open()){
            void Line(double a,double b)=>g.LineTo(new(a,b),true,false);
            void Turn(double a,double b,double radius)=>g.ArcTo(new(a,b),new(radius,radius),0,false,SweepDirection.Clockwise,true,false);
            g.BeginFigure(new(inset+r,inset),true,true);
            Line(x-r,inset); Turn(x,inset+r,r);
            Line(x,y-right); Turn(x-right,y,right);
            Line(inset+left,y); Turn(inset,y-left,left);
            Line(inset,inset+r); Turn(inset+r,inset,r);
        }
        path.Freeze();return path;
    }

    protected override void OnRender(DrawingContext dc){
        if(SystemParameters.HighContrast||ActualWidth<12||ActualHeight<12){base.OnRender(dc);return;}
        bool dark=Material.Dark;
        var face=Outline(.5);
        // A soft contact shadow without an off-screen bitmap of the whole conversation.
        dc.PushTransform(new TranslateTransform(0,2.1));
        var tint=dark?Color.FromRgb(4,12,24):Color.FromRgb(36,94,168);
        for(int i=1;i<=4;i++){
            tint.A=(byte)((dark?5:mine?4:3)*(5-i));
            dc.DrawGeometry(null,new Pen(new SolidColorBrush(tint),i*i*.62),face);
        }
        dc.Pop();
        dc.DrawGeometry(Background,null,face);
        void Glow(double y,double width,double height,Color color){
            var center=new Point(.5,y);
            var fill=new RadialGradientBrush(color,Color.FromArgb(0,color.R,color.G,color.B)){
                Center=center,GradientOrigin=center,RadiusX=width,RadiusY=height,RelativeTransform=light
            };
            dc.DrawGeometry(fill,null,face);
        }
        double h=ActualHeight,w=ActualWidth;
        Glow(0,.66,Math.Min(.74,74/h),Color.FromArgb((byte)(dark?38:mine?135:90),255,255,255));
        Glow(1,.53,Math.Min(.68,64/h),Color.FromArgb((byte)(dark?32:mine?87:46),113,220,255));
        var inner=Outline(2.4);
        var shade=new SolidColorBrush(Color.FromArgb((byte)(dark?11:mine?10:6),81,146,225));
        dc.DrawGeometry(null,new Pen(shade,4.6),inner);
        dc.DrawGeometry(null,new Pen(shade,2.4),inner);
        dc.DrawGeometry(null,new Pen(BorderBrush,1),face);
        Glow(1-1.7/h,Math.Min(.23,30/w),2.1/h,Color.FromArgb((byte)(dark?85:200),241,255,255));
        Glow(1.3/h,Math.Min(.19,24/w),1.65/h,Color.FromArgb((byte)(dark?92:224),255,255,255));
    }
}
