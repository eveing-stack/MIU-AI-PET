using System;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using V = System.Numerics.Vector3;
using static System.Math;

namespace Miu;

// Keep a small buffer behind the thumb so each colour channel can sample the moving water.
internal sealed class EffortWater
{
    static readonly V[] Palette = { new(19,138,246), new(32,207,230), new(99,93,246),
        new(184,92,242), new(252,139,176), new(85,150,255) };
    static readonly V White = new(255);
    static readonly Brush Shadow = Material.B("#30205597"), Shine = Material.B("#BFFFFFFF");
    static readonly Pen Rim = new(Material.B("#7DE6F8FF"),.85);
    static readonly Geometry Star = Geometry.Parse("M0,-1 Q.13,-.13 1,0 Q.13,.13 0,1 Q-.13,.13 -1,0 Q-.13,-.13 0,-1 Z");
    static readonly RadialGradientBrush Halo = new(Color.FromArgb(168,228,255,255),Color.FromArgb(0,228,255,255));
    static float Unit(double n) => (float)Clamp(n,0,1);
    static V Hue(double phase,double full)
    {
        double p=phase%6;if(p<0)p+=6;
        int i=(int)p;float a=(float)(p-i);
        return V.Lerp(Palette[0],V.Lerp(Palette[i],Palette[(i+1)%6],a*a*(3-2*a)),(float)full);
    }
    static int Pixel(V c,int a=255) => (a<<24) | ((int)Clamp(c.X,0,255)<<16) | ((int)Clamp(c.Y,0,255)<<8) | (int)Clamp(c.Z,0,255);
    static WriteableBitmap Buffer(int width,int height)=>new(width,height,96,96,PixelFormats.Bgra32,null);

    readonly record struct Ray(float X,float Y,float ShiftX,float ShiftY,V Transmit,V Light,byte Alpha);
    // Trace in unit coordinates once. The deformed radii remap both the image and its refraction.
    static Ray[] Trace(int n)
    {
        var rays=new Ray[n*n];
        static double Bell(double v,double variance)=>Exp(-v*v/variance);
        for(int i=0;i<rays.Length;i++){
            double x=(i%n+.5)*2/n-1,y=(i/n+.5)*2/n-1,r=Sqrt(x*x+y*y);
            if(r>=1)continue;
            double z=Sqrt(1-r*r),f=Pow(r,4);
            double Bend(double index)=>1-(z+.23)*Tan(Asin(r)-Asin(r/index))/Max(1e-6,r);
            double bend=Bend(1.333)+.215*f+.05*y-.05;
            double dispersion=(Bend(1.343)-Bend(1.331))*.5+.023*Pow(r,8);
            double light=.10+.08*(1-z)+.40*Bell(x+.41,.15)*Bell(y+.55,.054)
                +.65*Bell(y-.18*x-.71,.021)*Bell(x-.05,.33)
                +(.47-.13*y-.082*x)*Bell(r-.972,.00035)+.27*Bell(r-.884,.0016)*Max(0,.2-y)+.1*Pow(r,14);
            double dip=Bell(r-.922,.0018)*(.33+.17*(y-x))+.25*Bell(r-.758,.026)*Max(0,-y);
            float Glint(int j)=>Unit(light+.79*Bell(r-.897-j*.027,.00078)*Max(0,x*.7+y*.86)
                +.48*Bell(r-.876+j*.029,.00089)*Max(0,-x*.65+y*.49));
            var reflection=new V(Glint(-1),Glint(0),Glint(1));
            var trans=(V.One-reflection)*(new V(.926f,.963f,1)-(float)dip*V.One);
            rays[i]=new((float)(x*bend),(float)(y*bend+.105*z*z),(float)(x*dispersion),(float)(y*dispersion),
                trans,reflection*255,(byte)(255*Unit((1-r)*n*.5)));
        }
        return rays;
    }
    static readonly Lazy<Ray[]> Large=new(()=>Trace(144)),Small=new(()=>Trace(60));
    readonly bool compact;
    readonly Ray[] rays;
    readonly int[] lens;
    readonly WriteableBitmap drop;
    internal EffortWater(bool compact=false)
    {
        this.compact=compact;
        int n=compact?60:144;
        rays=(compact?Small:Large).Value;
        lens=new int[n*n];drop=Buffer(n,n);
    }

    WriteableBitmap surface;
    int[] pixels;
    V[] sample;
    double scale;
    double railHeight;
    static readonly V[] Wash={new(20,36,112),new(162,249,255),new(12,78,193),new(13,80,201)};
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    void Water(double len,double h,double dpi,double x,double t,double full,double impulse)
    {
        scale=Clamp(dpi,2,4);railHeight=h;
        int w=(int)Ceiling(len*scale),height=(int)Ceiling(44*scale);
        if(surface==null||surface.PixelWidth!=w||surface.PixelHeight!=height){
            surface=Buffer(w,height);pixels=new int[w*height];sample=new V[w*height];
        }
        V empty=Material.Dark?new V(32,54,84):new V(218,235,251);
        Span<V> tint=stackalloc V[height];
        Span<float> gloss=stackalloc float[height];
        for(int j=0;j<height;j++){
            double y=(j+.5)/scale-22;
            float v=Unit(y/h+.5)*2.999f;int k=(int)v;
            tint[j]=V.Lerp(Wash[k],Wash[k+1],v-k);
            gloss[j]=Unit((Abs(y)-h*.5+4)/4);
        }
        Span<float> lines=stackalloc float[height];
        double glint=len*((t*.62)%1.4-.18);
        for(int i=0;i<w;i++){
            double u=(i+.5)/scale,delta=u-x;
            double wake=Exp(-Abs(delta)*.034)*(impulse+3);
            // Only the narrow band around each crest contributes to this column.
            lines.Clear();
            for(int k=0;k<4;k++){
                double wave=-7+k*5+(2+full*5.35)*Sin(u*.034+t*(2.14+.22*k)+k*3.9)+
                    2.2*Cos(u*.021-t*1.42+2*k)+wake*Sin(u*.068-t*3.1+k);
                double slope=k==0?1.12:1.4,center=(wave+22)*scale-.5,reach=1.35*scale/slope;
                int last=Min(height-1,(int)(center+reach));
                for(int j=Max(0,(int)Ceiling(center-reach));j<=last;j++)
                    lines[j]+=Unit(1.35-Abs(j-center)*slope/scale)*(k==0?.65f:k==3?.54f:.34f);
            }
            var baseColor=Hue(t*1.48-u/len*2.94,full);
            float fill=Unit(x+16+3*full-u+.5),shine=Unit(1-Abs(u-glint)/51)*(float)full;
            for(int j=0;j<height;j++){
                var color=V.Lerp(baseColor,tint[j],.205f);
                color=V.Lerp(color,White,Min(1,lines[j]+.37f*shine));
                color=V.Lerp(empty,color,fill);
                color=V.Lerp(color,new V(213,249,255),gloss[j]*gloss[j]*(j<height/2?.52f:.30f));
                int p=j*w+i;sample[p]=color;
                pixels[p]=unchecked((int)0xff000000)|((int)color.X<<16)|((int)color.Y<<8)|(int)color.Z;
            }
        }
        surface.WritePixels(new Int32Rect(0,0,w,height),pixels,w*4,0);
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    V Sample(float x,float y,V backdrop)
    {
        int w=surface.PixelWidth;
        float h=(float)(railHeight*.5),len=(float)(w/scale);
        float edge=Min(x,len-x);
        if(edge<0||Abs(y)>=h||edge<h&&(h-edge)*(h-edge)+y*y>h*h)return backdrop;
        float u=Clamp((float)(x*scale)-.5f,0,w-1.001f);
        float v=Clamp((float)((y+22)*scale)-.5f,0,surface.PixelHeight-1.001f);
        int p=(int)v*w+(int)u;u-=(int)u;v-=(int)v;
        return V.Lerp(V.Lerp(sample[p],sample[p+1],u),V.Lerp(sample[p+w],sample[p+w+1],u),v);
    }
    static void StarAt(DrawingContext dc,double x,double y,double r,Brush color)
    {
        if(r<.15)return;
        dc.PushTransform(new MatrixTransform(r,0,0,r,x,y));
        dc.DrawGeometry(color,null,Star);dc.Pop();
    }
    static void Gleam(DrawingContext dc,double x,double y,double a,double b,double tilt,Brush color)
    {
        dc.PushTransform(new RotateTransform(tilt,x,y));
        dc.DrawEllipse(color,null,new Point(x,y),a,b);dc.Pop();
    }
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    void Lens(DrawingContext dc,double x,double y,double radius,double localX,double t,double full,double turn,double stretch=0)
    {
        V bg=Material.Dark?new(33,52,81):new(239,249,255);
        V ice=Material.Dark?new(113,204,250):new(170,232,255);
        V ambient=ice*.065f+bg*.125f;
        V source=Hue(t*1.48-2.94,full);
        // The damped stretch preserves the projected area.
        double rx=radius*Exp(.164*stretch),ry=radius*radius/rx;
        for(int i=0;i<rays.Length;i++){
            ref readonly var ray=ref rays[i];
            if(ray.Alpha==0)continue;
            V c;
            if(compact)c=V.Lerp(bg,source,.67f+.29f*ray.Y);
            else{
                float u=(float)localX+ray.X*(float)rx,v=ray.Y*(float)ry;
                float dx=(float)rx*ray.ShiftX,dy=(float)ry*ray.ShiftY;
                c=Sample(u,v,bg);
                if(Abs(dx)+Abs(dy)>.03f){
                    c.X=Sample(u-dx,v-dy,bg).X;
                    c.Z=Sample(u+dx,v+dy,bg).Z;
                }
            }
            lens[i]=Pixel((c*.81f+ambient)*ray.Transmit+ray.Light,ray.Alpha);
        }
        int n=drop.PixelWidth;
        drop.WritePixels(new Int32Rect(0,0,n,n),lens,n*4,0);
        dc.DrawEllipse(Shadow,null,new Point(x,y+radius*.095),rx*1.025,ry);
        dc.DrawImage(drop,new Rect(x-rx,y-ry,2*rx,2*ry));
        dc.PushTransform(new MatrixTransform(rx/24,0,0,ry/24,x,y));
        dc.PushTransform(new RotateTransform(turn*17+full*5.7*Sin(t*2.6)));
        Gleam(dc,-7.9,-15,9.7,3.7,-24,Shine);
        Gleam(dc,-8.8,-15.8,7.35,2.15,-28,Brushes.White);
        Gleam(dc,-16.7,-8.9,1.85,1.3,-45,Brushes.White);
        Gleam(dc,7.4,16.5,7.3,1.44,-23,Shine);
        Gleam(dc,10.6,15.1,3.8,.96,-29,Brushes.White);
        if(full>0){
            double a=t*2.15+.45;
            StarAt(dc,22.7*Cos(a),22.7*Sin(a),4.25*full,Brushes.White);
        }
        dc.Pop();dc.Pop();
    }
    internal void Badge(DrawingContext dc,double time,bool maximum)
    {
        if(SystemParameters.HighContrast){
            dc.DrawEllipse(SystemColors.HighlightBrush,new Pen(SystemColors.WindowTextBrush,1),new Point(13,13),8,8);return;
        }
        Lens(dc,13,13,maximum?10.6+.5*Sin(time*3.4):9.5,0,time,maximum?1:0,0);
    }
    static readonly Pen Tail=new(new LinearGradientBrush(Color.FromArgb(0,170,245,255),Colors.White,new Point(1,0),new Point(0,1)),1.25);
    static void Meteor(DrawingContext dc,double x,double y,double u,double length,double slope,double alpha)
    {
        if(u<=0||u>=1)return;
        dc.PushOpacity(alpha*Min(1,Min(u*7,(1-u)*3.1)));
        x-=u*length;y+=u*length*slope;
        double trail=Min(u,.54)*length;
        dc.DrawLine(Tail,new Point(x+trail,y-trail*slope),new Point(x,y));
        dc.DrawEllipse(Halo,null,new Point(x,y),9,9);
        StarAt(dc,x,y,4,Brushes.White);dc.Pop();
    }
    internal void Draw(DrawingContext dc,Size size,double dpi,double pos,double t,double full,double pulse,
                       double press,double tilt,double stretch,double lit)
    {
        double step=size.Width/5,mid=size.Height*.5,x=step*(pos+.5),left=Max(1,step*.5-19),len=size.Width-2*left;
        double h=32+full*(8+.8+.8*Sin(t*2.64));
        var clip=new RectangleGeometry(new Rect(left,mid-h/2,len,h),h/2,h/2);
        dc.DrawRoundedRectangle(Shadow,null,new Rect(left,mid-h/2+2,len,h),h/2,h/2);
        Water(len,h,dpi,x-left,t,full,tilt*11+pulse*28);
        dc.PushClip(clip);
        dc.DrawImage(surface,new Rect(left,mid-22,len,44));
        for(int i=0;i<43;i++){
            double cx=left+len*((i*.618+t*(.004+i%4*.0025))%1);
            if(cx>x+12)continue;
            double cy=mid-18+(i*11.4731)%36,r=.45+.1*(i%5);
            dc.PushOpacity((.42+.31*Sin(i*1.3+t*3.1))*(.36+.64*full));
            if(i%9==0)StarAt(dc,cx,cy,2.45,Brushes.White);
            else dc.DrawEllipse(Brushes.White,null,new Point(cx,cy),r,r);
            dc.Pop();
        }
        if(full>.005){
            for(int i=0;i<6;i++)Meteor(dc,left+len*(.29+i*.128),mid-22,(t*1.81+i*.413)%2.7,98+i*6,.34-i*.012,full);
            Meteor(dc,x+10,mid-16,lit*1.3,195,.19,full);
        }
        for(int i=0;i<5;i++){
            double u=step*(i+.5);
            if(Abs(u-x)<18)continue;
            if(full>.02){
                dc.DrawEllipse(Halo,null,new Point(u,mid),11,11);
                StarAt(dc,u,mid,3.7+1.8*full*(1+Sin(t*4.8+i*1.36)),Brushes.White);
            }else dc.DrawEllipse(u<=x?Brushes.White:Shade,null,new Point(u,mid),2.5,2.5);
        }
        dc.Pop();dc.DrawGeometry(null,Rim,clip);
        double burst=lit>=0&&lit<.84?Sin(Pow(lit/.84,.58)*PI)*full:0;
        double radius=Min(step*.46,22+full*(2.1+.65*Sin(t*2.64))+press+5*pulse+burst*1.6);
        Lens(dc,x,mid,radius,x-left,t,full,tilt,stretch);
        if(full<.01)return;
        for(int i=0;i<7;i++){
            double u=(t*.60+i*.382)%1,a=i*2.42+t*.44,d=radius+3+8*u;
            double cy=mid+Sin(a)*d-1;
            var rgb=Hue(t*1.48+i*.35,1);
            var color=new SolidColorBrush(Color.FromRgb((byte)rgb.X,(byte)rgb.Y,(byte)rgb.Z));
            dc.PushOpacity(Unit(full*Sin(u*PI)*Unit((38-Abs(cy-mid))/4)));
            StarAt(dc,x+Cos(a)*d,cy,2.8+1.55*Sin(t*4.5+i),color);dc.Pop();
            if(burst>.01){
                double spread=17+(1-Pow(1-lit/.84,3))*(11+6*(i%3));
                StarAt(dc,x+Cos(i*2.4)*spread,mid+Sin(i*2.4)*spread*.87,4.2*burst,color);
            }
        }
    }
    static readonly Brush Shade=Material.B("#81A5C8");
}

internal sealed class EffortBadge : FrameworkElement
{
    readonly EffortWater water=new(true);
    int level=-1;
    double time;
    internal EffortBadge()
    {
        Width=Height=26;IsHitTestVisible=false;
        IsVisibleChanged+=(_,_)=>Watch();Loaded+=(_,_)=>Watch();
        Unloaded+=(_,_)=>CompositionTarget.Rendering-=Frame;
    }
    internal void SetLevel(int value)
    {
        if(value==level)return;
        level=value;Watch();InvalidateVisual();
    }
    void Watch()
    {
        CompositionTarget.Rendering-=Frame;
        if(level==4&&IsLoaded&&IsVisible&&BubbleMotion.Enabled)CompositionTarget.Rendering+=Frame;
    }
    void Frame(object sender,EventArgs e)
    {
        if(Window.GetWindow(this)?.WindowState==WindowState.Minimized)return;
        time=((RenderingEventArgs)e).RenderingTime.TotalSeconds;
        InvalidateVisual();
    }
    protected override void OnRender(DrawingContext dc)=>water.Badge(dc,time,level==4);
}
