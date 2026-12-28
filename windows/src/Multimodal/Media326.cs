using System;
using System.Buffers;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Miu;

public sealed record MediaTrack326(int Index, string Type, string Codec, string Language, int Width, int Height, int SampleRate, int Channels, double FrameRate, long? FrameCount);
public sealed record MediaInfo326(string Path, string Container, double DurationSeconds, IReadOnlyList<MediaTrack326> Tracks, string Backend)
{
    public bool HasVideo => Tracks.Any(t=>t.Type=="video");
    public bool HasAudio => Tracks.Any(t=>t.Type=="audio");
    public string Summary => $"{Container} · {TimeSpan.FromSeconds(DurationSeconds):g} · "+string.Join(" / ",Tracks.Select(t=>t.Type switch {"video"=>$"{t.Codec} {t.Width}×{t.Height}","audio"=>$"{t.Codec} {t.SampleRate} Hz {t.Channels} 声道",_=>$"{t.Type} {t.Codec}"}));
}
public static class Media326
{
    static readonly HashSet<string> Extensions = new(".mp4 .m4v .mov .mkv .webm .avi .wmv .asf .flv .mpg .mpeg .ts .m2ts .gif .mp3 .wav .flac .aac .m4a .ogg .oga .opus .wma".Split(' '),StringComparer.OrdinalIgnoreCase);
    public static bool Supports(string path)=>!string.IsNullOrWhiteSpace(path)&&Extensions.Contains(Path.GetExtension(path));
    internal static string Bin(string name)=>Path.Combine(AppContext.BaseDirectory,"assets","ffmpeg326","bin",name+".exe");
    public static bool HasBundledTools=>File.Exists(Bin("ffprobe"))&&File.Exists(Bin("ffmpeg"));
    internal static string Local(string path){if(string.IsNullOrWhiteSpace(path))throw new IOException("缺少本地媒体文件。");var p=Path.GetFullPath(path);if(p.StartsWith(@"\\",StringComparison.Ordinal)||p.IndexOf(':',2)>=0||!File.Exists(p))throw new IOException("请选择已有的本地媒体文件。");return p;}
    // Only ordinary single-file containers. Excludes playlist/concat/script/image-sequence demuxers.
    internal static readonly string[] InputPolicy={"-protocol_whitelist","file","-format_whitelist","mov,matroska,webm,avi,asf,flv,mpeg,mpegts,ogg,wav,mp3,aac,flac,gif", "-probesize","8388608","-analyzeduration","5000000","-max_alloc","134217728"};
    internal static string N(double n)=>n.ToString("0.######",CultureInfo.InvariantCulture);
    internal static double Number(string s){return double.TryParse(s,NumberStyles.Float,CultureInfo.InvariantCulture,out var n)&&double.IsFinite(n)?n:0;}
    internal static async Task<(string Out,string Err)> Run(string name,IEnumerable<string> args,CancellationToken ct,int seconds=20,int outputLimit=1048576,Action<Stream,CancellationToken> consume=null)
    {
        ct.ThrowIfCancellationRequested();var pi=new ProcessStartInfo(Bin(name)){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,WorkingDirectory=Path.GetDirectoryName(Bin(name))};
        foreach(var a in args)pi.ArgumentList.Add(a);using var p=Process.Start(pi)??throw new IOException("无法启动媒体组件。");
        using var timer=CancellationTokenSource.CreateLinkedTokenSource(ct);timer.CancelAfter(TimeSpan.FromSeconds(seconds));void Stop(){try{p.Kill(true);}catch(InvalidOperationException){}}
        using var reg=timer.Token.Register(Stop);
        async Task<string> Read(Stream stream,int cap){using var ms=new MemoryStream();var buf=ArrayPool<byte>.Shared.Rent(8192);try{int n;while((n=await stream.ReadAsync(buf.AsMemory(0,8192),timer.Token).ConfigureAwait(false))>0){if(ms.Length+n>cap){Stop();throw new IOException("媒体组件输出超过预算。");}ms.Write(buf,0,n);}return Encoding.UTF8.GetString(ms.ToArray());}finally{ArrayPool<byte>.Shared.Return(buf);}}
        async Task<string> Output(){
            var stream=p.StandardOutput.BaseStream;
            if(consume==null)return await Read(stream,outputLimit).ConfigureAwait(false);
            try{
                await Task.Run(()=>consume(stream,timer.Token),timer.Token).ConfigureAwait(false);
                await stream.CopyToAsync(Stream.Null,timer.Token).ConfigureAwait(false);
                return "";
            }catch{Stop();throw;}
        }
        var stdout=Output();var stderr=Read(p.StandardError.BaseStream,196608);
        try{await Task.WhenAll(stdout,stderr,p.WaitForExitAsync()).ConfigureAwait(false);timer.Token.ThrowIfCancellationRequested();}
        catch(Exception)when(timer.IsCancellationRequested){ct.ThrowIfCancellationRequested();throw new TimeoutException(WorkView.L("本地媒体处理超时。","Local media processing timed out."));}
        if(p.ExitCode!=0)throw new IOException(WorkView.L(
            "无法处理此媒体。文件可能已损坏或格式不受支持，请检查文件或换一种格式。",
            "This media file may be damaged or unsupported. Check the file or try another format."));
        return(await stdout.ConfigureAwait(false),await stderr.ConfigureAwait(false));
    }
    public static async Task<MediaInfo326> ProbeAsync(string path,CancellationToken ct=default){path=Local(path);if(!HasBundledTools)return await Task.Run(()=>MediaFoundation326.Probe(path,ct),ct).ConfigureAwait(false);
        var args=new[]{"-v","error"}.Concat(InputPolicy).Concat(new[]{"-show_entries","format=format_name,duration:stream=index,codec_type,codec_name,width,height,sample_rate,channels,avg_frame_rate,nb_frames,duration:stream_tags=language:stream_disposition=attached_pic","-of","json","-i",path});var data=await Run("ffprobe",args,ct).ConfigureAwait(false);using var doc=JsonDocument.Parse(data.Out);var root=doc.RootElement;var fmt=root.GetProperty("format");static string S(JsonElement o,string k)=>o.TryGetProperty(k,out var v)?v.ToString():"";static int I(JsonElement o,string k)=>int.TryParse(S(o,k),out int n)?n:0;var tracks=new List<MediaTrack326>();double duration=Number(S(fmt,"duration"));foreach(var s in root.GetProperty("streams").EnumerateArray()){if(s.TryGetProperty("disposition",out var disp)&&I(disp,"attached_pic")!=0)continue;var rate=S(s,"avg_frame_rate").Split('/');var fps=rate.Length==2&&Number(rate[1])>0?Number(rate[0])/Number(rate[1]):0;tracks.Add(new(I(s,"index"),S(s,"codec_type"),S(s,"codec_name"),s.TryGetProperty("tags",out var tags)?S(tags,"language"):"",I(s,"width"),I(s,"height"),I(s,"sample_rate"),I(s,"channels"),fps,long.TryParse(S(s,"nb_frames"),out long count)?count:null));duration=Math.Max(duration,Number(S(s,"duration")));}if(tracks.Count==0)throw new IOException("没有可读取的媒体轨道。");if(!double.IsFinite(duration)||duration<0||duration>TimeSpan.MaxValue.TotalSeconds-1)throw new IOException("媒体时长异常。");return new(path,S(fmt,"format_name"),duration,tracks,"FFprobe");}
}

// The stock Windows PowerShell host supplies the WinRT projection on Windows Desktop.
// Only this fixed script is executable; untrusted paths/values travel separately via environment variables.
internal static class MediaFoundation326
{
    const string Script="""
$ErrorActionPreference='Stop'; $ProgressPreference='SilentlyContinue'; [Console]::OutputEncoding=[Text.UTF8Encoding]::new($false)
Add-Type -AssemblyName System.Runtime.WindowsRuntime
$sf=[Windows.Storage.StorageFile,Windows.Storage,ContentType=WindowsRuntime]; $clip=[Windows.Media.Editing.MediaClip,Windows.Media.Editing,ContentType=WindowsRuntime]; $track=[Windows.Media.Editing.BackgroundAudioTrack,Windows.Media.Editing,ContentType=WindowsRuntime];$videoProp=[Windows.Storage.FileProperties.VideoProperties,Windows.Storage.FileProperties,ContentType=WindowsRuntime];$musicProp=[Windows.Storage.FileProperties.MusicProperties,Windows.Storage.FileProperties,ContentType=WindowsRuntime];$profile=[Windows.Media.MediaProperties.MediaEncodingProfile,Windows.Media.MediaProperties,ContentType=WindowsRuntime];$sample=[Windows.Media.MediaProperties.AudioEncodingProperties,Windows.Media.MediaProperties,ContentType=WindowsRuntime];$thumb=[Windows.Graphics.Imaging.ImageStream,Windows.Graphics.Imaging,ContentType=WindowsRuntime];$methods=[System.WindowsRuntimeSystemExtensions].GetMethods()|Where-Object {$_.Name -eq 'AsTask' -and $_.IsGenericMethod -and $_.GetParameters().Count -eq 1};$task=($methods|Where-Object {$_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1'}|Select-Object -First 1);$progressTask=($methods|Where-Object {$_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperationWithProgress`2'}|Select-Object -First 1)
function WaitOp($op,$type){$t=$task.MakeGenericMethod($type).Invoke($null,@($op));$t.GetAwaiter().GetResult()}
function Append($collection,$type,$item){$list=[System.Collections.Generic.ICollection`1].MakeGenericType($type);$list.GetMethod('Add').Invoke($collection,@($item))}; function AsNumber($s){[double]::Parse($s,[cultureinfo]::InvariantCulture)}
try{$f=WaitOp ($sf::GetFileFromPathAsync($env:MIU326_INPUT)) $sf;$audioOnly=@('.mp3','.wav','.flac','.aac','.m4a','.ogg','.oga','.opus','.wma') -contains [IO.Path]::GetExtension($f.Path).ToLowerInvariant();$comp=New-Object 'Windows.Media.Editing.MediaComposition,Windows.Media.Editing,ContentType=WindowsRuntime';$start=AsNumber $env:MIU326_START;$span=AsNumber $env:MIU326_SPAN
if($audioOnly){$a=WaitOp ($track::CreateFromFileAsync($f)) $track;$ad=$a.GetAudioEncodingProperties();$dur=$a.OriginalDuration.TotalSeconds;$vd=$null}else{$v=WaitOp ($clip::CreateFromFileAsync($f)) $clip;$vd=$v.GetVideoEncodingProperties();$dur=$v.OriginalDuration.TotalSeconds;$ad=$null;if($v.EmbeddedAudioTracks.Count -gt 0){$ad=$v.EmbeddedAudioTracks[0].GetAudioEncodingProperties()}}
if($env:MIU326_MODE -eq 'probe'){$tracks=@();if($vd){$rate=0;if($vd.FrameRate.Denominator){$rate=$vd.FrameRate.Numerator/[double]$vd.FrameRate.Denominator};$tracks+=@{Index=0;Type='video';Codec=$vd.Subtype;Language='';Width=$vd.Width;Height=$vd.Height;Channels=0;SampleRate=0;FrameRate=$rate}};if($ad){$tracks+=@{Index=$tracks.Count;Type='audio';Codec=$ad.Subtype;Language='';Width=0;Height=0;Channels=$ad.ChannelCount;SampleRate=$ad.SampleRate;FrameRate=0}};[Console]::WriteLine((@{Tracks=$tracks;DurationSeconds=$dur}|ConvertTo-Json -Compress -Depth 5));exit 0}
if($env:MIU326_MODE -eq 'audio'){if($audioOnly){$item=$a}else{$item=$v};$item.TrimTimeFromStart=[TimeSpan]::FromSeconds($start);$item.TrimTimeFromEnd=[TimeSpan]::FromSeconds([Math]::Max(0,$dur-$start-$span));if($audioOnly){Append $comp.BackgroundAudioTracks $track $a;$base=$clip::CreateFromColor([Windows.UI.Colors,Windows.UI,ContentType=WindowsRuntime]::Black,[TimeSpan]::FromSeconds($span));Append $comp.Clips $clip $base}else{Append $comp.Clips $clip $v};[IO.File]::WriteAllBytes($env:MIU326_OUTPUT,[byte[]]@());$dest=WaitOp ($sf::GetFileFromPathAsync($env:MIU326_OUTPUT)) $sf;$enc=$profile::CreateWav([Windows.Media.MediaProperties.AudioEncodingQuality]::Medium);$enc.Audio=$sample::CreatePcm(16000,1,16);$op=$comp.RenderToFileAsync($dest,[Windows.Media.Editing.MediaTrimmingPreference]::Precise,$enc);$t=$progressTask.MakeGenericMethod([Windows.Media.Transcoding.TranscodeFailureReason,Windows.Media.Transcoding,ContentType=WindowsRuntime],[double]).Invoke($null,@($op));$res=$t.GetAwaiter().GetResult();if($res.ToString() -ne 'None'){throw $res.ToString()};exit 0}
Append $comp.Clips $clip $v;$count=[int]$env:MIU326_COUNT;$k=[Math]::Min(640/[double]$vd.Width,360/[double]$vd.Height);for($i=0;$i -lt $count;$i++){$target=$start+$span*$i/$count;$img=WaitOp ($comp.GetThumbnailAsync([TimeSpan]::FromSeconds($target),[int][Math]::Max(1,$vd.Width*$k),[int][Math]::Max(1,$vd.Height*$k),[Windows.Media.Editing.VideoFramePrecision]::NearestFrame)) $thumb;try{$net=[System.IO.WindowsRuntimeStreamExtensions]::AsStreamForRead($img);$dest=[IO.File]::Create([IO.Path]::Combine($env:MIU326_OUTPUT,"$i.native"));try{$net.CopyTo($dest)}finally{$dest.Dispose();$net.Dispose()}}finally{$img.Dispose()}};exit 0
}catch{[Console]::Error.WriteLine($_.Exception.GetBaseException().Message);exit 1}
""";
    static async Task<string> Native(string mode,string path,string output,double start,double span,int count,CancellationToken ct){ct.ThrowIfCancellationRequested();var pi=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe")){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};foreach(var s in new[]{"-NoProfile","-NonInteractive","-EncodedCommand",Convert.ToBase64String(Encoding.Unicode.GetBytes(Script))})pi.ArgumentList.Add(s);pi.Environment["MIU326_MODE"]=mode;pi.Environment["MIU326_INPUT"]=path;pi.Environment["MIU326_OUTPUT"]=output;pi.Environment["MIU326_START"]=Media326.N(start);pi.Environment["MIU326_SPAN"]=Media326.N(span);pi.Environment["MIU326_COUNT"]=count.ToString(CultureInfo.InvariantCulture);using var p=Process.Start(pi);using var timer=CancellationTokenSource.CreateLinkedTokenSource(ct);timer.CancelAfter(TimeSpan.FromSeconds(mode=="probe"?18:60));using var reg=timer.Token.Register(()=>{try{p.Kill(true);}catch(InvalidOperationException){}});var stdout=p.StandardOutput.ReadToEndAsync();var stderr=p.StandardError.ReadToEndAsync();await p.WaitForExitAsync().ConfigureAwait(false);var err=await stderr.ConfigureAwait(false);var text=await stdout.ConfigureAwait(false);ct.ThrowIfCancellationRequested();if(timer.IsCancellationRequested)throw new TimeoutException("Windows 媒体处理超时。");if(p.ExitCode!=0)throw new IOException("Windows 无法解码此媒体："+err[..Math.Min(460,err.Length)]);return text.Trim();}
    static bool Gif(string path)=>Path.GetExtension(path).Equals(".gif",StringComparison.OrdinalIgnoreCase);
    static (System.Drawing.Imaging.FrameDimension Dim,double[] Times,double End) GifTimes(System.Drawing.Image img){var dim=new System.Drawing.Imaging.FrameDimension(img.FrameDimensionsList[0]);int count=img.GetFrameCount(dim);if(count>6000||(long)img.Width*img.Height>16000000)throw new IOException("GIF 尺寸或帧数超过预算。");byte[] d=img.PropertyIdList.Contains(0x5100)?img.GetPropertyItem(0x5100).Value:Array.Empty<byte>();var times=new double[count];double s=0;for(int i=0;i<count;i++){times[i]=s;int h=d.Length>=4*i+4?BitConverter.ToInt32(d,4*i):10;s+=h>0?h/100d:0.1;}return(dim,times,s);}
    public static MediaInfo326 Probe(string path,CancellationToken ct){ct.ThrowIfCancellationRequested();if(Gif(path)){using var img=System.Drawing.Image.FromFile(path);var m=GifTimes(img);return new(path,"GIF",m.End,new[]{new MediaTrack326(0,"video","GIF","",img.Width,img.Height,0,0,m.Times.Length/m.End,m.Times.Length)},"Windows GIF");}var s=Native("probe",path,"",0,0,0,ct).GetAwaiter().GetResult();using var doc=JsonDocument.Parse(s);var root=doc.RootElement;var tracks=root.GetProperty("Tracks").Deserialize<MediaTrack326[]>();return new(path,Path.GetExtension(path).TrimStart('.'),root.GetProperty("DurationSeconds").GetDouble(),tracks,"Windows WinRT");}
    public static async Task Frames(string path,string output,double start,double end,int count,CancellationToken ct){if(Gif(path)){using var img=System.Drawing.Image.FromFile(path);var m=GifTimes(img);for(int i=0;i<count;i++){ct.ThrowIfCancellationRequested();var at=start+(end-start)*i/count;int index=Array.BinarySearch(m.Times,at);if(index<0)index=Math.Max(0,~index-1);img.SelectActiveFrame(m.Dim,index);double scale=Math.Min(640d/img.Width,360d/img.Height);using var b=new System.Drawing.Bitmap(img,Math.Max(1,(int)(img.Width*scale)),Math.Max(1,(int)(img.Height*scale)));b.Save(Path.Combine(output,i+".jpg"),System.Drawing.Imaging.ImageFormat.Jpeg);File.WriteAllText(Path.Combine(output,i+".time"),Media326.N(m.Times[index]));}return;}await Native("frames",path,output,start,end-start,count,ct).ConfigureAwait(false);for(int i=0;i<count;i++){using var img=System.Drawing.Image.FromFile(Path.Combine(output,i+".native"));img.Save(Path.Combine(output,i+".jpg"),System.Drawing.Imaging.ImageFormat.Jpeg);}}
    public static Task Audio(string path,string file,double start,double len,CancellationToken ct)=>Native("audio",path,file,start,len,0,ct);
}
