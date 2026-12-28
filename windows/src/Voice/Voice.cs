using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Threading;

namespace Miu;

internal sealed record Voice328Entry(DateTimeOffset At,long Item,string Kind,string Source,string Emotion,int Stream,int Pending,string Detail);

internal sealed class Voice : IDisposable
{
    sealed record Item(long Id,string Text,string Emotion,Action Start,Action End,bool Wave=false);
    readonly Store s; readonly Dispatcher owner=Dispatcher.CurrentDispatcher; readonly Queue<Item> queue=new();
    readonly Queue<Voice328Entry> history=new(); readonly DispatcherTimer guard;
    readonly string mic="miurec"+U.Id(); readonly Func<string,StringBuilder,int,int> device;
    Voice328Sapi sapi; Item current; int stream; long serial,since; bool started,sawEnd,paused,stopping,closed,pumping,posted,capturing;
    int CurrentVolume=>Math.Clamp(s.Int("volume",85),0,100);
    string file,playFile; IDisposable recordHold,playHold;
    public bool Recording {get;private set;} public DateTime RecordingStartedUtc {get;private set;}
    public bool IsSpeaking {get;private set;} public bool IsPaused=>paused; public int QueueLength=>queue.Count;
    public string Status=>closed?"已关闭":Recording?"正在录音":s.Bool("mute")?"已静音":paused?"已暂停":IsSpeaking?"正在播放":current!=null||queue.Count!=0?"等待播放":LastResult;
    public string LastResult {get;private set;}="空闲";
    public event Action<bool,string> SpeakingChanged;
    public IReadOnlyList<Voice328Entry> PlaybackHistory=>history.ToArray();
    public string AppliedVoice=>sapi?.VoiceName; public string AppliedOutput=>sapi?.OutputName;
    public int? AppliedVolume=>sapi?.Volume; public int? AppliedRate=>sapi?.Rate;
    internal (int state,int stream,int last,int hresult,bool done) NativeStatus()=>sapi.Read();
    internal bool HasSapi=>sapi!=null;
    internal bool WatcherRunning=>guard.IsEnabled;

    [DllImport("winmm.dll",CharSet=CharSet.Unicode)] static extern int mciSendString(string command,StringBuilder result,int size,IntPtr hwnd);
    public Voice(Store s):this(s,(cmd,r,n)=>mciSendString(cmd,r,n,IntPtr.Zero)){}
    internal Voice(Store store,Func<string,StringBuilder,int,int> mci){s=store;device=mci;guard=new(DispatcherPriority.Background,owner){Interval=TimeSpan.FromMilliseconds(140)};guard.Tick+=Watch;}
    void Check(){owner.VerifyAccess();ObjectDisposedException.ThrowIf(closed,this);}
    Voice328Sapi Sapi()=>sapi??=new(owner,OnNative);
    public List<string> Voices(){Check();return Sapi().Voices();}
    public List<string> Outputs(){Check();return Sapi().Outputs();}
    void Log(string kind,string source,string detail="",Item item=null){item??=current;if(history.Count==100)history.Dequeue();history.Enqueue(new(DateTimeOffset.Now,item?.Id??0,kind,source,item?.Emotion??"",stream,queue.Count,detail));}
    void Call(Action callback){try{callback?.Invoke();}catch(Exception e){Log("callback-error","dispatcher",e.GetType().Name);}}
    void Signal(bool active,string emotion){if(IsSpeaking==active)return;IsSpeaking=active;var listeners=SpeakingChanged;if(listeners!=null)foreach(Action<bool,string> f in listeners.GetInvocationList())Call(()=>f(active,emotion));}
    bool Blocked=>closed||stopping||capturing||Recording||s.Bool("mute");
    public bool EnqueueCompanion(string text,string emotion,Action onStart=null,Action onEnd=null)
    {
        Check();if(Blocked||queue.Count>=24)return false;
        string words=Voice328Text.Prepare(text);if(words.Length==0)return false;
        var item=new Item(++serial,words,emotion??"",onStart,onEnd);queue.Enqueue(item);Log("queued","fifo",item:item);if(paused)guard.Start();Schedule();return true;
    }
    void Schedule(){if(posted||closed||paused||stopping||pumping||current!=null||queue.Count==0)return;posted=true;owner.BeginInvoke(DispatcherPriority.Normal,new Action(()=>{posted=false;if(!closed)Pump();}));}
    void Pump()
    {
        if(pumping||current!=null||paused||stopping||closed||queue.Count==0)return;
        if(Blocked){StopAll("已抑制语音");return;}
        pumping=true;try{
            current=queue.Dequeue();started=sawEnd=false;since=Stopwatch.GetTimestamp();
            int strength=U.I(s.P,"voiceExpression",s.Int("moodVoice",65));
            stream=Sapi().Speak(current.Text,s.Get("voice"),s.Get("ttsDevice","系统默认"),Voice328Text.Rate(s.Int("rate",0),current.Emotion,strength),CurrentVolume);
            Log("submitted","SAPI.Speak");guard.Start();
        }catch(Exception e){Failure(e);}finally{pumping=false;Schedule();}
    }
    void OnNative(Voice328Sapi from,int id,bool begin)
    {
        if(closed||stopping||from!=sapi||current==null||id!=stream)return;
        if(Blocked){StopAll("已抑制语音");return;}
        try{if(begin){Started("SAPI.StartStream");return;}var state=sapi.Read();if(state.hresult<0){Failure(Marshal.GetExceptionForHR(state.hresult)??new IOException("SAPI 朗读出错"));return;}
            // Native events can precede the audio driver's done flag. Do not issue the next stream until drained.
            sawEnd=true;Log("end-stream","SAPI.EndStream",$"state={state.state};current={state.stream};last={state.last};hr={state.hresult};done={state.done}");
            if(state.done)Finish("completed","SAPI.EndStream","播放完成");
        }catch(Exception e){Failure(e);}
    }
    void Started(string source){var item=current;if(item==null||started)return;started=true;Log("start",source);if(!paused)Signal(true,item.Emotion);if(current==item)Call(item.Start);}
    void Finish(string kind,string source,string result)
    {
        var item=current;if(item==null)return;bool didStart=started;
        Log(kind,source);current=null;stream=0;started=sawEnd=false;guard.Stop();LastResult=result;
        if(item.Wave)CloseWave();Signal(false,item.Emotion);if(didStart)Call(item.End);Schedule();
    }
    void Watch(object sender,EventArgs args)
    {
        if(closed)return;if(Blocked){StopAll("已抑制语音");return;}if(paused||current==null)return;
        try{
            if(!sawEnd&&Stopwatch.GetElapsedTime(since).TotalMilliseconds<1000)return;
            var st=sapi.Read();if(st.hresult<0)throw Marshal.GetExceptionForHR(st.hresult)??new IOException("SAPI 状态异常");
            if(!started&&st.state==2&&st.stream==stream)Started("SAPI.Status.Speaking");
            else if(st.done&&st.last==stream){if(started)Finish("completed","SAPI.WaitUntilDone","播放完成");else Finish("unobserved","SAPI.WaitUntilDone","已结束，未观察到开始事件");}
        }catch(Exception e){Failure(e);}
    }
    // Explicit preview or manual WAV playback interrupts; automatic messages use the FIFO above.
    public void Speak(string text){Check();if(Blocked)return;var words=Voice328Text.Prepare(text,false);if(words.Length==0)return;Stop();queue.Enqueue(new(++serial,words,"",null,null));Pump();}
    public void Pause(){Check();if(paused||Blocked)return;try{if(current!=null)sapi.Pause();paused=true;if(current!=null){Log("paused","device");Signal(false,current.Emotion);guard.Start();}else if(queue.Count!=0)guard.Start();}catch(Exception e){Failure(e);}}
    public void Resume(){Check();if(!paused)return;if(Blocked){StopAll("已抑制语音");return;}try{if(current!=null)sapi.Resume();paused=false;if(current!=null){Log("resumed","device");if(started)Signal(true,current.Emotion);}else guard.Stop();Schedule();}catch(Exception e){Failure(e);}}
    public void Stop(){owner.VerifyAccess();if(!closed)StopAll(s.Bool("mute")?"已静音":"已停止");}
    void StopAll(string reason)
    {
        if(stopping)return;stopping=true;guard.Stop();try{
            if(queue.Count!=0)Log("discarded","fifo",queue.Count.ToString());queue.Clear();string result=reason;
            if(current!=null&&sapi!=null){try{if(paused)sapi.Resume();sapi.Purge();Log("purged","SAPI.WaitUntilDone","done=True");}catch(Exception e){result="停止语音时设备出错："+e.Message;}finally{DropSapi();}} // SAPI may recycle a stream number after purge. Retire its event source before admitting another item.
            paused=false;if(current!=null)Finish("interrupted","stop",result);LastResult=result;
        }finally{stopping=false;}
    }
    void DropSapi(){var old=sapi;sapi=null;old?.Dispose();}
    void Failure(Exception err){Log("error","device",err.GetType().Name+": "+err.Message);StopAll("语音设备出错："+err.Message);}
    string Command(string cmd,bool read=false){var buf=read?new StringBuilder(64):null;int rc=device(cmd,buf,buf?.Capacity??0);if(rc!=0)throw new IOException("音频设备返回错误 "+rc);return buf?.ToString();}
    void ReleaseFile(ref string path,ref IDisposable hold){try{if(path!=null)File.Delete(path);}catch(IOException){Log("cleanup-error","cache");}catch(UnauthorizedAccessException){Log("cleanup-error","cache");}finally{path=null;hold?.Dispose();hold=null;}}
    public void Play(byte[] wav)
    {
        Check();if(Blocked)return;ArgumentNullException.ThrowIfNull(wav);Stop();current=new(++serial,null,"",null,null,true);
        try{playHold=s.HoldStorage();playFile=Path.Combine(s.CacheRoot,"voice-"+U.Id()+".wav");File.WriteAllBytes(playFile,wav);
            since=Stopwatch.GetTimestamp();stream=Sapi().PlayWave(playFile,s.Get("voice"),s.Get("ttsDevice","系统默认"),CurrentVolume);Log("submitted","SAPI.SpeakStream");guard.Start();}
        catch(Exception e){Failure(e);throw;}
    }
    void CloseWave(){try{sapi?.CloseWave();}finally{ReleaseFile(ref playFile,ref playHold);}}
    public void Record()
    {
        Check();if(Recording||capturing)return;capturing=true;
        try{StopAll("开始录音，已清空语音队列");recordHold=s.HoldStorage();file=Path.Combine(s.CacheRoot,"mic-"+U.Id()+".wav");
            Command("open new type waveaudio alias "+mic);Command("set "+mic+" time format milliseconds");Command("record "+mic+" to 60000");RecordingStartedUtc=DateTime.UtcNow;Recording=true;}
        catch{CloseRecording();throw;}finally{capturing=false;}
    }
    public byte[] End(){Check();if(!Recording)return null;try{Command("stop "+mic);Command("save "+mic+" \""+file+"\"");return File.ReadAllBytes(file);}finally{CloseRecording();}}
    void CloseRecording(){try{device("close "+mic,null,0);}finally{Recording=false;ReleaseFile(ref file,ref recordHold);}}
    public void Dispose(){owner.VerifyAccess();if(closed)return;closed=true;try{StopAll("已关闭");}finally{guard.Stop();guard.Tick-=Watch;try{if(recordHold!=null)CloseRecording();}finally{SpeakingChanged=null;DropSapi();}}}
}
