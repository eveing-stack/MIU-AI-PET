using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace Miu;

// Explicit opt-in device QA. Never invoked by startup and never opens a microphone.
internal static class Voice328Checks
{
    static void Check(bool value,string message){if(!value)throw new InvalidOperationException(message);}
    static async Task Until(Func<bool> condition,Voice voice,int ms=10000){var watch=Stopwatch.StartNew();while(!condition()&&watch.ElapsedMilliseconds<ms)await Task.Delay(25);Check(condition(),"timeout: "+voice.Status+"; "+string.Join(";",voice.PlaybackHistory.TakeLast(6).Select(x=>x.Kind+":"+x.Detail)));}
    static byte[] Silence(int milliseconds){int size=16*milliseconds;using var m=new MemoryStream();using var w=new BinaryWriter(m,Encoding.ASCII,true);void Tag(string t)=>w.Write(Encoding.ASCII.GetBytes(t));Tag("RIFF");w.Write(36+size);Tag("WAVE");Tag("fmt ");w.Write(16);w.Write((short)1);w.Write((short)1);w.Write(8000);w.Write(16000);w.Write((short)2);w.Write((short)16);Tag("data");w.Write(size);w.Write(new byte[size]);return m.ToArray();}
    internal static Task Run(string evidenceDir)=>Run(evidenceDir,true);
    internal static async Task Run(string evidenceDir,bool audible)
    {
        Directory.CreateDirectory(evidenceDir);var data=Path.Combine(evidenceDir,"isolated-"+U.Id());var s=new Store(data);s.S["volume"]=0;s.S["rate"]=3;s.S["mute"]=false;
        using var v=new Voice(s);var observations=new Dictionary<string,object>();var checks=new List<string>();var transitions=new List<string>();var callbacks=new List<string>();bool allPaired=true,last=false;
        v.SpeakingChanged+=(playing,emotion)=>{allPaired&=last!=playing&&playing==v.IsSpeaking;last=playing;transitions.Add((playing?"on:":"off:")+emotion);};
        bool Add(string name,string text)=>v.EnqueueCompanion(text,name,()=>callbacks.Add("start:"+name),()=>callbacks.Add("end:"+name));
        try{
            string shortText="### 结论\n**已完成** 👩🏽‍💻 🇨🇳 1️⃣，详见[说明](https://example.invalid/qa) [[sticker:miu-cat]] [emotion:Happy]。\n```ps1\nNEVER_SPEAK_CODE\n```\n下一步：`secret-command` 请查看结果。";
            string clean=Voice328Text.Prepare(shortText);Check(clean.Contains("已完成")&&clean.Contains("说明")&&clean.Contains("请查看结果")&&!new[]{"👩","🏽","🇨","1️⃣","\u200d","\ufe0f","http","sticker","Happy","*","#","`","NEVER","secret","```"}.Any(clean.Contains),"Unicode/markup sanitation: "+clean);
            string longText=string.Concat(Enumerable.Repeat("其余资料保留在附件中。",45))+"结论：保留原稿。风险：旧设备尚未验证。下一步：先做本机测试。";
            string summary=Voice328Text.Prepare(longText);Check(summary.Contains("保留原稿")&&summary.Contains("旧设备尚未验证")&&summary.Contains("先做本机测试")&&summary.Length<=260,"extractive summary: "+summary);
            Check(Voice328Text.Prepare("😊 👨‍👩‍👧‍👦 [[sticker:miu-hello]]")==""&&Voice328Text.Prepare("```\nrun-me").Contains("聊天")&&!Voice328Text.Prepare("```\nrun-me").Contains("run-me"),"empty or unfinished code-only inputs");observations["excerpt"]=summary;checks.Add("Unicode graphemes, fenced/unclosed and inline code, markdown/sticker/URL removal; conclusion, qualification and next-step extraction");
            var voices=v.Voices();var outputs=v.Outputs();Check(voices.Count>0&&outputs.Count>1,"no installed SAPI voice/output");
            // Default Windows token first, unless the isolated harness has an explicitly selected local token.
            string selected=Environment.GetEnvironmentVariable("MIU_QA_VOICE328_VOICE")??voices[0];string output=Environment.GetEnvironmentVariable("MIU_QA_VOICE328_OUTPUT")??outputs[1];Check(voices.Contains(selected)&&outputs.Contains(output),"selected local token no longer available");
            s.S["voice"]=selected;s.S["ttsDevice"]=output;s.Save();observations["voice"]=selected;observations["output"]=output;
            v.Pause();Check(Add("A","第一句测试。")&&Add("B","第二句测试。"),"FIFO refused");await Task.Delay(200);Check(!v.IsSpeaking&&v.IsPaused&&v.QueueLength==2&&!callbacks.Any(),"idle pause leaked");v.Resume();
            await Until(()=>callbacks.Contains("end:B"),v);var terminal=v.NativeStatus();Check(terminal.done&&terminal.hresult==0&&v.AppliedVoice==selected&&v.AppliedOutput==output&&v.AppliedRate==3&&v.AppliedVolume==0,"SAPI selection/status/readback");
            Check(callbacks.SequenceEqual(new[]{"start:A","end:A","start:B","end:B"})&&v.PlaybackHistory.Count(x=>x.Source=="SAPI.EndStream"&&x.Kind=="end-stream")==2&&v.PlaybackHistory.Count(x=>x.Source=="SAPI.StartStream")==2,"actual SAPI stream event order");
            checks.Add("real SAPI FIFO: two distinct paired native starts/ends; selected voice, device, applied rate, zero-volume mechanical tests");
            string longer="这是暂停、继续和打断测试。这句话应该在说完之前停止。";
            Check(Add("C",longer)&&Add("drop",longer),"interrupt setup");await Until(()=>v.IsSpeaking,v);v.Pause();await Task.Delay(300);Check(v.IsPaused&&!v.IsSpeaking&&!callbacks.Contains("end:C")&&v.QueueLength==1,"active pause");v.Resume();Check(v.IsSpeaking,"resume");v.Stop();await Task.Delay(250);Check(!v.HasSapi&&v.PlaybackHistory.Any(x=>x.Kind=="purged"&&x.Detail=="done=True")&&!v.WatcherRunning&&v.QueueLength==0&&!v.IsSpeaking&&!callbacks.Contains("start:drop")&&callbacks.Count(x=>x=="end:C")==1,"stop did not purge");checks.Add("active pause/resume/interrupt and stale native events; discarded pending item did not start");
            Check(Add("M",longer)&&Add("discard-muted",longer),"mute setup");await Until(()=>v.IsSpeaking,v);s.S["mute"]=true;await Until(()=>!v.IsSpeaking&&!v.WatcherRunning,v);Check(!Add("refused",longer)&&!callbacks.Contains("start:discard-muted")&&!v.HasSapi&&v.QueueLength==0,"live mute");s.S["mute"]=false;checks.Add("mute while speaking drains FIFO and purges device; admission suppressed while muted");
            v.Play(Silence(900));await Until(()=>v.IsSpeaking,v);Check(Add("after-wave","好。"),"WAV queue admission");await Until(()=>callbacks.Contains("end:after-wave"),v);Check(!Directory.EnumerateFiles(s.CacheRoot,"voice-*.wav").Any()&&v.PlaybackHistory.Any(x=>x.Source=="SAPI.SpeakStream"),"WAV cleanup/drain");checks.Add("real local SAPI file-stream WAV playback (silent PCM), followed by queued SAPI and temporary-file cleanup");
            // Exercise the production recording transitions, substituting only the MCI device boundary.
            var commands=new List<string>();string mode="";using(var cap=new Voice(s,(cmd,b,n)=>{commands.Add(cmd.Split(' ')[0]);if(cmd.StartsWith("record "))mode="recording";if(cmd.StartsWith("save "))File.WriteAllBytes(cmd.Split('"')[1],Silence(20));return 0;})){
                cap.Pause();cap.EnqueueCompanion("不能播放。","drop");cap.Record();Check(mode=="recording"&&cap.Recording&&cap.QueueLength==0&&!cap.EnqueueCompanion("不能插播。","drop"),"capture gate");cap.Play(Silence(20));cap.Speak("不能插播。");Check(!cap.IsSpeaking&&cap.End()?.Length>44&&!cap.Recording&&commands.SequenceEqual(new[]{"open","set","record","stop","save","close"}),"record/end boundary");}
            checks.Add("recording transitions and capture suppression with an injected MCI recorder; no microphone opened, no audio uploaded or STT invoked");
            Check(allPaired&&!last&&!v.WatcherRunning,"unbalanced pet transitions or timer still active");
            if(audible){string receipt=Path.Combine(evidenceDir,"audible-attempt.json");bool already=File.Exists(receipt);Check(!already,"A physical-output QA attempt is already recorded here. Preserve evidence; do not replay automatically.");
            File.WriteAllText(receipt,JsonSerializer.Serialize(new {utc=DateTimeOffset.UtcNow,volume=9,selected,output,utterance="你好，语音测试结束。"},U.Opt));
            s.S["volume"]=9;s.S["rate"]=1;s.Save();int observedState=0;bool nativeActive=false;var t=Stopwatch.StartNew();
            Check(v.EnqueueCompanion("你好，语音测试结束。","Happy",()=>{var st=v.NativeStatus();observedState=st.state;nativeActive=!st.done;callbacks.Add("start:audible");},()=>callbacks.Add("end:audible")),"low-volume admission");
            await Until(()=>callbacks.Contains("end:audible"),v,15000);var final=v.NativeStatus();var live=v.PlaybackHistory.Last(x=>x.Kind=="completed");
            observations["lowVolumeResult"]=new {appliedVolume=v.AppliedVolume,appliedRate=v.AppliedRate,voice=v.AppliedVoice,output=v.AppliedOutput,elapsedMs=t.ElapsedMilliseconds,startedState=observedState,nativeActive,finalState=final.state,final.done,final.hresult,stream=live.Stream,terminalSource=live.Source};
            Check(v.AppliedVolume==9&&v.AppliedRate==2&&v.AppliedVoice==selected&&v.AppliedOutput==output&&nativeActive&&final.done&&final.hresult==0&&v.PlaybackHistory.Any(x=>x.Item==live.Item&&x.Source=="SAPI.EndStream")&&allPaired&&!last,"low-volume SAPI physical-output run");checks.Add("one low-volume physical-endpoint utterance; native stream active, EndStream, successful completion and animation off");
            }else observations["nonzeroVolumeRun"]=false;
            v.Dispose();v.Dispose();Check(!v.WatcherRunning&&v.Status=="已关闭"&&v.QueueLength==0,"idempotent cleanup");observations["ok"]=true;
        }catch(Exception e){observations["ok"]=false;observations["error"]=e.ToString();throw;}finally{observations["checks"]=checks;observations["events"]=v.PlaybackHistory;observations["petTransitions"]=transitions;observations["callbacks"]=callbacks;observations["limits"]="Device and native SAPI evidence only. No human listening, acoustic measurement, actual microphone capture, transcription, or network services. IsSpeaking denotes a running stream, regardless of system/device gain. SAPI style is local wording/rate, not neural emotion synthesis.";File.WriteAllText(Path.Combine(evidenceDir,"voice328.json"),JsonSerializer.Serialize(observations,U.Opt));}
    }
}
