using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using static System.Math;

namespace Miu;

// The moving points and nested, translucent cube share the same perspective camera.
sealed class TransferScene082 : Viewbox
{
    readonly Image pet;
    readonly AxisAngleRotation3D yaw=new(new(0,1,0),-34);
    readonly TranslateTransform3D lift=new(179,0,0);
    readonly ScaleTransform3D heart=new();
    readonly MeshGeometry3D[] streams=new MeshGeometry3D[3];
    readonly bool incoming,compact;
    readonly int fps;
    RealtimePet live;
    double last,elapsed,next,amount=.08,finished=-1;
    internal bool Rendering=>live?.Ready==true;
    internal double Progress { set{amount=Clamp(value,0,1);if(!BubbleMotion.Enabled)Move();} }
    internal void Complete(){amount=1;finished=elapsed;Move();}

    internal TransferScene082(Image portrait,bool import,bool small,int target,MiuStudio.LookBook library=null){
        incoming=import;compact=small;fps=Clamp(target,24,240);
        var scene=new Grid{Width=600,Height=176,ClipToBounds=true};
        IsHitTestVisible=false;Stretch=Stretch.Uniform;Child=scene;
        var viewport=new Viewport3D{Camera=new PerspectiveCamera(new Point3D(0,0,850),new(0,0,-1),new(0,1,0),38.88)};
        scene.Children.Add(viewport);
        var group=new Model3DGroup();
        group.Children.Add(new AmbientLight(Color.FromRgb(235,242,255)));
        group.Children.Add(new DirectionalLight(Colors.White,new(-.35,-.9,-1)));
        viewport.Children.Add(new ModelVisual3D{Content=group});
        var body=new Model3DGroup();
        var tilt=new Transform3DGroup();
        tilt.Children.Add(new RotateTransform3D(yaw));
        tilt.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new(1,0,0),24)));
        tilt.Children.Add(lift);body.Transform=tilt;group.Children.Add(body);
        var inside=new Model3DGroup{Transform=heart};body.Children.Add(inside);
        Box(inside,44,Color.FromArgb(235,80,223,255),Color.FromArgb(235,30,86,236));
        Box(body,88,Color.FromArgb(148,202,247,255),Color.FromArgb(114,39,110,246));
        var edges=new MeshGeometry3D();
        for(int i=0;i<8;i++)
            for(int bit=1;bit<8;bit*=2)
                if((i&bit)==0)Ray(edges,Corner(i,44),Corner(i|bit,44),1.25);
        body.Children.Add(Surface(edges,new SolidColorBrush(Color.FromArgb(215,222,248,255))));
        var dots=new[]{Color.FromRgb(59,132,245),Color.FromRgb(51,196,248),Color.FromRgb(129,132,255)};
        for(int i=0;i<streams.Length;i++){
            streams[i]=new MeshGeometry3D();
            for(int n=0;n<22;n++){
                int k=n*6;
                foreach(int t in Octahedron)streams[i].TriangleIndices.Add(k+t);
            }
            group.Children.Add(Surface(streams[i],new SolidColorBrush(dots[i])));
        }
        foreach(double x in new[]{117d,479d}){
            var shadow=new Border{Width=155,Height=15,HorizontalAlignment=HorizontalAlignment.Left,
                Margin=new Thickness(x-77,148,0,0),VerticalAlignment=VerticalAlignment.Top,
                Background=new RadialGradientBrush(Color.FromArgb(57,36,88,174),Colors.Transparent)};
            scene.Children.Add(shadow);
        }
        pet=portrait;pet.Height=pet.Width=154;pet.HorizontalAlignment=HorizontalAlignment.Left;
        pet.Margin=new Thickness(39,0,0,9);scene.Children.Add(pet);
        Move();
        if(library?.Plan.Enabled!=false){
            Loaded+=(_,_)=>{
                live=new RealtimePet(false,library);Draw(.018);
                if(BubbleMotion.Enabled)CompositionTarget.Rendering+=Render;
            };
            Unloaded+=(_,_)=>{CompositionTarget.Rendering-=Render;live?.Dispose();live=null;};
        }
    }

    static readonly int[] Octahedron={0,2,4,2,1,4,1,3,4,3,0,4,2,0,5,1,2,5,3,1,5,0,3,5};
    static Point3D Corner(int i,double r)=>new((i&1)==0?-r:r,(i&2)==0?-r:r,(i&4)==0?-r:r);
    static GeometryModel3D Surface(MeshGeometry3D mesh,Brush paint){
        var m=new DiffuseMaterial(paint);
        return new GeometryModel3D(mesh,m){BackMaterial=m};
    }
    static void Ray(MeshGeometry3D mesh,Point3D a,Point3D b,double r){
        Vector3D v=a.Y==b.Y?new(0,r,0):new(r,0,0);
        int i=mesh.Positions.Count;
        foreach(var p in new[]{a-v,b-v,b+v,a+v})mesh.Positions.Add(p);
        foreach(int t in new[]{0,1,2,2,3,0})mesh.TriangleIndices.Add(i+t);
    }
    static void Box(Model3DGroup host,double side,Color top,Color bottom){
        foreach(var face in new[]{new[]{0,1,3,2},new[]{0,4,6,2},new[]{0,1,5,4},new[]{2,3,7,6},new[]{1,5,7,3},new[]{4,5,7,6}}){
            var mesh=new MeshGeometry3D{TriangleIndices=new Int32Collection{0,1,2,2,3,0},
                TextureCoordinates=new PointCollection{new(0,1),new(1,1),new(1,0),new(0,0)}};
            foreach(int i in face)mesh.Positions.Add(Corner(i,side*.5));
            var glass=new LinearGradientBrush(top,bottom,65);
            glass.GradientStops.Add(new GradientStop(Color.FromArgb(148,158,225,255),.34));
            glass.GradientStops.Add(new GradientStop(Color.FromArgb(136,123,180,255),.35));
            host.Children.Add(Surface(mesh,glass));
        }
    }
    void Render(object sender,EventArgs args){
        if(!IsVisible||DisplayPower.Paused||Window.GetWindow(this)?.WindowState==WindowState.Minimized)return;
        double now=((RenderingEventArgs)args).RenderingTime.TotalSeconds;
        if(now<next-.0005)return;
        var dt=last==0?.016:Clamp(now-last,0,.066);
        next=Max(next+1d/fps,now+.25/fps);last=now;
        elapsed+=dt;
        Draw(dt);
        if(finished>=0&&elapsed-finished>1.3)CompositionTarget.Rendering-=Render;
    }
    void Draw(double dt){
        Move();
        if(live?.Ready!=true)return;
        double age=finished<0?elapsed:elapsed-finished;
        string pose=finished<0?"Curious":age<.76?"Wink":"Happy";
        live.Motion(pose,age,dt,1,3,.55,.1,false,0,BubbleMotion.Enabled);
        int n=Clamp((int)(ActualHeight*VisualTreeHelper.GetDpi(this).DpiScaleY*1.7),256,640);
        if(live.Draw(n))pet.Source=live.Frame;
    }
    void Move(){
        double t=elapsed;
        yaw.Angle=-34+Sin(t*1.4)*9;lift.OffsetY=Sin(t*2.3)*4;
        double energy=compact?.75:incoming?1-amount:amount;
        heart.ScaleX=heart.ScaleY=heart.ScaleZ=.47+.58*energy+.045*Sin(t*4);
        double tail=finished<0?1:Clamp(1-(elapsed-finished)*2,0,1);
        for(int i=0;i<streams.Length;i++){
            var coords=new Point3DCollection(132);
            for(int n=0;n<22;n++){
                double u=(n*.618034+i*.135+t*(.45+.065*i))%1;
                if(incoming)u=1-u;
                double a=u*PI;
                double phase=a*2+t*1.5+i*2*PI/3;
                double x=-119+263*u;
                double y=Sin(a)*(Sin(phase)*(18+6*i)+Sin(n*19+i*7)*9+5);
                double z=Cos(phase)*30+Sin(11*n)*14;
                double r=(1.1+1.9*Pow(Sin(1.83*n+4*i),4))*Sin(a)*tail*(compact?1.5:1);
                coords.Add(new(x+r,y,z));coords.Add(new(x-r,y,z));
                coords.Add(new(x,y+r,z));coords.Add(new(x,y-r,z));
                coords.Add(new(x,y,z+r));coords.Add(new(x,y,z-r));
            }
            streams[i].Positions=coords;
        }
    }
}
