using System;
using System.Buffers.Binary;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Miu;

public static partial class Video326
{
    // A thumbnail represents the centre of one evenly spaced bin on the file's time axis.
    internal static async Task<byte[][]> Filmstrip(MediaInfo326 info,CancellationToken ct){
        var track=info.Tracks.First(t=>t.Type=="video");
        double duration=info.DurationSeconds;
        const int count=18;
        var folder=Path.Combine(Path.GetTempPath(),"miu-strip-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string Thumb(int i)=>Path.Combine(folder,i+".jpg");
        try{
            const string scale="scale=w=240:h=136:force_original_aspect_ratio=decrease:force_divisible_by=2:out_range=full,format=yuvj420p";
            Task Sample(string[] input,string filters,int frames,string output)=>Ff(info.Path,input,new[]{
                "-map","0:"+track.Index,"-an","-sn","-vf",filters+scale,"-frames:v",frames.ToString(),
                "-threads","1","-q:v","3","-c:v","mjpeg","-f","image2","-start_number","0",output},ct,36);
            if(info.Backend!="FFprobe")
                await MediaFoundation326.Frames(info.Path,folder,0,duration,count,ct).ConfigureAwait(false);
            else if(duration<=60||info.Container=="gif"){
                await Sample(Array.Empty<string>(),$"fps=fps={count}/{N(duration)}:start_time=0:round=near,",count,Path.Combine(folder,"%d.jpg")).ConfigureAwait(false);
            }else{
                // Sparse seeks avoid decoding all the intervening frames of a long recording.
                for(int i=0;i<count;i++){
                    ct.ThrowIfCancellationRequested();
                    await Sample(new[]{"-ss",N(duration*(i+.5)/count)},"",1,Thumb(i)).ConfigureAwait(false);
                }
            }
            var result=new byte[count][];
            for(int i=0;i<count;i++){
                ct.ThrowIfCancellationRequested();
                if(File.Exists(Thumb(i)))result[i]=await File.ReadAllBytesAsync(Thumb(i),ct).ConfigureAwait(false);
            }
            if(result.All(b=>b==null))throw new IOException("没有可显示的缩略图。");
            return result;
        }finally{Directory.Delete(folder,true);}
    }

    internal static async Task<(float[] Peaks,float[] Rms)> Waveform(MediaInfo326 info,int track,CancellationToken ct){
        var peaks=new float[8192];var rms=new float[peaks.Length];var samples=new int[peaks.Length];
        void Decode(Stream input,CancellationToken token){
            PcmBlocks(input,token,(bytes,count,unit,cursor)=>{
                // Use elapsed time rather than sample count so a short track leaves a silent tail.
                double step=peaks.Length/(info.DurationSeconds*unit);
                for(int i=0;i<count;i++){
                    int bin=(int)((cursor+i)*step);
                    if(bin>=peaks.Length)break;
                    float sample=Math.Abs((int)BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(2*i)))/32768f;
                    if(sample>peaks[bin])peaks[bin]=sample;
                    rms[bin]+=sample*sample;samples[bin]++;
                }
            });
        }
        if(info.Backend=="FFprobe"){
            int channels=info.Tracks.First(t=>t.Type=="audio"&&t.Index==track).Channels;
            await Ff(info.Path,Array.Empty<string>(),new[]{"-map","0:"+track,"-vn","-sn","-t",N(info.DurationSeconds),
                "-af","aresample=24000:async=1:first_pts=0","-ac",channels==1?"1":"2","-c:a","pcm_s16le","-f","wav","pipe:1"},
                ct,120,consume:Decode).ConfigureAwait(false);
        }else{
            string file=Path.Combine(Path.GetTempPath(),"miu-wave-"+Guid.NewGuid().ToString("N")+".wav");
            try{
                await MediaFoundation326.Audio(info.Path,file,0,info.DurationSeconds,ct).ConfigureAwait(false);
                using var stream=File.OpenRead(file);
                Decode(stream,ct);
            }finally{File.Delete(file);}
        }
        for(int i=0;i<rms.Length;i++)if(samples[i]>0)rms[i]=MathF.Sqrt(rms[i]/samples[i]);
        return (peaks,rms);
    }

    // WAV from a pipe has an open-ended data chunk. Disk exports have a known length.
    static void PcmBlocks(Stream stream,CancellationToken ct,Action<byte[],int,int,long> block){
        using var reader=new BinaryReader(stream,Encoding.ASCII,true);
        string Four()=>Encoding.ASCII.GetString(reader.ReadBytes(4));
        if(Four()!="RIFF")throw new IOException("音轨未导出为 WAV。");
        reader.ReadUInt32();
        if(Four()!="WAVE")throw new IOException("WAV 头无效。");
        int unit=0;
        while(true){
            ct.ThrowIfCancellationRequested();
            string tag=Four();
            uint size=reader.ReadUInt32();
            if(tag=="data"&&unit>0){
                bool pipe=!stream.CanSeek&&size==uint.MaxValue;
                long remaining=pipe?long.MaxValue:size,cursor=0;
                var buffer=new byte[2*unit];
                while(remaining>0){
                    ct.ThrowIfCancellationRequested();
                    int want=(int)Math.Min(buffer.Length,remaining);
                    int used=stream.ReadAtLeast(buffer.AsSpan(0,want),want,false);
                    if((used!=want&&!pipe)||used%2!=0)throw new IOException("WAV 数据不完整。");
                    if(used==0)break;
                    block(buffer,used/2,unit,cursor);
                    cursor+=used/2;remaining-=used;
                    if(used<want)break;
                }
                if(cursor==0)throw new IOException("没有解码出音频采样。");
                return;
            }
            if(size>1048576)throw new IOException("WAV 头过大。");
            var chunk=reader.ReadBytes((int)(size+(size&1)));
            if(tag=="fmt "&&chunk.Length>=16){
                int fmt=BitConverter.ToUInt16(chunk),channels=BitConverter.ToUInt16(chunk,2),rate=BitConverter.ToInt32(chunk,4);
                if(fmt is not (1 or 65534)||BitConverter.ToUInt16(chunk,14)!=16||rate is <1 or >192000||channels is <1 or >8)
                    throw new IOException("不支持的 PCM 格式。");
                unit=rate*channels;
            }
        }
    }
}