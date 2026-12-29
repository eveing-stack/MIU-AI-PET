// © 2026 EVEING · MIU Noncommercial Source License 1.0
// Scene-linear RGB, Y up. A small procedural cyclorama with photographic modifiers.
using System;
using System.IO;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;
using static System.MathF;

public static class Studio
{
    const int W=512,H=256,N=W*H;
    static readonly ParallelOptions Workers=new ParallelOptions { MaxDegreeOfParallelism=2 };
    static Vector3 Ray(float az,float el) => new Vector3(Sin(az)*Cos(el),Sin(el),Cos(az)*Cos(el));
    static Vector3 Texel(int x,int y,int w) => Ray(((x+.5f)/w-.5f)*2*PI,(.25f-(y+.5f)/w)*2*PI);
    static float Smooth(float x) { x=Math.Clamp(x,0,1);return x*x*(3-2*x); }
    static float Sq(float x) => x*x;

    sealed class Panel
    {
        readonly Vector3 axis,right,up,tint;
        readonly float feather;
        readonly int panes;
        public Panel(float az,float el,float roll,float w,float h,float edge,int divisions,Vector3 color){
            const float rad=PI/180;
            axis=Ray(az*rad,el*rad);
            var r=Ray((az+90)*rad,0);
            var t=Vector3.Cross(axis,r);
            right=(r*Cos(roll*rad)+t*Sin(roll*rad))/Tan(.5f*w*rad);
            up=(t*Cos(roll*rad)-r*Sin(roll*rad))/Tan(.5f*h*rad);
            tint=color;feather=edge;panes=divisions;
        }
        public Vector3 Light(Vector3 d){
            float z=Vector3.Dot(axis,d);
            if(z<=0)return default;
            float x=Vector3.Dot(right,d)/z,y=Vector3.Dot(up,d)/z;
            if(Abs(x)>=1 || Abs(y)>=1)return default;
            // Rounded panel corners, a graduated scrim and slightly inset mullions.
            float bx=Abs(x)-.92f,by=Abs(y)-.92f;
            float edge=.92f+Min(Max(bx,by),0)+Sqrt(Sq(Max(bx,0))+Sq(Max(by,0)));
            float transmission=Smooth((1-edge)/feather);
            if(panes>1){
                float u=(x+1)*panes*.5f;
                transmission*=.035f+.965f*Smooth((Abs(u-Round(u))-.009f)/.013f);
                if(panes>2)transmission*=.06f+.94f*Smooth((Abs(y-.41f)-.009f)/.012f);
            }
            return tint*(transmission*(.84f-.14f*x+.12f*y)*(1-.15f*y*y));
        }
    }
    static readonly Panel[] Room={
        // left key, graduated overhead sail and cool three-pane studio window
        new Panel(-35,43,-12,68,14,.16f,2,new Vector3(10.8f,10.4f,10.0f)),
        new Panel(20,78,9,103,39,.35f,1,new Vector3(2.8f,3.0f,3.3f)),
        new Panel(80,15,7,34,75,.065f,3,new Vector3(3.0f,4.05f,5.4f)),
        // left side strip, receding reflected strips and a warm hair light
        new Panel(-79,8,-10,9,65,.31f,1,new Vector3(4.6f,5.3f,6.45f)),
        new Panel(-94,6,-11,3.1f,57,.44f,1,new Vector3(1.0f,1.47f,2.3f)),
        new Panel(-136,25,8,44,8,.18f,1,new Vector3(12.4f,9.65f,7.15f)),
        new Panel(137,29,-25,8,69,.15f,1,new Vector3(3.6f,7.1f,10.2f)),
        new Panel(121,32,-24,2.8f,52,.22f,1,new Vector3(3.7f,5.9f,7.2f)),
        // broad rear diffuser and curved bounce from below
        new Panel(179,12,0,68,42,.57f,1,new Vector3(.73f,.91f,1.24f)),
        new Panel(45,-38,2,86,12,.43f,1,new Vector3(.35f,.8f,1.35f)),
        new Panel(-72,-41,13,70,20,.64f,1,new Vector3(.43f,.45f,.5f))
    };
    static Vector3 Radiance(Vector3 d){
        float sky=Smooth((d.Y+.16f)/1.17f);
        float floor=Smooth((-d.Y-.07f)*1.5f);
        float horizon=Exp(-Sq((d.Y+.18f)/.08f));
        float wall=.5f+.5f*d.X;
        Vector3 c=new Vector3(.046f,.067f,.113f)+
            sky*new Vector3(.22f,.31f,.48f)+
            floor*new Vector3(.059f,.102f,.19f)+
            horizon*wall*new Vector3(.064f,.11f,.19f);
        c*=1-.71f*Smooth((d.Z-.5f)*3)*Smooth((.41f-Abs(d.Y))/.25f);
        foreach(var panel in Room)c+=panel.Light(d);
        return c;
    }
    public static void Generate(string path){
        const int width=4096,height=2048;
        var rows=new byte[height][];
        Parallel.For(0,height,Workers,y=>{
            var row=rows[y]=new byte[4*width];
            for(int x=0;x<width;x++){
                var c=Radiance(Texel(x,y,width));
                int e=ILogB(Max(Max(c.X,c.Y),c.Z))+1;
                float scale=ScaleB(1,8-e);
                row[x]=(byte)(c.X*scale);
                row[width+x]=(byte)(c.Y*scale);
                row[width*2+x]=(byte)(c.Z*scale);
                row[width*3+x]=(byte)(e+128);
            }
        });
        using var file=new BinaryWriter(File.Create(path));
        file.Write(Encoding.ASCII.GetBytes("#?RADIANCE\n# EVEING MIU / Studio\nFORMAT=32-bit_rle_rgbe\nPRIMARIES=0.640 0.330 0.300 0.600 0.150 0.060 0.3127 0.3290\n\n-Y 2048 +X 4096\n"));
        foreach(var row in rows){
            file.Write(new byte[]{2,2,width>>8,width&255});
            for(int i=0;i<row.Length;i+=128){file.Write((byte)128);file.Write(row,i,128);}
        }
    }

    // This offline baker accepts modern Radiance -Y +X scanlines in 2:1, multiples of 512.
    static Vector3[] ReadHDR(string path){
        using var file=new BinaryReader(File.OpenRead(path));
        string Line(){
            var s=new StringBuilder();
            for(;;){
                byte b=file.ReadByte();
                if(b==10)return s.ToString().Trim();
                if(s.Length>1024)throw new InvalidDataException();
                s.Append((char)b);
            }
        }
        if(Line()!="#?RADIANCE")throw new InvalidDataException("Expected Radiance RGBE");
        bool rgbe=false;
        for(string line=Line();line!="";line=Line())
            if(line=="FORMAT=32-bit_rle_rgbe")rgbe=true;
        var res=Line().Split(' ',StringSplitOptions.RemoveEmptyEntries);
        if(!rgbe||res.Length!=4||res[0]!="-Y"||res[2]!="+X")throw new InvalidDataException("Expected -Y +X orientation");
        int w=int.Parse(res[3]),h=int.Parse(res[1]);
        if(w<W||w>8192||h!=w/2||w%W!=0)throw new InvalidDataException("Expected a 2:1 image, width 512 × n ≤ 8192");
        var env=new Vector3[N];var row=new byte[4*w];int scale=w/W;
        for(int y=0;y<h;y++){
            if(file.ReadByte()!=2||file.ReadByte()!=2||file.ReadByte()*256+file.ReadByte()!=w)throw new InvalidDataException("Bad scanline");
            for(int c=0;c<4;c++)for(int i=0;i<w;){
                int code=file.ReadByte(),n=code>128?code-128:code;
                if(n==0||i+n>w)throw new InvalidDataException("Bad RLE packet");
                if(code>128)Array.Fill(row,file.ReadByte(),c*w+i,n);
                else file.BaseStream.ReadExactly(row,c*w+i,n);
                i+=n;
            }
            // Integral of sin(theta) across each source row, divided by the parent texel area.
            double a=Math.PI/h,b=Math.PI/H;
            float weight=(float)((Math.Cos(a*y)-Math.Cos(a*(y+1)))/(Math.Cos(b*(y/scale))-Math.Cos(b*(y/scale+1)))/scale);
            for(int x=0;x<w;x++){
                int e=row[3*w+x];
                if(e==0)continue;
                var rgb=new Vector3(row[x]+.5f,row[w+x]+.5f,row[2*w+x]+.5f)*ScaleB(1,e-136);
                if(!(Vector3.Max(rgb,Vector3.Zero)==rgb)||Max(rgb.X,Max(rgb.Y,rgb.Z))>65504)throw new InvalidDataException("Radiance outside half range");
                env[(y/scale)*W+x/scale]+=rgb*weight;
            }
        }
        return env;
    }

    // Quadrature over the entire environment. Constant solid-angle factors cancel on normalisation.
    sealed class Integrator
    {
        readonly float[] dx=new float[N],dy=new float[N],dz=new float[N],omega=new float[N];
        readonly float[] red=new float[N],green=new float[N],blue=new float[N];
        public Integrator(Vector3[] pixels){
            for(int i=0;i<N;i++){
                Vector3 d=Texel(i%W,i/W,W),c=pixels[i];
                dx[i]=d.X;dy[i]=d.Y;dz[i]=d.Z;omega[i]=Sin(PI*((i/W)+.5f)/H);
                red[i]=c.X;green[i]=c.Y;blue[i]=c.Z;
            }
        }
        public Vector3 Evaluate(Vector3 n,float roughness){
            var nx=new Vector<float>(n.X);var ny=new Vector<float>(n.Y);var nz=new Vector<float>(n.Z);
            var r=Vector<float>.Zero;var g=r;var b=r;var sum=r;
            float a2=Sq(Sq(roughness));
            var k=new Vector<float>((1-a2)*.5f);
            var a=new Vector<float>(a2);
            for(int i=0;i<N;i+=Vector<float>.Count){
                var nl=Vector.Max(Vector<float>.Zero,nx*new Vector<float>(dx,i)+ny*new Vector<float>(dy,i)+nz*new Vector<float>(dz,i));
                var weight=nl*new Vector<float>(omega,i);
                if(roughness<1){
                    // V=N=R, H=normalize(V+L). NH²=(1+NL)/2. BRDF scale and Fresnel remain in the shader.
                    var ggx=a/(a+k*(Vector<float>.One-nl));
                    weight*=ggx*ggx;
                }
                sum+=weight;
                r+=weight*new Vector<float>(red,i);
                g+=weight*new Vector<float>(green,i);
                b+=weight*new Vector<float>(blue,i);
            }
            return new Vector3(Vector.Sum(r),Vector.Sum(g),Vector.Sum(b))/Vector.Sum(sum);
        }
    }
    public static void Bake(string input,string output){
        var env=ReadHDR(input);
        var sky=new Integrator(env);
        using var bytes=new MemoryStream();
        using var writer=new BinaryWriter(bytes);
        for(int m=0;m<=6;m++){
            int w=m==6?64:W>>m,h=w/2;
            var data=m==0?env:new Vector3[w*h];
            if(m>0)Parallel.For(0,h,Workers,y=>{
                for(int x=0;x<w;x++)data[y*w+x]=sky.Evaluate(Texel(x,y,w),Math.Min(1,m/5f));
            });
            foreach(var p in data){
                writer.Write((Half)p.X);writer.Write((Half)p.Y);writer.Write((Half)p.Z);writer.Write((Half)1);
            }
        }
        File.WriteAllBytes(output,bytes.ToArray());
    }
}
