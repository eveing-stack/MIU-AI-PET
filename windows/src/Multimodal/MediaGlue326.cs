using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using static Miu.WorkView;

namespace Miu;

sealed partial class Engine {
    // The selection lives with the attachment. The image cache can be cleared independently.
    internal static VideoOptions326 SavedRange(MediaAsset326 asset){
        if(asset?.Kind!="视频"||string.IsNullOrEmpty(asset.Summary))return null;
        var lines=asset.Summary.Split('\n');
        if(lines.Length<2||!(lines[1].StartsWith("选区  ")||lines[1].StartsWith("Range  ")))return null;
        var pair=lines[1].Split("  ",2)[1].Split(" – ");
        if(pair.Length!=2||!TimeSpan.TryParse(pair[0],CultureInfo.InvariantCulture,out var from)||
            !TimeSpan.TryParse(pair[1],CultureInfo.InvariantCulture,out var to)||to<=from)
            throw new IOException(L("请重新选择视频区间。","Select the clip again."));
        int count=lines.Length<3?4:lines[2].Count(c=>c is ',' or '、')+1;
        return new(from.TotalSeconds,to.TotalSeconds,Math.Clamp(count,1,16),false,true);
    }

    internal static bool MatchesRange(string source,VideoOptions326 range){
        if(range==null||!source.StartsWith("转录 ",StringComparison.Ordinal))return true;
        var pair=source[3..].Split('–');
        return pair.Length==2&&TimeSpan.TryParse(pair[0],CultureInfo.InvariantCulture,out var from)
            &&TimeSpan.TryParse(pair[1],CultureInfo.InvariantCulture,out var to)
            &&from.TotalSeconds>=range.StartSeconds&&to.TotalSeconds<=range.EndSeconds;
    }

    static string RangeTitle(double from,double to)=>L("选区","Range")+"  "+Video326.Stamp(from)+" – "+Video326.Stamp(to);

    internal string FrameFolder(MediaAsset326 a,bool writeSelection=false){
        if(!StorageMedia326.HashName(a.Hash)||!Guid.TryParseExact(a.Id,"N",out _))throw new IOException("无效的视频引用");
        string shared=Path.Combine(Attachments.Cache("av"),a.Hash);
        string custom=Path.Combine(shared,"av-"+a.Id);
        StoragePaths.Plain(custom);
        return writeSelection||SavedRange(a)!=null||File.Exists(Path.Combine(custom,"frames.json"))?custom:shared;
    }

    internal async Task<LocalResult326> AnalyzeAv326(string path,MediaAsset326 a,CancellationToken ct){
        var info=await Media326.ProbeAsync(path,ct);
        if(!info.HasVideo){
            Directory.CreateDirectory(Path.GetDirectoryName(Attachments.Thumb(a)));
            return await Video326.ReadAttachmentAsync(path,a,S.CacheRoot,Attachments.Thumb(a),ct);
        }
        var saved=SavedRange(a);var root=FrameFolder(a);var index=Path.Combine(root,"frames.json");
        var frames=new List<string>();var labels=new List<string>();
        if(File.Exists(index)){
            try{
                foreach(var x in (JsonNode.Parse(File.ReadAllText(index)) as JsonArray??new()).Take(16)){
                    var rel=U.S(x,"file");
                    if(Path.GetFileName(rel)!=rel||!rel.StartsWith("frame-")||!File.Exists(Path.Combine(root,rel)))continue;
                    frames.Add(Path.Combine(root,rel));labels.Add(U.S(x,"t"));
                }
            }catch(System.Text.Json.JsonException){}
        }
        var local=new LocalResult326{Summary=info.Summary};
        if(frames.Count==0||info.Tracks.Any(t=>t.Type=="subtitle")){
            var result=await Video326.AnalyzeAsync(path,root,new(saved?.StartSeconds??0,saved?.EndSeconds,frames.Count==0?saved?.MaxFrames??4:0,false,true),ct);
            try{
                if(frames.Count==0)SaveFrames(result,root,frames,labels);
                AddCues(result,local);
            }finally{Directory.Delete(result.Directory,true);}
        }
        if(frames.Count==0){local.Summary+="；本机未提取关键帧。";return local;}
        lock(FramesByAsset)FramesByAsset[a.Id]=frames.ToArray();
        if(saved==null){
            Directory.CreateDirectory(Path.GetDirectoryName(Attachments.Thumb(a)));
            using var image=new System.Drawing.Bitmap(frames[0]);
            image.Save(Attachments.Thumb(a),System.Drawing.Imaging.ImageFormat.Png);
        }
        if(saved!=null)local.Summary+="\n"+RangeTitle(saved.StartSeconds,saved.EndSeconds.Value);
        local.Summary+="\n关键帧（按顺序）："+string.Join("、",labels);
        local.Chunks.Add(new("时间轴",local.Summary));return local;
    }

    static void AddCues(VideoResult326 result,LocalResult326 local){
        foreach(var line in result.Subtitles.Take(250))local.Chunks.Add(new($"字幕 {line.StartSeconds:F2}–{line.EndSeconds:F2}s",line.Text));
    }

    static void SaveFrames(VideoResult326 result,string folder,List<string> paths,List<string> labels){
        Directory.CreateDirectory(folder);var index=new JsonArray();
        foreach(var f in result.Frames){
            string loc=Path.Combine(folder,"frame-"+paths.Count+Path.GetExtension(f.Path));
            StoragePaths.Plain(loc);File.Copy(f.Path,loc,true);
            string time=Video326.Stamp(f.Seconds)+(result.Info.Backend=="Windows WinRT"?"（邻近帧）":"");
            paths.Add(loc);labels.Add(time);index.Add(new JsonObject{["file"]=Path.GetFileName(loc),["t"]=time});
        }
        if(paths.Count>0)U.Atomic(Path.Combine(folder,"frames.json"),index.ToJsonString());
    }

    // Only full-file previews can be shared by hash. A custom range belongs to one attachment.
    internal async Task ApplyFrames(MediaAsset326 a,VideoResult326 result,CancellationToken ct){
        if(result.Frames.Count==0)throw new IOException(L("选区内没有可用画面。","No frames in this selection."));
        if(!StoragePaths.Same(Attachments.PathOf(a),result.Info.Path))throw new IOException(L("原件已更改。","The source file has changed."));
        await InspectorIndex326.VerifyOriginal(this,a,ct);ct.ThrowIfCancellationRequested();
        if(Books.Session!=a.Sid||!Attachments.All(a.Sid).Any(t=>t.Id==a.Id&&t.Hash==a.Hash))
            throw new IOException(L("对话或素材已更改，请重新选择。","Chat or media changed. Select the file again."));
        var frames=new List<string>();var labels=new List<string>();
        SaveFrames(result,FrameFolder(a,true),frames,labels);
        var local=new LocalResult326{Summary=result.Info.Summary+"\n"+RangeTitle(result.StartSeconds,result.EndSeconds)+
            "\n"+L("关键帧（按顺序）：","Frames in order: ")+string.Join(Words.English?", ":"、",labels)};
        local.Chunks.Add(new("时间轴",local.Summary));AddCues(result,local);
        InspectorIndex326.SaveRange(this,a,local);
        lock(FramesByAsset)FramesByAsset[a.Id]=frames.ToArray();
        Attachments.Choose(a.Id,true);
    }
}

sealed partial class Desk {
    internal VideoStudio326 OpenStudio(MediaAsset326 asset){
        string file=asset==null?null:e.Attachments.PathOf(asset);
        var studio=VideoStudio326.Open(this,file);
        if(asset?.Kind=="视频")studio.Connect(file,async (result,ct)=>{
            using var hold=s.HoldStorage();
            await e.ApplyFrames(asset,result,ct);
            Note(L("选区已加入当前对话，尚未发送。","Selection added to this chat. Nothing sent."));
        });
        return studio;
    }

    internal void VideoPage326(){
        var assets=new List<MediaAsset326>();
        var left=new StackPanel{Margin=new Thickness(0,6,0,0)};
        var card=new StackPanel();left.Children.Add(Pane(card,17));
        var head=new DockPanel();card.Children.Add(head);
        var add=Command(L("导入媒体","Import media"),"\uE710",()=>SharedAttachments326.Pick(e),"uiButton");
        DockPanel.SetDock(add,Dock.Right);head.Children.Add(add);
        head.Children.Add(Text(L("当前对话的媒体","Media in this chat"),18));
        var lib=new ComboBox{Margin=new Thickness(0,12,0,9)};card.Children.Add(lib);
        AutomationProperties.SetName(lib,Words.T("当前会话媒体"));
        var description=Text("",13,"secondary",true);description.Margin=new Thickness(0,6,0,12);card.Children.Add(description);
        var film=new UniformGrid{Margin=new Thickness(-3,0,-3,10)};card.Children.Add(film);
        string MediaDetails(MediaAsset326 a){
            var meta=new List<string>();
            var format=Path.GetExtension(a.Label).TrimStart('.').ToUpperInvariant();
            if(format.Length>0&&format.Length<=8)meta.Add(format);
            var info=a.Summary.Split('\n')[0].Split('·');
            if(info.Length>1)meta.Add(info[1].Trim());
            var size=System.Text.RegularExpressions.Regex.Match(info.Last(),@"\d+×\d+");
            if(size.Success)meta.Add(size.Value.Replace("×"," × "));
            var range=Engine.SavedRange(a);
            if(range!=null)meta.Add(L("选区  ","Range  ")+ShortTime(Video326.Stamp(range.StartSeconds))+" – "+ShortTime(Video326.Stamp(range.EndSeconds.Value)));
            return string.Join("    ·    ",meta);
        }
        string ShortTime(string time)=>time.StartsWith("00:")?time[3..]:time;
        void ShowFilm(MediaAsset326 a){
            film.Children.Clear();film.Visibility=Visibility.Collapsed;
            if(a?.Kind!="视频")return;
            var frames=e.AttachmentPictures326(a);
            var times=a.Summary.Split('\n').Last().Split(new[]{"：",": "},2,StringSplitOptions.None).Last().Split(new[]{"、",", "},StringSplitOptions.None);
            if(frames.Length==0)return;
            film.Columns=frames.Length<=6?frames.Length:(frames.Length+1)/2;
            for(int i=0;i<frames.Length;i++){
                var thumb=SharedAttachments326.Picture(frames[i],230);
                if(thumb==null)continue;
                var tile=new StackPanel{Margin=new Thickness(3,0,3,5)};
                var image=new Border{CornerRadius=new CornerRadius(12),Background=new ImageBrush(thumb){Stretch=Stretch.Uniform},Width=176,Height=99};
                tile.Children.Add(new Viewbox{Child=image,MaxHeight=96,Stretch=Stretch.Uniform});
                string time=i<times.Length?times[i].Split('（')[0]:"";
                var caption=Text(time.Contains(':')?ShortTime(time):"#"+(i+1),11,"muted");
                caption.HorizontalAlignment=HorizontalAlignment.Center;caption.Margin=new Thickness(0,4,0,0);
                tile.Children.Add(caption);film.Children.Add(tile);
            }
            if(film.Children.Count>0)film.Visibility=Visibility.Visible;
        }
        MediaAsset326 Selected()=>lib.SelectedIndex>=0&&lib.SelectedIndex<assets.Count?assets[lib.SelectedIndex]:null;
        var commands=new WrapPanel();card.Children.Add(commands);
        commands.Children.Add(Command(L("打开媒体工作台","Open media studio"),"\uE8B2",()=>OpenStudio(Selected()),"primaryBtn"));
        commands.Children.Add(Command(L("查看附件","Attachments"),"\uE723",()=>Select("附件分析")));
        var range=SegmentR(left,L("发给 AI 的关键帧","Frames for the chat"),
            L("只准备选区内的画面和内嵌字幕。你可以在发送前检查内容。","Prepare images and embedded captions from this range. Review them before sending."));
        var quality=new ComboBox{ItemsSource=new[]{L("快速 · 最多 3 张","Quick · up to 3 frames"),L("标准 · 最多 6 张","Standard · up to 6 frames"),L("精细 · 最多 12 张","Detailed · up to 12 frames")},SelectedIndex=1};
        AutomationProperties.SetName(quality,Words.T("分析密度"));range.Children.Add(quality);
        var numbers=new UniformGrid{Columns=2,Margin=new Thickness(0,10,-10,0)};range.Children.Add(numbers);
        TextBox FieldFor(string label,string value,string help){
            var group=new StackPanel{Margin=new Thickness(0,0,10,0)};numbers.Children.Add(group);
            group.Children.Add(Text(label,12,"secondary"));
            var box=Input(label,help,value);box.Height=38;box.Margin=new Thickness(0,4,0,0);group.Children.Add(box);return box;
        }
        var start=FieldFor(L("起始秒数","Start (seconds)"),"0","");
        var finish=FieldFor(L("结束秒数（留空至结尾）","End (blank for full length)"),"","");
        var status=Text("",13,"secondary",true);AutomationProperties.SetLiveSetting(status,AutomationLiveSetting.Polite);
        var go=Command(Words.T("生成所选区间关键帧"),"\uE768",null,"uiButton");
        go.Margin=new Thickness(0,12,0,8);go.HorizontalAlignment=HorizontalAlignment.Left;
        range.Children.Add(go);range.Children.Add(status);
        go.Click+=async(_,_)=>{
            var a=Selected();if(a?.Kind!="视频"||!go.IsEnabled)return;
            if(!double.TryParse(start.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out double t)||!double.IsFinite(t)||t<0){
                status.Text=L("请输入有效的起点。","Enter a valid start time.");return;
            }
            double? end=null;
            if(!string.IsNullOrWhiteSpace(finish.Text)){
                if(!double.TryParse(finish.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out double t2)||!double.IsFinite(t2)||t2<=t){
                    status.Text=L("终点需晚于起点。","The end must follow the start.");return;
                }
                end=t2;
            }
            var ct=e.PC.Stopper.Token;go.IsEnabled=card.IsEnabled=quality.IsEnabled=numbers.IsEnabled=false;
            status.Text=L("正在本机提取…","Extracting locally…");
            try{
                using var hold=s.HoldStorage();
                var options=new VideoOptions326(t,end,new[]{3,6,12}[quality.SelectedIndex],false,true);
                var result=await Video326.AnalyzeAsync(e.Attachments.PathOf(a),Path.GetTempPath(),options,ct);
                try{await e.ApplyFrames(a,result,ct);}
                finally{Directory.Delete(result.Directory,true);}
                status.Text=L($"已选 {result.Frames.Count} 张画面，尚未发送。",$"{result.Frames.Count} frames selected. Nothing sent.");
            }catch(OperationCanceledException){status.Text=L("已取消。","Cancelled.");}
            catch(Exception error){status.Text=WorkError(error);}
            finally{go.IsEnabled=card.IsEnabled=quality.IsEnabled=numbers.IsEnabled=true;}
        };
        var right=new StackPanel();
        var next=SegmentR(right,L("接下来","Next steps"),L("将选定的画面用于分镜、镜头描述或提示词。","Use selected frames to write a shot list, camera notes or a prompt."));
        next.Children.Add(LinkR(L("编写分镜提示词  ›","Write a storyboard prompt  ›"),()=>{initialCreativeMode="视频运镜与分镜反推";Select("创作与提示词");}));
        next.Children.Add(LinkR(L("回到对话  ›","Return to chat  ›"),()=>Select("聊天")));
        var transcription=SliceSections("",()=>AudioWorkflow326(lib,assets))[1];
        right.Children.Add(transcription);
        string displayed=null,displaySummary=null;
        void Update(){
            var a=Selected();
            ((UIElement)range.Parent).Visibility=a?.Kind=="视频"?Visibility.Visible:Visibility.Collapsed;
            transcription.Visibility=lib.Visibility=a==null?Visibility.Collapsed:Visibility.Visible;
            status.Text="";
            try{
                description.Text=a==null?L("打开工作台可直接预览和导出本地素材。要让 MIU 分析片段，请先导入媒体。","Open the studio to preview or export a local file. To analyze a clip in chat, import it first."):MediaDetails(a);
                if(a!=null&&(displayed!=a.Id||displaySummary!=a.Summary)){
                    var saved=Engine.SavedRange(a);
                    start.Text=(saved?.StartSeconds??0).ToString("0.###",CultureInfo.InvariantCulture);
                    finish.Text=saved?.EndSeconds?.ToString("0.###",CultureInfo.InvariantCulture)??"";
                    quality.SelectedIndex=saved==null?1:saved.MaxFrames<=3?0:saved.MaxFrames<=6?1:2;
                    displayed=a.Id;displaySummary=a.Summary;
                }
                ShowFilm(a);
            }catch(Exception error)when(error is IOException or NotSupportedException or ArgumentException or UnauthorizedAccessException){
                film.Visibility=Visibility.Collapsed;description.Text=L("预览不可用，请重新生成关键帧。","Preview unavailable. Extract the frames again.");
            }
        }
        void Refresh(){
            string active=Selected()?.Id;
            assets.Clear();assets.AddRange(e.Attachments.All(e.Books.Session).Where(x=>x.Kind is "音频" or "视频"));
            lib.ItemsSource=assets.Select(x=>(Words.English?(x.Kind=="音频"?"Audio ":"Video ")+x.Num:x.Tag)+"  ·  "+x.Label).ToArray();
            lib.SelectedIndex=assets.Count==0?-1:Math.Max(0,assets.FindIndex(x=>x.Id==active));Update();
        }
        lib.SelectionChanged+=(_,_)=>Update();
        left.Loaded+=(_,_)=>{e.Attachments.Changed-=Refresh;e.Attachments.Changed+=Refresh;Refresh();};
        left.Unloaded+=(_,_)=>e.Attachments.Changed-=Refresh;
        canvas.Children.Add(SliceSplit(left,right,1.45,752));
    }
}
