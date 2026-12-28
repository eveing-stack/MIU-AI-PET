using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace Miu;

internal sealed class ThinkingIndicator : Border {
    readonly TextBlock label=new(){Text="Thinking",VerticalAlignment=VerticalAlignment.Center,
        FontSize=14,FontWeight=FontWeights.SemiBold,Margin=new Thickness(8,0,2,0)};
    readonly TextBlock[] dots=new TextBlock[4];
    readonly TranslateTransform sweep=new();
    readonly MatrixLights lights=new();
    double began=-1;
    internal int Frames=>lights.Frames;
    internal bool Running{get;private set;}

    internal ThinkingIndicator(){
        HorizontalAlignment=HorizontalAlignment.Left;
        Visibility=Visibility.Collapsed;Margin=new Thickness(5,7,0,9);
        CornerRadius=new CornerRadius(22);Padding=new Thickness(9,5,15,5);
        BorderThickness=new Thickness(1);
        SetResourceReference(BackgroundProperty,"thoughtSurface");
        SetResourceReference(BorderBrushProperty,"thoughtEdge");
        AutomationProperties.SetName(this,label.Text);
        var row=new StackPanel{Orientation=Orientation.Horizontal};Child=row;
        row.Children.Add(lights);row.Children.Add(label);
        for(int i=0;i<dots.Length;i++){
            var dot=dots[i]=new TextBlock{Text="·",FontSize=17,FontWeight=FontWeights.Bold,
                Width=6,TextAlignment=TextAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
            dot.SetResourceReference(TextBlock.ForegroundProperty,"brand");
            row.Children.Add(dot);
        }
        Loaded+=(_,_)=>Sync();Unloaded+=(_,_)=>Stop();IsVisibleChanged+=(_,_)=>Sync();
    }
    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs args){
        base.OnPropertyChanged(args);
        if(args.Property!=BackgroundProperty||label==null)return;
        bool dark=Material.Dark;
        var ink=Material.C(dark?"#D4E4FF":"#2D4977");
        label.Foreground=SystemParameters.HighContrast?SystemColors.WindowTextBrush:
            new LinearGradientBrush(new GradientStopCollection{
                new(ink,0),new(Material.C(dark?"#94E4FF":"#1463D2"),.38),
                new(Material.C(dark?"#FFFFFF":"#5246B0"),.61),new(ink,1)},0){RelativeTransform=sweep};
        lights.InvalidateVisual();
    }
    internal void SetWaiting(bool value){
        if(value&&Visibility!=Visibility.Visible)BubbleMotion.Message(this,compact:true);
        Visibility=value?Visibility.Visible:Visibility.Collapsed;
    }
    void Sync(){
        if(!IsVisible||!IsLoaded){Stop();return;}
        if(!BubbleMotion.Enabled){
            Stop();foreach(var dot in dots)dot.Opacity=1;
            return;
        }
        if(Running)return;
        began=-1;Draw(0);Running=true;
        CompositionTarget.Rendering+=Tick;
    }
    void Stop(){
        if(Running)CompositionTarget.Rendering-=Tick;
        Running=false;
    }
    void Tick(object sender,EventArgs args){
        double now=((RenderingEventArgs)args).RenderingTime.TotalSeconds;
        if(began<0)began=now;
        Draw(now-began);
    }
    static double Ease(double v){
        double t=Math.Clamp(v,0,1);return t*t*(3-2*t);
    }
    void Draw(double seconds){
        // Four fixed slots keep the text and the surrounding conversation stationary.
        double phase=seconds%1.68;
        for(int i=0;i<dots.Length;i++)
            dots[i].Opacity=Ease((phase-.13-i*.25)/.15)*(1-Ease((phase-1.34)/.22));
        sweep.X=(seconds%2.8)/1.4-1;
        lights.Phase=seconds%2.8;lights.InvalidateVisual();
    }
    sealed class MatrixLights:FrameworkElement {
        static readonly Brush[] night=Palette("#354967","#4769D8","#52BFFF","#A5F3FF","#FFFFFF");
        static readonly Brush[] day=Palette("#C6DCF8","#91BFF9","#338AF2","#2459DF","#543EC2");
        internal int Frames{get;private set;}
        internal double Phase=.9;
        static Brush[] Palette(params string[] colors){
            var palette=new Brush[65];
            var stops=Array.ConvertAll(colors,Material.C);
            for(int i=0;i<=64;i++){
                int a=Math.Min(3,i/16);float f=(i-16*a)/16f;
                var b=new SolidColorBrush(stops[a]*(1-f)+stops[a+1]*f);b.Freeze();palette[i]=b;
            }
            return palette;
        }
        internal MatrixLights()=>Width=Height=32;
        protected override void OnRender(DrawingContext dc){
            Frames++;
            var levels=Material.Dark?night:day;
            double t=Phase*Math.Tau/2.8;
            // A bright core separates into two orbiting points with fading trails.
            double radius=3.85*Math.Pow(Math.Sin(t*.5),2);
            double angle=2*t-.5*Math.Sin(t);
            for(int y=0;y<10;y++)for(int x=0;x<10;x++){
                double dx=x-4.5,dy=y-4.5,d=Math.Sqrt(dx*dx+dy*dy);
                double arc=(angle-Math.Atan2(dy,dx)+Math.Tau)%Math.PI;
                double r=d-radius;
                double glow=Math.Exp(-r*r*.68)*(.14+.86*Math.Exp(-arc*1.25));
                double core=Math.Exp(-d*d*.48-radius*.9);
                double head=Math.Exp(-r*r*1.2-Math.Pow(Math.Min(arc,Math.PI-arc)*radius,2)*.9);
                double alpha=Math.Min(1,glow+.72*core+.57*head);
                double size=1.03+.48*alpha;
                dc.DrawEllipse(levels[(int)(alpha*64)],null,new Point(2.5+x*3,2.5+y*3),size,size);
            }
        }
    }
}
