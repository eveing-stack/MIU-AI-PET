using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Miu;

public sealed record VideoOptions326(double StartSeconds=0,double? EndSeconds=null,int MaxFrames=6,bool ExtractAudio=true,bool ExtractSubtitles=true,int? AudioStream=null,int? SubtitleStream=null);
public sealed record MediaFrame326(double Seconds,string Path,string Reason,double Change);
public sealed record ApiFrame326(double Seconds,string MimeType,byte[] Bytes) { public bool ApproximateTime {get;init;} }
public sealed record MediaCue326(double StartSeconds,double EndSeconds,string Text);
public sealed record AudioLevel326(double StartSeconds,double EndSeconds,double Rms);
public sealed class VideoResult326
{
    public MediaInfo326 Info {get; internal set;} public double StartSeconds {get; internal set;} public double EndSeconds {get; internal set;}
    public string Directory {get; internal set;} public List<MediaFrame326> Frames {get;}=new(); public List<MediaCue326> Subtitles {get;}=new(); public List<AudioLevel326> AudioTimeline {get;}=new(); public List<string> Notes {get;}=new();
    public string AudioPath {get;internal set;} public string SubtitlePath {get;internal set;} public string SheetPath {get;internal set;} public string ShotListPath {get;internal set;}
}
public static partial class Video326
{
    const int MaxBudget=16; const double AudioLimit=300; const int Width=640,Height=360;
    static string N(double n)=>Media326.N(n);
    internal static string Stamp(double n)=>TimeSpan.FromSeconds(n).ToString(@"d\.hh\:mm\:ss\.fff",CultureInfo.InvariantCulture).TrimStartDay();
    static string TrimStartDay(this string s)=>s.StartsWith("0.",StringComparison.Ordinal)?s[2..]:s;
    sealed record Candidate(double Time,string File,byte[] Signature,double Change);
    static byte[] Signature(string file){using var bitmap=new Bitmap(file);using var small=new Bitmap(12,8);using(var g=Graphics.FromImage(small)){g.InterpolationMode=InterpolationMode.HighQualityBilinear;g.DrawImage(bitmap,0,0,12,8);}var bytes=new byte[12*8*3];int k=0;for(int y=0;y<8;y++)for(int x=0;x<12;x++){var p=small.GetPixel(x,y);bytes[k++]=p.R;bytes[k++]=p.G;bytes[k++]=p.B;}return bytes;}
    static double Diff(byte[] a,byte[] b){if(a==null)return 0;int sum=0;for(int k=0;k<b.Length;k++)sum+=Math.Abs(a[k]-b[k]);return sum/(255d*b.Length);}
    static Task<(string Out,string Err)> Ff(string path,IEnumerable<string> input,IEnumerable<string> output,CancellationToken ct,int seconds=24,bool trace=false,Action<Stream,CancellationToken> consume=null)=>Media326.Run("ffmpeg",new[]{"-hide_banner","-nostdin","-nostats","-n","-loglevel",trace?"info":"error","-filter_threads","1"}.Concat(Media326.InputPolicy).Concat(new[]{"-threads","2"}).Concat(input).Concat(new[]{"-i",path}).Concat(output),ct,seconds,consume:consume);
    public static async Task<VideoResult326> AnalyzeAsync(string path,string outputDirectory,VideoOptions326 options,CancellationToken ct=default){if(options==null)throw new ArgumentNullException(nameof(options));if(options.MaxFrames<0||options.MaxFrames>MaxBudget||!double.IsFinite(options.StartSeconds)||options.StartSeconds<0||options.EndSeconds is double e&&(!double.IsFinite(e)||e<=options.StartSeconds))throw new ArgumentOutOfRangeException(nameof(options),"帧预算须为 0–16，时间区间须有效。");
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);timeout.CancelAfter(TimeSpan.FromSeconds(165));try{return await Analyze(path,outputDirectory,options,timeout.Token).ConfigureAwait(false);}catch(OperationCanceledException)when(!ct.IsCancellationRequested){throw new TimeoutException("媒体任务达到 165 秒预算。");}}
    static async Task<VideoResult326> Analyze(string path,string output,VideoOptions326 o,CancellationToken ct){var info=await Media326.ProbeAsync(path,ct).ConfigureAwait(false);var start=o.StartSeconds;var end=Math.Min(o.EndSeconds??info.DurationSeconds,info.DurationSeconds);if(end<=start)throw new IOException("媒体时长未知或选定区间超出文件。");var work=Path.Combine(Path.GetFullPath(output),"av-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(work);var r=new VideoResult326{Info=info,StartSeconds=start,EndSeconds=end,Directory=work};bool ok=false;
        try{var video=info.Tracks.FirstOrDefault(x=>x.Type=="video");if(video!=null&&o.MaxFrames>0){try{await Frames(r,video,o.MaxFrames,ct).ConfigureAwait(false);}catch(Exception ex)when(ex is IOException or TimeoutException){r.Notes.Add("关键帧："+ex.Message);}if(r.Frames.Count==0)r.Notes.Add("未解码出区间内的画面。");}
        MediaTrack326 Track(string kind,int? id){if(id.HasValue)return info.Tracks.FirstOrDefault(t=>t.Type==kind&&t.Index==id)??throw new ArgumentException("所选轨道不存在："+kind);return info.Tracks.FirstOrDefault(t=>t.Type==kind);}
        if(o.ExtractAudio&&Track("audio",o.AudioStream) is {} a){var file=Path.Combine(work,"audio.wav");try{double len=Math.Min(AudioLimit,end-start);if(info.Backend=="FFprobe")await Ff(info.Path,new[]{"-ss",N(start)},new[]{"-t",N(len),"-map","0:"+a.Index,"-vn","-sn","-ac","1","-ar","16000","-c:a","pcm_s16le",file},ct,40).ConfigureAwait(false);else await MediaFoundation326.Audio(info.Path,file,start,len,ct).ConfigureAwait(false);Levels(file,start,r.AudioTimeline,ct);r.AudioPath=file;if(len<end-start)r.Notes.Add("音频时间线仅覆盖选区前 300 秒。");}catch(Exception ex)when(ex is IOException or TimeoutException or InvalidDataException){File.Delete(file);r.Notes.Add("音频："+ex.Message);}}
        if(o.ExtractSubtitles&&Track("subtitle",o.SubtitleStream) is {} sub){try{await Captions(r,sub,ct).ConfigureAwait(false);}catch(Exception ex)when(ex is IOException or TimeoutException){r.Notes.Add("字幕："+ex.Message);}}if(info.Backend=="Windows WinRT"&&o.ExtractSubtitles&&video!=null)r.Notes.Add("Windows 后备组件未枚举字幕流。");
        if(r.Frames.Count>0){r.SheetPath=Path.Combine(work,"contact-sheet.jpg");Sheet(r);}
        r.ShotListPath=Path.Combine(work,"shot-list.csv");var csv=new StringBuilder("sample_start_s,sample_end_s,selection,change_score,preview\r\n");for(int i=0;i<r.Frames.Count;i++){var f=r.Frames[i];csv.AppendLine(string.Join(",",N(f.Seconds),N(i+1<r.Frames.Count?r.Frames[i+1].Seconds:end),f.Reason,N(f.Change),Path.GetFileName(f.Path)));}await File.WriteAllTextAsync(r.ShotListPath,csv.ToString(),new UTF8Encoding(true),ct).ConfigureAwait(false);ct.ThrowIfCancellationRequested();ok=true;return r;
        }finally{if(!ok)Directory.Delete(work,true);}}
    static async Task Frames(VideoResult326 r,MediaTrack326 track,int budget,CancellationToken ct){var all=new List<Candidate>();var temp=Path.Combine(r.Directory,"candidates");Directory.CreateDirectory(temp);try{int count=Math.Min(budget*3,Math.Max(1,(int)Math.Min(48,Math.Ceiling((r.EndSeconds-r.StartSeconds)*Math.Clamp(track.FrameRate>0?track.FrameRate:12,1,60)))));byte[] prev=null;
        if(r.Info.Backend!="FFprobe"){if(r.Info.Backend=="Windows WinRT")r.Notes.Add("Windows 缩略图时间为请求位置（最邻近帧），不是解码 PTS。");await MediaFoundation326.Frames(r.Info.Path,temp,r.StartSeconds,r.EndSeconds,count,ct).ConfigureAwait(false);}
        for(int i=0;i<count;i++){ct.ThrowIfCancellationRequested();double seek=r.StartSeconds+(r.EndSeconds-r.StartSeconds)*i/count;string f=Path.Combine(temp,i+".jpg");double time=seek;
            if(r.Info.Backend=="FFprobe"){var input=(seek==0||r.Info.Container=="gif")?new[]{"-copyts","-start_at_zero"}:new[]{"-copyts","-start_at_zero","-ss",N(seek)};var res=await Ff(r.Info.Path,input,new[]{"-map","0:"+track.Index,"-an","-sn","-frames:v","1","-vf",$"select='gte(t,{N(seek)})',scale=w={Width}:h={Height}:force_original_aspect_ratio=decrease:force_divisible_by=2:out_range=full,format=yuvj420p,showinfo","-threads","1","-q:v","4","-c:v","mjpeg","-f","image2","-update","1",f},ct,15,true).ConfigureAwait(false);var m=Regex.Match(res.Err,@"\bn:\s*0\s+pts:\s*-?\d+\s+pts_time:\s*([-+\d.eE]+)");if(!m.Success||!double.TryParse(m.Groups[1].Value,NumberStyles.Float,CultureInfo.InvariantCulture,out time))continue;}
            if(File.Exists(Path.Combine(temp,i+".time")))time=Media326.Number(File.ReadAllText(Path.Combine(temp,i+".time")));if(!File.Exists(f)||new FileInfo(f).Length==0||!double.IsFinite(time)||time+0.00001<r.StartSeconds||time>=r.EndSeconds||all.Count>0&&time<=all[^1].Time+0.00001)continue;var sig=Signature(f);all.Add(new(time,f,sig,Diff(prev,sig)));prev=sig;}
        // Keep interval coverage; choose the largest sampled change in each bin. The first frame anchors the interval.
        for(int bin=0;bin<budget;bin++){double t0=r.StartSeconds+(r.EndSeconds-r.StartSeconds)*bin/budget,t1=r.StartSeconds+(r.EndSeconds-r.StartSeconds)*(bin+1)/budget;var group=all.Where(c=>c.Time>=t0-1e-7&&c.Time<t1-1e-7).ToArray();if(group.Length==0)continue;var best=group.OrderByDescending(c=>c.Change).First();bool change=bin>0&&best.Change>=0.09;var c=change?best:group[0];var filename=Path.Combine(r.Directory,$"frame-{r.Frames.Count+1:00}.jpg");File.Move(c.File,filename);r.Frames.Add(new(c.Time,filename,change?"画面变化候选":"区间采样",c.Change));}
        }finally{Directory.Delete(temp,true);}}
    static async Task Captions(VideoResult326 r,MediaTrack326 track,CancellationToken ct){var raw=Path.Combine(r.Directory,"source.srt");try{await Ff(r.Info.Path,Array.Empty<string>(),new[]{"-map","0:"+track.Index,"-t",N(r.EndSeconds),"-c:s","subrip","-fs","1048576",raw},ct,25).ConfigureAwait(false);var fi=new FileInfo(raw);if(fi.Length>=1048576)r.Notes.Add("字幕已达到 1 MiB 上限。");if(fi.Length>1200000)throw new IOException("字幕超过处理预算。");var content=(await File.ReadAllTextAsync(raw,ct).ConfigureAwait(false)).Replace("\r","");foreach(var block in Regex.Split(content.Trim(),@"\n[ \t]*\n")){var lines=block.Split('\n');int i=Array.FindIndex(lines,l=>l.Contains(" --> "));if(i<0)continue;var parts=lines[i].Split(" --> ");if(parts.Length!=2)continue;double Time(string s){var m=Regex.Match(s,@"^(\d+):(\d{2}):(\d{2})[,.](\d{3})");return m.Success?Media326.Number(m.Groups[1].Value)*3600+Media326.Number(m.Groups[2].Value)*60+Media326.Number(m.Groups[3].Value)+Media326.Number(m.Groups[4].Value)/1000:-1;}var a=Math.Max(r.StartSeconds,Time(parts[0]));var b=Math.Min(r.EndSeconds,Time(parts[1]));if(b>a){r.Subtitles.Add(new(a,b,string.Join("\n",lines.Skip(i+1))));if(r.Subtitles.Count==500){r.Notes.Add("字幕时间线最多保留 500 条。");break;}}}if(r.Subtitles.Count>0){r.SubtitlePath=Path.Combine(r.Directory,"timeline.srt");static string ST(double s)=>$"{(int)(s/3600):00}:{TimeSpan.FromSeconds(s):mm\\:ss\\,fff}";await File.WriteAllTextAsync(r.SubtitlePath,string.Join("\r\n\r\n",r.Subtitles.Select((c,i)=>$"{i+1}\r\n{ST(c.StartSeconds)} --> {ST(c.EndSeconds)}\r\n{c.Text}"))+"\r\n",ct).ConfigureAwait(false);}}finally{File.Delete(raw);}}
    static void Levels(string f,double start,List<AudioLevel326> levels,CancellationToken ct){
        using var fs=File.OpenRead(f);
        PcmBlocks(fs,ct,(bytes,count,unit,cursor)=>{
            double sq=0;
            for(int j=0;j<count;j++){
                double v=BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(2*j))/32768d;
                sq+=v*v;
            }
            levels.Add(new(start+cursor/(double)unit,start+(cursor+count)/(double)unit,Math.Sqrt(sq/count)));
        });
    }
    static void Sheet(VideoResult326 r){int cols=Math.Min(4,r.Frames.Count),rows=(r.Frames.Count+cols-1)/cols;using var sheet=new Bitmap(cols*224,rows*156);using var g=Graphics.FromImage(sheet);g.Clear(Color.FromArgb(24,29,36));using var font=new Font(FontFamily.GenericMonospace,11,FontStyle.Regular,GraphicsUnit.Pixel);for(int i=0;i<r.Frames.Count;i++){var f=r.Frames[i];using var img=Image.FromFile(f.Path);int x=i%cols*224,y=i/cols*156;double k=Math.Min(208d/img.Width,120d/img.Height);float w=(float)(img.Width*k),h=(float)(img.Height*k);g.DrawImage(img,x+(224-w)/2,y+6+(120-h)/2,w,h);g.DrawString($"{i+1:00}   {Stamp(f.Seconds)}",font,Brushes.White,x+8,y+132);}sheet.Save(r.SheetPath,ImageFormat.Jpeg);}
    public static async Task<IReadOnlyList<ApiFrame326>> FramesForApiAsync(string path,VideoOptions326 options,CancellationToken ct=default){var root=Path.GetTempPath();var r=await AnalyzeAsync(path,root,options with {ExtractAudio=false,ExtractSubtitles=false},ct).ConfigureAwait(false);try{if(r.Info.HasVideo&&options.MaxFrames>0&&r.Frames.Count==0)throw new IOException("未取得可发送的画面。"+string.Join("；",r.Notes));var list=new List<ApiFrame326>();foreach(var f in r.Frames)list.Add(new ApiFrame326(f.Seconds,"image/jpeg",await File.ReadAllBytesAsync(f.Path,ct).ConfigureAwait(false)){ApproximateTime=r.Info.Backend=="Windows WinRT"});return list;}finally{Directory.Delete(r.Directory,true);}}
    internal static async Task<LocalResult326> ReadAttachmentAsync(string path,MediaAsset326 asset,string cacheRoot,string thumbnail,CancellationToken ct){var cache=Path.Combine(cacheRoot,"media326");var r=await AnalyzeAsync(path,cache,new VideoOptions326(),ct).ConfigureAwait(false);try{var answer=new LocalResult326{Summary=$"{r.Info.Summary}。实际解码 {r.Frames.Count} 个预览帧、{r.AudioTimeline.Count} 段音量、{r.Subtitles.Count} 条字幕。",Limited=r.Notes.Count>0||(r.Frames.Count+r.AudioTimeline.Count+r.Subtitles.Count==0)};foreach(var f in r.Frames)answer.Chunks.Add(new(Stamp(f.Seconds),f.Reason+"；本地已解码画面，未做语义识别。"));foreach(var c in r.Subtitles)answer.Chunks.Add(new(Stamp(c.StartSeconds)+"–"+Stamp(c.EndSeconds),c.Text));if(r.AudioTimeline.Count>0){var first=r.AudioTimeline[0];var last=r.AudioTimeline[^1];answer.Chunks.Add(new(Stamp(first.StartSeconds)+"–"+Stamp(last.EndSeconds),$"已提取 PCM 音频，{r.AudioTimeline.Count} 个音量区段；未转录语音。"));}if(r.Notes.Count>0)answer.Summary+=" "+string.Join("；",r.Notes);if(r.Frames.Count>0){string temp=thumbnail+"."+Guid.NewGuid().ToString("N")+".tmp";try{using(var bmp=new Bitmap(r.Frames[0].Path))bmp.Save(temp,ImageFormat.Png);ct.ThrowIfCancellationRequested();File.Move(temp,thumbnail,true);answer.Preview=thumbnail;}finally{File.Delete(temp);}}return answer;}finally{Directory.Delete(r.Directory,true);}}
}
