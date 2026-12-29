using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace MiuStudio;

public partial class Studio
{
    public void SetLight(double az, double el)
    {
        bool single = before == null;
        if (single) BeginEdit();
        Light.Az = (az % 360 + 360) % 360;
        Light.El = Math.Clamp(el, -90, 90);
        if (single) EndEdit(); else SyncValues();
    }

    private FrameworkElement Orb()
    {
        const int size = 248;
        const double radius = 75;
        var texture = new WriteableBitmap(size,size,96,96,PixelFormats.Bgra32,null);
        var pixels = new int[size*size];
        var surface = new Image { Source=texture,Width=radius*2,Height=radius*2,IsHitTestVisible=false };
        var area = new Grid { Width=178,Height=168,HorizontalAlignment=HorizontalAlignment.Center,Cursor=Cursors.Hand,Focusable=true,
            Background=Brush("#00000000"),ToolTip=L("拖动改变方向，单击定位。Shift + 单击选择背面。方向键微调。",
                "Drag to rotate or click to aim. Shift-click for the far side. Use arrow keys to nudge.") };
        AutomationProperties.SetName(area,L("三维光照球","3D light direction"));
        area.FocusVisualStyle=(Style)Resources["focusRing"];
        area.Children.Add(surface);
        var grid = new Canvas { Width=radius*2,Height=radius*2,IsHitTestVisible=false };
        if(pro)
        {
            for(int i=-2;i<=2;i++)
            {
                var meridian=new Polyline { Stroke=Brush("#70FFFFFF"),StrokeThickness=.75 };
                var parallel=new Polyline { Stroke=meridian.Stroke,StrokeThickness=.75 };
                for(int j=-36;j<=36;j++)
                {
                    double a=i*Math.PI/6,b=j*Math.PI/72;
                    Point Project(double x,double y) => new(radius*(1+x),radius*(1-y));
                    meridian.Points.Add(Project(Math.Sin(a)*Math.Cos(b), Math.Sin(b)));
                    parallel.Points.Add(Project(Math.Sin(b)*Math.Cos(a), Math.Sin(a)));
                }
                grid.Children.Add(meridian);
                grid.Children.Add(parallel);
            }
        }
        var marker=new Border { Width=30,Height=30,CornerRadius=new CornerRadius(15),Background=Brush("#FCFDFF"),
            Child=Glyph("\uE706",18),Effect=new System.Windows.Media.Effects.DropShadowEffect { Color=C("#275ADD"), Opacity=.44, BlurRadius=9, ShadowDepth=2, Direction=270 } };
        TextBlock.SetForeground(marker, Brush("#1B62EE"));
        grid.Children.Add(marker);
        area.Children.Add(grid);
        double previousAz=double.NaN, previousEl=double.NaN;
        Point start=default;
        double az=0,el=0;
        bool drag=false;
        area.MouseLeftButtonDown += (_,e) =>
        {
            area.Focus();
            area.CaptureMouse();
            BeginEdit();
            start=e.GetPosition(grid);
            az=Light.Az; el=Light.El;
            drag=false;
            e.Handled=true;
        };
        area.MouseMove += (_,e) =>
        {
            if(!area.IsMouseCaptured) return;
            var delta=e.GetPosition(grid)-start;
            if(!drag && delta.Length<2) return;
            drag=true;
            SetLight(az+delta.X*1.14,el-delta.Y*.94);
        };
        area.MouseLeftButtonUp += (_,e) =>
        {
            if(!area.IsMouseCaptured) return;
            if(!drag)
            {
                var p=e.GetPosition(grid);
                double x=(p.X-radius)/radius, y=(radius-p.Y)/radius;
                double scale=Math.Max(1,Math.Sqrt(x*x+y*y));
                x/=scale; y/=scale;
                double z=Math.Sqrt(Math.Max(0,1-x*x-y*y));
                if(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) z=-z;
                SetLight(Math.Atan2(x,z)*180/Math.PI,Math.Asin(y)*180/Math.PI);
            }
            area.ReleaseMouseCapture();
            e.Handled=true;
        };
        area.LostMouseCapture+=(_,_)=>EndEdit();
        area.PreviewKeyDown+=(_,e)=>
        {
            int step=Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)?10:1;
            if(e.Key==Key.Left) SetLight(Light.Az-step,Light.El);
            else if(e.Key==Key.Right) SetLight(Light.Az+step,Light.El);
            else if(e.Key==Key.Up) SetLight(Light.Az,Light.El+step);
            else if(e.Key==Key.Down) SetLight(Light.Az,Light.El-step);
            else return;
            e.Handled=true;
        };
        sync.Add(()=>
        {
            if(previousAz==Light.Az && previousEl==Light.El) return;
            previousAz=Light.Az; previousEl=Light.El;
            double a=Light.Az*Math.PI/180, e=Light.El*Math.PI/180;
            double lx=Math.Sin(a)*Math.Cos(e), ly=Math.Sin(e), lz=Math.Cos(a)*Math.Cos(e);
            Canvas.SetLeft(marker,radius*(1+lx)-15);
            Canvas.SetTop(marker,radius*(1-ly)-15);
            marker.Background=Brush(lz<-.001?"#284778":"#FCFDFF");
            TextBlock.SetForeground(marker,Brush(lz<-.001?"#FFFFFF":"#1B62EE"));
            double specScale=1/Math.Sqrt(Math.Max(.0001,2+2*lz));
            for(int j=0;j<size;j++) for(int i=0;i<size;i++)
            {
                double x=(i+.5)*2/size-1,y=1-(j+.5)*2/size,z2=1-x*x-y*y;
                if(z2<0) continue;
                double z=Math.Sqrt(z2), diffuse=x*lx+y*ly+z*lz;
                double light=Math.Clamp(.36+.45*diffuse+.11*z+.11*y,0,1);
                double s=Math.Max(0,(diffuse+z)*specScale);
                s*=s; s*=s; s*=s; s*=s; s*=s;
                double bounce=(1-z)*(1-z);
                double l=Math.Clamp(light+.25*s+.3*bounce,0,1);
                int r=(int)(101+154*l), g=(int)(129+126*l), b=(int)(170+85*l);
                pixels[j*size+i]=unchecked((int)0xff000000)|(r<<16)|(g<<8)|b;
            }
            texture.WritePixels(new Int32Rect(0,0,size,size),pixels,size*4,0);
        });
        return area;
    }
}
