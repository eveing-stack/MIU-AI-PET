using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace Miu;

// Each group has a single background. Moving it never changes the layout or the hit targets.
sealed class ChoiceTrack : Grid {
    readonly TranslateTransform offset=new();
    readonly ScaleTransform stretch=new();
    readonly Border glass;
    internal Button Current {get;private set;}
    internal Rect Bounds=>new(offset.X,offset.Y,glass.Width*stretch.ScaleX,glass.Height);

    internal ChoiceTrack(StackPanel items){
        bool sidebar=items.Orientation==Orientation.Vertical;
        var layer=new Canvas{IsHitTestVisible=false};
        glass=new Border{
            CornerRadius=new CornerRadius(sidebar?10:11),BorderThickness=new Thickness(sidebar?0:1),
            RenderTransform=new TransformGroup{Children={stretch,offset}},
            Opacity=0,Width=0,Height=0
        };
        glass.SetResourceReference(Border.BackgroundProperty,sidebar?"navHighlight":"choiceGlass");
        glass.SetResourceReference(Border.BorderBrushProperty,"choiceEdge");
        if(!sidebar&&!SystemParameters.HighContrast&&RenderCapability.Tier>0)
            glass.Effect=new DropShadowEffect{BlurRadius=10,ShadowDepth=1.8,Direction=270,Opacity=.14,Color=Material.C("#264578")};
        layer.Children.Add(glass);
        Children.Add(layer);
        Children.Add(items);
        Loaded+=(_,_)=>Place(false);
        SizeChanged+=(_,_)=>Place(false);
    }

    internal void Select(Button target){
        if(Current==target)return;
        if(Current!=null){
            AutomationProperties.SetItemStatus(Current,"");
            Current.Loaded-=Ready;
        }
        bool animate=Current!=null&&glass.Opacity>0;
        Current=target;
        if(target==null){glass.Opacity=0;return;}
        AutomationProperties.SetItemStatus(target,Words.English?"Selected":"已选中");
        target.Loaded+=Ready;
        if(target.IsLoaded)Place(animate);
    }
    void Ready(object sender,RoutedEventArgs args)=>Place(false);

    void Place(bool animate){
        var b=Current;
        if(b==null||!b.IsVisible||b.ActualWidth<1||!IsAncestorOf(b))return;
        var p=b.TranslatePoint(new Point(),this);
        double startWidth=glass.Width*stretch.ScaleX;
        glass.Width=b.ActualWidth;glass.Height=b.ActualHeight;
        int ms=animate?Math.Clamp(235+(int)(Math.Abs(offset.Y-p.Y)*.22),235,285):0;
        Material.Glide(offset,TranslateTransform.XProperty,p.X,ms);
        Material.Glide(offset,TranslateTransform.YProperty,p.Y,ms);
        stretch.BeginAnimation(ScaleTransform.ScaleXProperty,null);
        stretch.ScaleX=animate?startWidth/glass.Width:1;
        Material.Glide(stretch,ScaleTransform.ScaleXProperty,1,ms);
        glass.Opacity=1;
        if(b.Parent is StackPanel {Orientation:Orientation.Horizontal})b.BringIntoView();
    }
}

sealed class MoodChoice {
    readonly Button button;
    readonly TextBlock label;
    readonly Ellipse glow;
    readonly Border check;
    readonly ScaleTransform zoom=new(),pulse=new();
    readonly TranslateTransform lift=new();
    bool selected,over;

    internal MoodChoice(Button button,Image image,TextBlock label){
        this.button=button;this.label=label;
        var portrait=new Grid{Width=66,Height=61,IsHitTestVisible=false};
        glow=new Ellipse{Width=61,Height=61,Opacity=0};
        glow.SetResourceReference(Shape.FillProperty,"moodHalo");
        portrait.Children.Add(glow);
        image.RenderTransformOrigin=new Point(.5,.7);
        image.RenderTransform=new TransformGroup{Children={zoom,lift}};
        portrait.Children.Add(image);
        var tick=new Path{Data=Geometry.Parse("M1,4.5 L3.6,7 L8.8,1.7"),StrokeThickness=1.6,
            StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round,
            Width=10,Height=9,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        tick.SetResourceReference(Shape.StrokeProperty,"onBrand");
        check=new Border{Width=17,Height=17,CornerRadius=new CornerRadius(9),BorderThickness=new Thickness(1.4),
            HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom,
            Margin=new Thickness(0,0,1,3),Opacity=0,Child=tick,RenderTransformOrigin=new Point(.5,.5),RenderTransform=pulse};
        check.SetResourceReference(Border.BackgroundProperty,"brand");
        check.SetResourceReference(Border.BorderBrushProperty,"field");
        portrait.Children.Add(check);
        button.Content=new StackPanel{Children={portrait,label}};
        button.MouseEnter+=(_,_)=>{over=true;Update(false);};
        button.MouseLeave+=(_,_)=>{over=false;Update(false);};
        button.Click+=(_,_)=>{if(selected)Pop();};
    }
    internal void Mark(bool on){
        if(selected==on)return;
        selected=on;
        AutomationProperties.SetItemStatus(button,on?Words.English?"Selected":"已选中":"");
        label.SetResourceReference(TextBlock.ForegroundProperty,on?"brand":"secondary");
        label.FontWeight=on?FontWeights.SemiBold:FontWeights.Normal;
        Update(on);
    }
    void Update(bool enter){
        int ms=button.IsLoaded?(over?155:210):0;
        Material.Glide(glow,UIElement.OpacityProperty,selected?1:over?.52:0,ms);
        Material.Glide(check,UIElement.OpacityProperty,selected?1:0,selected?ms:100);
        double z=over?1.11:selected?1.06:1;
        Material.Glide(zoom,ScaleTransform.ScaleXProperty,z,ms);
        Material.Glide(zoom,ScaleTransform.ScaleYProperty,z,ms);
        Material.Glide(lift,TranslateTransform.YProperty,over?-2.8:selected?-1:0,ms);
        if(enter&&button.IsLoaded&&BubbleMotion.Enabled) {
            BubbleMotion.Settle(pulse,ScaleTransform.ScaleXProperty,.45,285,.12);
            BubbleMotion.Settle(pulse,ScaleTransform.ScaleYProperty,.45,285,.12);
        }
    }
    void Pop(){
        if(!BubbleMotion.Enabled)return;
        double y=over?-2.8:-1;
        var jump=new DoubleAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop};
        jump.KeyFrames.Add(new DiscreteDoubleKeyFrame(lift.Y,TimeSpan.Zero));
        jump.KeyFrames.Add(new SplineDoubleKeyFrame(y+1.7,TimeSpan.FromMilliseconds(56),new KeySpline(.2,.4,.6,1)));
        jump.KeyFrames.Add(new SplineDoubleKeyFrame(y-3.5,TimeSpan.FromMilliseconds(175),new KeySpline(.12,.78,.32,1)));
        jump.KeyFrames.Add(new SplineDoubleKeyFrame(y,TimeSpan.FromMilliseconds(345),new KeySpline(.32,0,.35,1)));
        lift.BeginAnimation(TranslateTransform.YProperty,jump);
    }
}
