using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using static Miu.WorkView;

namespace Miu;

sealed partial class Desk {
    void AudioWorkflow326(ComboBox choices,List<MediaAsset326> assets){
        Section("转录与字幕");
        bool offline=s.Bool("localStt");
        string target=offline?L("使用 Windows 本机听写，音频保留在本机。","Windows dictation keeps audio on this device."):
            string.IsNullOrWhiteSpace(s.Get("stt"))?L("请在模型设置中选择转写模型，或在语音设置中启用本机听写。","Choose a transcription model or enable local dictation in Voice settings."):
            L("仅将选区音频发送至 ","Only selected audio goes to ")+s.Get("stt")+L("。",".");
        var info=Text(target+L("字幕时间按音频片段划分。"," Timestamps mark audio segments."),12,"muted",true);
        info.Margin=new Thickness(0,0,0,8);body.Children.Add(info);
        var from=Field("开始秒数","0");
        var max=Field("最多处理秒数（单次最多 120）","40");
        var result=Field("转录结果","",4);result.IsReadOnly=true;
        var cues=new List<MediaCue326>();
        var feedback=Text("",12,"secondary",true);body.Children.Add(feedback);
        var buttons=Tools();
        var run=Command(Words.T("开始选区转录"),"\uE720",null,"uiButton");buttons.Children.Add(run);
        CancellationTokenSource active=null;
        var cancel=Command(Words.T("取消转录"),"\uE71A",()=>active?.Cancel(),"uiButton");
        cancel.Visibility=Visibility.Collapsed;buttons.Children.Add(cancel);
        MediaAsset326 Current()=>choices.SelectedIndex>=0&&choices.SelectedIndex<assets.Count?assets[choices.SelectedIndex]:null;
        var export=Btn("导出字幕或文本",()=>{
            if(cues.Count==0)return;
            var path=Save(Words.English?"MIU-transcript.srt":"MIU-转录.srt","SRT|*.srt|WebVTT|*.vtt|TXT|*.txt|Markdown|*.md");
            if(path!=null)File.WriteAllText(path,Transcript(cues,Path.GetExtension(path)),new UTF8Encoding(false));
        });
        buttons.Children.Add(export);export.IsEnabled=false;
        string currentId=null,summary=null;
        choices.SelectionChanged+=(_,_)=>{
            var item=Current();
            if(item==null||currentId==item.Id&&summary==item.Summary)return;
            currentId=item.Id;summary=item.Summary;active?.Cancel();
            cues.Clear();feedback.Text="";result.Clear();export.IsEnabled=false;
            var range=Engine.SavedRange(item);
            from.Text=(range?.StartSeconds??0).ToString("0.###",CultureInfo.InvariantCulture);
            max.Text=(range==null?40:Math.Min(120,range.EndSeconds.Value-range.StartSeconds)).ToString("0.###",CultureInfo.InvariantCulture);
        };
        run.Unloaded+=(_,_)=>active?.Cancel();
        void Working(bool running){
            run.Visibility=running?Visibility.Collapsed:Visibility.Visible;
            cancel.Visibility=running?Visibility.Visible:Visibility.Collapsed;
            from.IsEnabled=max.IsEnabled=choices.IsEnabled=!running;
            export.IsEnabled=!running&&cues.Count>0;
        }
        run.Click+=async(_,_)=>{
            var asset=Current();if(asset==null||active!=null)return;
            if(!double.TryParse(from.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out var start)||!double.IsFinite(start)||start<0||
                !double.TryParse(max.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out var length)||!double.IsFinite(length)||length<=0||length>120){
                feedback.Text=L("请输入有效起点和时长，最多 120 秒。","Choose a valid start and a duration up to 120 seconds.");return;
            }
            if(!offline&&string.IsNullOrWhiteSpace(s.Get("stt"))){feedback.Text=target;return;}
            using var task=CancellationTokenSource.CreateLinkedTokenSource(e.PC.Stopper.Token);
            active=task;var ct=task.Token;Working(true);
            try{
                using var hold=s.HoldStorage();
                await InspectorIndex326.VerifyOriginal(e,asset,ct);
                var path=e.Attachments.PathOf(asset);
                var media=await Media326.ProbeAsync(path,ct);
                if(!media.HasAudio)throw new IOException(L("所选文件没有音轨。","This file has no audio track."));
                var limit=Math.Min(media.DurationSeconds,start+length);
                if(limit<=start)throw new IOException(L("起点已超出媒体时长。","The start is past the end of the file."));
                cues.Clear();result.Clear();
                for(double t=start;t<limit;t+=20){
                    ct.ThrowIfCancellationRequested();double end=Math.Min(t+20,limit);
                    feedback.Text=L("正在转录  ","Transcribing  ")+$"{t:0.###} – {end:0.###} s";
                    var sub=await Video326.AnalyzeAsync(path,e.Attachments.Cache("audio"),new(t,end,0,true,false),ct);
                    try{
                        if(!File.Exists(sub.AudioPath))throw new IOException(L("未能提取音轨。","Could not extract audio."));
                        string text=offline?await MediaTools.Parse("stt",sub.AudioPath,ct):await e.AI.Transcribe(await File.ReadAllBytesAsync(sub.AudioPath,ct),ct);
                        ct.ThrowIfCancellationRequested();
                        if(Current()?.Id!=asset.Id||e.Books.Session!=asset.Sid)throw new OperationCanceledException();
                        if(string.IsNullOrWhiteSpace(text))continue;
                        text=U.Safe(text);
                        var src=$"转录 {Video326.Stamp(t)}–{Video326.Stamp(end)}";
                        InspectorIndex326.SaveTranscript(e,asset,src,text);
                        cues.Add(new(t,end,text));result.Text=Transcript(cues,".txt");
                    }finally{Directory.Delete(sub.Directory,true);}
                }
                feedback.Text=cues.Count==0?L("这段音频里未识别到文字。","No speech recognized in this range."):L("已加入当前素材的文字索引。","Transcript saved with this item.");
            }catch(OperationCanceledException){feedback.Text=L("已停止转录。","Transcription stopped.");}
            catch(Exception error){feedback.Text=WorkError(error);}
            finally{active=null;Working(false);}
        };
    }

    internal static string Transcript(List<MediaCue326> cues,string extension){
        var ext=extension.ToLowerInvariant();
        string Stamp(double time)=>ext==".srt"?Video326.Stamp(time).Replace('.',','):Video326.Stamp(time);
        if(ext is not (".srt" or ".vtt"))return string.Join("\n",cues.Select(c=>Stamp(c.StartSeconds)+"  "+c.Text));
        return (ext==".vtt"?"WEBVTT\n\n":"")+string.Join("\n\n",cues.Select((c,i)=>
            (i+1)+"\n"+Stamp(c.StartSeconds)+" --> "+Stamp(c.EndSeconds)+"\n"+c.Text))+"\n";
    }
}
