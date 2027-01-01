using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Threading;
using MiuStudio;

namespace Miu;

internal enum StickerFormat {Png,Sequence,Apng,WebP,Gif}
internal sealed record StickerShot(StickerFormat Format,int Size,double Seconds,int Fps,double Yaw,double Pitch)
{
    internal int Count=>Format==StickerFormat.Png?1:(int)Math.Round(Seconds*Fps,MidpointRounding.AwayFromZero);
    internal int Delay(int frame,int frequency)=>(int)Math.Round((frame+1)*Seconds*frequency/Count)-(int)Math.Round(frame*Seconds*frequency/Count);
    internal void Validate(){
        if(!Enum.IsDefined(Format)||Size is <128 or >4096||Fps is <4 or >60||
           !double.IsFinite(Seconds)||Seconds is <.5 or >12||Math.Round(Seconds*2)!=Seconds*2||
           !double.IsFinite(Yaw)||!double.IsFinite(Pitch)||Math.Abs(Yaw)>180||Math.Abs(Pitch)>85)
            throw new ArgumentOutOfRangeException();
    }
}

// Immutable input and an independent device. No chat UI, desktop clock or rendering state is advanced by export.
internal sealed class StickerExport
{
    readonly Look look;
    readonly byte[] light;
    readonly string mood;
    readonly bool dark;
    readonly double hour;
    internal StickerExport(LookBook book,string id,string snapshot=null){
        if(!id.StartsWith("miu-",StringComparison.Ordinal)||!StickerEngine.ValidId(id))throw new InvalidDataException();
        mood=id[4..];look=StickerEngine.LookAt(book,snapshot,out _).Copy();dark=book.Dark;hour=DateTime.Now.TimeOfDay.TotalHours;
        if(look.Map!="")light=book.ReadLighting(look.Map);
    }

    internal void Save(string destination,StickerShot shot,IProgress<int> progress,CancellationToken cancel){
        shot.Validate();
        StoragePaths.Plain(destination);
        bool sequence=shot.Format==StickerFormat.Sequence;
        if(sequence&&Directory.Exists(destination))throw new IOException("目标目录已存在。 / The destination exists.");
        var tmp=destination+"."+Guid.NewGuid().ToString("N")+".part";
        int written=0;
        string FrameName(int i)=>Path.Combine(tmp,$"MIU-{i+1:D5}.png");
        try{
            cancel.ThrowIfCancellationRequested();
            using var renderer=new Optics();
            renderer.Uniform.Temp=light;renderer.Uniform.Dark=dark;renderer.Uniform.FixedHour=hour;
            var pose=new float[28];
            if(sequence)Directory.CreateDirectory(tmp);
            int size=shot.Size;
            Pose At(double u){
                var model=StickerMotion.Model(pose,mood,size,u,shot.Seconds);
                model.Yaw+=shot.Yaw*Math.PI/180;model.Pitch+=shot.Pitch*Math.PI/180;
                return model;
            }
            // Warm up the same physical instance at low resolution, ending one step before the first pose.
            double start=shot.Count==1?StickerMotion.Keyframe(mood):0;
            byte[] pixels=GC.AllocateUninitializedArray<byte>(size*size*4,pinned:true);
            int warm=size<200?64:200; // Match the mesh density used by the final viewport.
            for(int step=15;step>0;step--){
                cancel.ThrowIfCancellationRequested();
                renderer.Draw(warm,warm,look,At((start+1-step/(60*shot.Seconds))%1),-1,1,Marshal.UnsafeAddrOfPinnedArrayElement(pixels,0),warm*4,samples:1);
            }
            using(var stream=sequence?null:new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536)){
                GifStream gif=null;
                uint seq=0;
                for(int i=0;i<shot.Count;i++){
                    cancel.ThrowIfCancellationRequested();
                    var model=At(shot.Count==1?start:(double)i/shot.Count);
                    renderer.Draw(size,size,look,model,-1,1,Marshal.UnsafeAddrOfPinnedArrayElement(pixels,0),size*4,samples:8);
                    cancel.ThrowIfCancellationRequested();
                    Straight(pixels);
                    switch(shot.Format){
                        case StickerFormat.Sequence:
                            using(var item=new FileStream(FrameName(i),FileMode.CreateNew,FileAccess.Write)){
                                written++;
                                Png(item,pixels,shot,i,ref seq);
                            }
                            break;
                        case StickerFormat.Png:
                        case StickerFormat.Apng:Png(stream,pixels,shot,i,ref seq);break;
                        case StickerFormat.WebP:WebP(stream,pixels,shot,i);break;
                        case StickerFormat.Gif:
                            gif??=new GifStream(stream,pixels,size);
                            gif.Write(pixels,shot.Delay(i,100));
                            if(i+1==shot.Count)stream.WriteByte(0x3b);
                            break;
                    }
                    progress?.Report(i+1);
                }
            }
            cancel.ThrowIfCancellationRequested();
            if(sequence)Directory.Move(tmp,destination);
            else File.Move(tmp,destination,true);
        }finally{
            if(sequence&&Directory.Exists(tmp)){
                for(int i=0;i<written;i++)File.Delete(FrameName(i));
                if(Directory.GetFileSystemEntries(tmp).Length==0)Directory.Delete(tmp);
            }else if(!sequence&&File.Exists(tmp))File.Delete(tmp);
        }
    }
    static void Straight(byte[] bgra){
        for(int i=0;i<bgra.Length;i+=4){
            int a=bgra[i+3];
            if(a==255)continue;
            if(a==0){bgra[i]=bgra[i+1]=bgra[i+2]=0;continue;}
            for(int k=0;k<3;k++)bgra[i+k]=(byte)Math.Min(255,(bgra[i+k]*255+a/2)/a);
        }
    }

    static void Png(Stream output,byte[] bgra,StickerShot shot,int frame,ref uint seq){
        int size=shot.Size;
        bool motion=shot.Format==StickerFormat.Apng;
        if(frame==0||!motion){
            output.Write(new byte[]{137,80,78,71,13,10,26,10});
            var h=new byte[13];
            BinaryPrimitives.WriteInt32BigEndian(h,size);
            BinaryPrimitives.WriteInt32BigEndian(h.AsSpan(4),size);
            h[8]=8;h[9]=6;
            StickerCodec.Chunk(output,"IHDR",h);
            StickerCodec.Chunk(output,"sRGB",new byte[]{0});
            if(motion){
                var loop=new byte[8];
                BinaryPrimitives.WriteInt32BigEndian(loop,shot.Count);
                StickerCodec.Chunk(output,"acTL",loop);
            }
        }
        if(motion){
            var ctl=new byte[26];
            BinaryPrimitives.WriteUInt32BigEndian(ctl,seq++);
            BinaryPrimitives.WriteInt32BigEndian(ctl.AsSpan(4),size);
            BinaryPrimitives.WriteInt32BigEndian(ctl.AsSpan(8),size);
            BinaryPrimitives.WriteUInt16BigEndian(ctl.AsSpan(20),(ushort)(shot.Seconds*2));
            BinaryPrimitives.WriteUInt16BigEndian(ctl.AsSpan(22),(ushort)(shot.Count*2));
            StickerCodec.Chunk(output,"fcTL",ctl);
        }
        using var compressed=new MemoryStream();
        bool extra=motion&&frame!=0;
        if(extra){
            Span<byte> n=stackalloc byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(n,seq++);compressed.Write(n);
        }
        using(var z=new ZLibStream(compressed,CompressionLevel.Fastest,true)){
            var row=new byte[size*4+1];row[0]=1; // Sub filter, left predictor on straight RGBA.
            for(int y=0;y<size;y++){
                int p=y*size*4;
                int r=0,g=0,b=0,a=0;
                for(int i=1;i<row.Length;i+=4,p+=4){
                    row[i]=(byte)(bgra[p+2]-r);r=bgra[p+2];
                    row[i+1]=(byte)(bgra[p+1]-g);g=bgra[p+1];
                    row[i+2]=(byte)(bgra[p]-b);b=bgra[p];
                    row[i+3]=(byte)(bgra[p+3]-a);a=bgra[p+3];
                }
                z.Write(row);
            }
        }
        StickerCodec.Chunk(output,extra?"fdAT":"IDAT",compressed.GetBuffer().AsSpan(0,(int)compressed.Length));
        if(!motion||frame+1==shot.Count)StickerCodec.Chunk(output,"IEND",ReadOnlySpan<byte>.Empty);
    }

    const string WebpLibrary=@"assets\webp\MIU.WebP.dll";
    const DllImportSearchPath Location=DllImportSearchPath.AssemblyDirectory|DllImportSearchPath.System32;
    [DllImport(WebpLibrary,CallingConvention=CallingConvention.Cdecl),DefaultDllImportSearchPaths(Location)]
    static extern nuint MiuEncodeBGRA(byte[] pixels,int w,int h,int stride,out IntPtr compressed);
    [DllImport(WebpLibrary,CallingConvention=CallingConvention.Cdecl),DefaultDllImportSearchPaths(Location)]
    static extern void WebPFree(IntPtr compressed);
    static void WebP(FileStream stream,byte[] pixels,StickerShot shot,int frame){
        using var file=new BinaryWriter(stream,System.Text.Encoding.ASCII,true);
        void U24(int n){file.Write((ushort)n);file.Write((byte)(n>>16));}
        int size=shot.Size;
        if(frame==0){
            file.Write("RIFF"u8);file.Write(0);file.Write("WEBPVP8X"u8);
            file.Write(10);file.Write(0x12);U24(size-1);U24(size-1);
            file.Write("ANIM"u8);file.Write(6);file.Write(0);file.Write((ushort)0);
        }
        nuint count=MiuEncodeBGRA(pixels,size,size,size*4,out var data);
        try{
            if(count<20||count>int.MaxValue||data==IntPtr.Zero)throw new InvalidDataException("WebP encoding failed.");
            int n=(int)count-12;
            file.Write("ANMF"u8);file.Write(n+16);U24(0);U24(0);U24(size-1);U24(size-1);
            U24(shot.Delay(frame,1000));file.Write((byte)2); // Full-frame replacement, including transparent pixels.
            var chunk=new byte[n];Marshal.Copy(data+12,chunk,0,n);file.Write(chunk);
            if((n&1)!=0)file.Write((byte)0);
            if(stream.Length-8>uint.MaxValue)throw new IOException("WebP 超过 4 GB，请缩短时长。 / WebP exceeds 4 GB. Shorten the animation.");
        }finally{if(data!=IntPtr.Zero)WebPFree(data);}
        if(frame+1==shot.Count){stream.Position=4;file.Write((uint)(stream.Length-8));}
    }
}
