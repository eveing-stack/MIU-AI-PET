#nullable enable
using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Numerics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using static System.MathF;

namespace MiuStudio;

// Decode local panoramas in scanline blocks. The GPU receives only our own finite, prefiltered RGBA16F.
internal static class EnvironmentMap
{
    const int W=512,H=256,N=W*H;
    static Vector3 Ray(float az,float el) => new Vector3(Sin(az)*Cos(el),Sin(el),Cos(az)*Cos(el));
    static Vector3 Texel(int x,int y,int w) => Ray(((x+.5f)/w-.5f)*2*PI,(.25f-(y+.5f)/w)*2*PI);
    static float Sq(float x)=>x*x;
    public static byte[] Read(string input,CancellationToken token=default)
    {
        using var stream=new FileStream(input,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(stream.Length<24||stream.Length>640L*1024*1024)throw new InvalidDataException();
        using var file=new BinaryReader(stream);
        bool exr=file.ReadUInt32()==20000630;stream.Position=0;
        var pixels=exr?Exr(file,token):Hdr(file,token);
        token.ThrowIfCancellationRequested();
        return Bake(pixels,token);
    }

    sealed class Panorama
    {
        readonly int width,height;
        public readonly Vector3[] Data=new Vector3[N];
        readonly double[] weights=new double[N];
        public Panorama(int w,int h)
        {
            if(w<512||w>8192||w!=2L*h)throw new InvalidDataException();
            width=w;height=h;
        }
        public void Scanline(int y,Vector3[] colors)
        {
            if((uint)y>=height)throw new InvalidDataException();
            int start=y*H/height,last=((y+1)*H-1)/height;
            for(int target=start;target<=last;target++){
                double y0=Math.Max(y/(double)height,target/(double)H),y1=Math.Min((y+1)/(double)height,(target+1)/(double)H);
                double solid=Math.Cos(y0*Math.PI)-Math.Cos(y1*Math.PI);
                for(int x=0;x<width;x++){
                    var color=colors[x];
                    int first=x*W/width,end=((x+1)*W-1)/width;
                    for(int k=first;k<=end;k++){
                        double weight=solid*(Math.Min((x+1)*W,(k+1)*width)-Math.Max(x*W,k*width));
                        int i=target*W+k;
                        weights[i]+=weight;
                        Data[i]+=color*(float)weight;
                    }
                }
            }
        }
        public Vector3[] Pixels(){
            for(int i=0;i<N;i++){
                if(!(weights[i]>0))throw new InvalidDataException();
                Data[i]=Vector3.Clamp(Data[i]/(float)weights[i],Vector3.Zero,new Vector3(65504));
            }
            return Data;
        }
    }
    static string Text(BinaryReader f,byte terminator,int limit)
    {
        var s=new StringBuilder();
        while(s.Length<limit){
            byte b=f.ReadByte();if(b==terminator)return s.ToString();
            s.Append((char)b);
        }
        throw new InvalidDataException();
    }
    static Vector3[] Hdr(BinaryReader f,CancellationToken token)
    {
        string Line()=>Text(f,10,4096).Trim();
        if(Line() is not ("#?RADIANCE" or "#?RGBE"))throw new InvalidDataException();
        bool rgbe=false;
        for(string line=Line();line!="";line=Line()){
            if(f.BaseStream.Position>65536)throw new InvalidDataException();
            if(line=="FORMAT=32-bit_rle_rgbe")rgbe=true;
        }
        var res=Line().Split(' ',StringSplitOptions.RemoveEmptyEntries);
        if(!rgbe||res.Length!=4||res[0] is not ("-Y" or "+Y")||res[2] is not ("+X" or "-X"))throw new InvalidDataException();
        int w=int.Parse(res[3]),h=int.Parse(res[1]);
        var env=new Panorama(w,h);
        var row=new byte[w*4];
        var pixels=new Vector3[w];
        for(int y=0;y<h;y++){
            token.ThrowIfCancellationRequested();
            f.BaseStream.ReadExactly(row,0,4);
            bool rle=row[0]==2&&row[1]==2&&row[2]<128;
            if(rle){
                if(row[2]*256+row[3]!=w)throw new InvalidDataException();
                for(int c=0;c<4;c++)for(int i=0;i<w;){
                    int code=f.ReadByte(),n=code>128?code-128:code;
                    if(n==0||i+n>w)throw new InvalidDataException();
                    if(code>128)Array.Fill(row,f.ReadByte(),c*w+i,n);
                    else f.BaseStream.ReadExactly(row,c*w+i,n);
                    i+=n;
                }
            }else f.BaseStream.ReadExactly(row,4,row.Length-4);
            for(int x=0;x<w;x++){
                int p=rle?x:4*x,d=rle?w:1,e=row[p+3*d];
                var color=e==0?default:new Vector3(row[p]+.5f,row[p+d]+.5f,row[p+2*d]+.5f)*ScaleB(1,e-136);
                if(Max(color.X,Max(color.Y,color.Z))>65504)throw new InvalidDataException();
                pixels[res[2]=="+X"?x:w-1-x]=color;
            }
            env.Scanline(res[0]=="-Y"?y:h-1-y,pixels);
        }
        return env.Pixels();
    }
    static Vector3[] Exr(BinaryReader f,CancellationToken token)
    {
        if(f.ReadUInt32()!=20000630||(f.ReadUInt32()&~0x400U)!=2)throw new InvalidDataException();
        int ReadInt(byte[] bytes,int offset)=>BitConverter.ToInt32(bytes,offset);
        var channels=new List<(int component,int size)>();
        var names=new HashSet<string>();
        int x0=0,y0=0,w=0,h=0,compression=-1,bytesPerPixel=0;
        for(;;){
            string key=Text(f,0,256);
            if(key.Length==0)break;
            var type=Text(f,0,256);int n=f.ReadInt32();
            if(n<0||n>1024*1024||f.BaseStream.Position>2*1024*1024||!names.Add(key))throw new InvalidDataException();
            var data=f.ReadBytes(n);
            if(data.Length!=n)throw new InvalidDataException();
            if(key=="dataWindow"&&type=="box2i"&&n==16){
                x0=ReadInt(data,0);y0=ReadInt(data,4);
                w=checked(ReadInt(data,8)-x0+1);h=checked(ReadInt(data,12)-y0+1);
            }else if(key=="compression"&&type=="compression"&&n==1)compression=data[0];
            else if(key=="channels"&&type=="chlist"){
                using var list=new BinaryReader(new MemoryStream(data,false));
                for(;;){
                    string channel=Text(list,0,256);if(channel=="")break;
                    int component=channel switch{"R"=>0,"G"=>1,"B"=>2,"A"=>3,_=>-1};
                    int pixel=list.ReadInt32();list.ReadInt32();
                    if(component<0||channels.Exists(c=>c.component==component)||pixel is not (1 or 2)
                       ||list.ReadInt32()!=1||list.ReadInt32()!=1)throw new InvalidDataException();
                    channels.Add((component,pixel*2));bytesPerPixel+=pixel*2;
                }
            }
        }
        for(int i=0;i<3;i++)if(!channels.Exists(c=>c.component==i))throw new InvalidDataException();
        var env=new Panorama(w,h);
        int block=compression switch{0 or 2=>1,3=>16,_=>throw new InvalidDataException()};
        int count=(h+block-1)/block;
        var offsets=new long[count];var seen=new bool[count];
        for(int i=0;i<count;i++)offsets[i]=f.ReadInt64();
        var start=f.BaseStream.Position;
        var pixels=new Vector3[w];var raw=new byte[w*block*bytesPerPixel];var predicted=new byte[raw.Length];
        foreach(long offset in offsets){
            token.ThrowIfCancellationRequested();
            if(offset<start||offset>f.BaseStream.Length-8)throw new InvalidDataException();
            f.BaseStream.Position=offset;
            int y=checked(f.ReadInt32()-y0),n=f.ReadInt32();
            if((uint)y>=h||y%block!=0||seen[y/block])throw new InvalidDataException();
            seen[y/block]=true;
            int rows=Math.Min(block,h-y),size=w*rows*bytesPerPixel;
            if(n<1||n>size)throw new InvalidDataException();
            if(n==size)f.BaseStream.ReadExactly(raw,0,n);
            else {
                if(compression==0)throw new InvalidDataException();
                using var bytes=new MemoryStream(f.ReadBytes(n),false);
                using var zip=new ZLibStream(bytes,CompressionMode.Decompress);
                zip.ReadExactly(predicted,0,size);
                if(zip.ReadByte()!=-1)throw new InvalidDataException();
                for(int j=1;j<size;j++)predicted[j]=unchecked((byte)(predicted[j-1]+predicted[j]-128));
                for(int j=0;j<size;j++)raw[j]=predicted[(j&1)*(size/2)+j/2];
            }
            int pos=0;
            for(int r=0;r<rows;r++){
                foreach(var (component,step) in channels){
                    for(int i=0;i<w;i++,pos+=step){
                        float value=step==2?(float)BitConverter.ToHalf(raw,pos):BitConverter.ToSingle(raw,pos);
                        if(!float.IsFinite(value))throw new InvalidDataException();
                        if(component<3)pixels[i][component]=Math.Clamp(value,0,65504);
                    }
                }
                env.Scanline(y+r,pixels);
            }
        }
        return env.Pixels();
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
    static byte[] Bake(Vector3[] env,CancellationToken token){
        var workers=new ParallelOptions{MaxDegreeOfParallelism=2,CancellationToken=token};
        var sky=new Integrator(env);
        using var bytes=new MemoryStream();
        using var writer=new BinaryWriter(bytes);
        for(int m=0;m<=6;m++){
            int w=m==6?64:W>>m,h=w/2;
            var data=m==0?env:new Vector3[w*h];
            if(m>0)Parallel.For(0,h,workers,y=>{
                for(int x=0;x<w;x++)data[y*w+x]=sky.Evaluate(Texel(x,y,w),Math.Min(1,m/5f));
            });
            foreach(var p in data){
                writer.Write((Half)p.X);writer.Write((Half)p.Y);writer.Write((Half)p.Z);writer.Write((Half)1);
            }
        }
        return bytes.ToArray();
    }
}
