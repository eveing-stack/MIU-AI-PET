using System;
using System.IO;
using System.Collections.Generic;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Miu;

// A shared palette prevents brightness flicker. Index zero is reserved for one-bit transparency.
internal sealed class GifStream
{
    readonly BinaryWriter file;
    readonly int size;
    readonly byte[] nearest=new byte[32768],block=new byte[255];
    readonly Dictionary<int,int> codes=new(4096);
    int fill,bits,held,width;
    internal GifStream(Stream target,byte[] first,int size){
        file=new BinaryWriter(target,System.Text.Encoding.ASCII,true);this.size=size;
        file.Write("GIF89a"u8);file.Write((ushort)size);file.Write((ushort)size);
        file.Write((byte)0xf7);file.Write((ushort)0);
        int step=Math.Max(1,size/320),samples=0;
        var opaque=new byte[3*((size+step-1)/step)*((size+step-1)/step)];
        for(int y=0;y<size;y+=step)
        for(int x=0;x<size;x+=step){
            int offset=(y*size+x)*4;
            if(first[offset+3]<128)continue;
            for(int k=0;k<3;k++)opaque[samples++]=first[offset+k];
        }
        if(samples==0)throw new InvalidDataException("Empty GIF frame.");
        int w=Math.Min(256,samples/3),h=samples/(w*3);
        var selected=new BitmapPalette(BitmapSource.Create(w,h,96,96,PixelFormats.Bgr24,null,opaque,w*3),255).Colors;
        var palette=new List<Color>(selected);
        for(int i=0;i<256;i++){
            var color=i==0||i>palette.Count?Colors.Black:palette[i-1];
            file.Write(color.R);file.Write(color.G);file.Write(color.B);
        }
        for(int key=0;key<nearest.Length;key++){
            int r=((key>>10)&31)*8+4,g=((key>>5)&31)*8+4,b=(key&31)*8+4;
            int best=int.MaxValue;
            for(int i=0;i<palette.Count;i++){
                var c=palette[i];int dr=r-c.R,dg=g-c.G,db=b-c.B;
                int error=dr*dr*2+dg*dg*3+db*db*2;
                if(error<best){best=error;nearest[key]=(byte)(i+1);}
            }
        }
        file.Write(new byte[]{0x21,0xff,11});file.Write("NETSCAPE2.0"u8);file.Write(new byte[]{3,1,0,0,0});
    }
    void Flush(){
        if(fill>0){file.Write((byte)fill);file.Write(block,0,fill);fill=0;}
    }
    void Send(int code){
        held|=code<<bits;bits+=width;
        while(bits>=8){
            block[fill++]=(byte)held;held>>=8;bits-=8;
            if(fill==block.Length)Flush();
        }
    }
    internal void Write(byte[] bgra,int delay){
        file.Write(new byte[]{0x21,0xf9,4,9});file.Write((ushort)Math.Max(1,delay));file.Write((ushort)0);
        file.Write((byte)0x2c);file.Write(0);file.Write((ushort)size);file.Write((ushort)size);file.Write((byte)0);file.Write((byte)8);
        codes.Clear();fill=bits=held=0;width=9;Send(256);
        int next=258,prefix=-1;
        ReadOnlySpan<int> dither=[-4,0,-3,1,2,-2,3,-1,-3,1,-4,0,3,-1,2,-2];
        for(int y=0,p=0;y<size;y++)
        for(int x=0;x<size;x++,p+=4){
            int index=0;
            if(bgra[p+3]>=128){
                int d=dither[(y&3)*4+(x&3)];
                int r=Math.Clamp(bgra[p+2]+d,0,255),g=Math.Clamp(bgra[p+1]+d,0,255),b=Math.Clamp(bgra[p]+d,0,255);
                index=nearest[((r>>3)<<10)|((g>>3)<<5)|(b>>3)];
            }
            if(prefix<0){prefix=index;continue;}
            int pair=(prefix<<8)|index;
            if(codes.TryGetValue(pair,out int existing)){prefix=existing;continue;}
            Send(prefix);
            if(next<4096){
                if(next==(1<<width))width++;
                codes.Add(pair,next++);
            }else{Send(256);codes.Clear();width=9;next=258;}
            prefix=index;
        }
        Send(prefix);
        if(next==(1<<width)&&width<12)width++;
        Send(257);
        if(bits>0)block[fill++]=(byte)held;
        Flush();file.Write((byte)0);
    }
}
