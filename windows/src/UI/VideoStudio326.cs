using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using static Miu.WorkView;

namespace Miu;

public sealed class VideoStudio326 : Window
{
    readonly TextBlock name=Text("",17),meta=Text("",12,"secondary"),status=Text("",13,"secondary",true);
    readonly TextBlock position=Text("",12,"secondary"),stageTitle=Text("",18),stageHelp=Text("",13,"secondary",true);
    readonly TextBox from=Input(L("起点（秒）","Start (s)"),"","0"),to=Input(L("终点（秒）","End (s)")),budget=Input(L("帧数上限","Max frames"),"","6");
    readonly ComboBox audio=new(),subs=new();
    readonly MediaElement player=new(){LoadedBehavior=MediaState.Manual,UnloadedBehavior=MediaState.Close,ScrubbingEnabled=true,Stretch=Stretch.Uniform};
    readonly Image preview=new(){Stretch=Stretch.Uniform,Visibility=Visibility.Collapsed};
    readonly Grid main=new(),stage=new(){ClipToBounds=true};
    readonly StackPanel left=new();
    readonly StackPanel empty=new(){HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,MaxWidth=358};
    readonly MediaTimeline seek=new();
    readonly TextBlock duration=Text("",13,"brand"),hint=Text("",12,"secondary");
    readonly StackPanel editor=new(){Margin=new Thickness(0,12,0,0),Visibility=Visibility.Collapsed};
    readonly WrapPanel tools=new(){Margin=new Thickness(0,11,0,6),Visibility=Visibility.Collapsed};
    readonly Button selectAll,playRange;
    CancellationTokenSource filmJob,waveJob;
    bool rangePlayback,editingFields;
    readonly Button open,play,markIn,markOut,cancel,analyze,attach;
    string linkedPath;
    Func<VideoResult326,CancellationToken,Task> addRange;
    readonly Button[] lanes=new Button[3];
    readonly StackPanel laneRow=new(){Orientation=Orientation.Horizontal};
    readonly ChoiceTrack laneChoice;
    readonly ListBox timeline=new(){HorizontalContentAlignment=HorizontalAlignment.Stretch,Height=139,Background=Brushes.Transparent,BorderThickness=new Thickness(0)};
    readonly StackPanel frames=new(){Orientation=Orientation.Horizontal};
    readonly ScrollViewer strip;
    readonly Border drop;
    readonly TextBlock emptyLine=Text("",13,"muted",true);
    readonly List<(Button button,Func<string> source)> exports=new();
    readonly string cache=Path.Combine(Path.GetTempPath(),"miu-video-studio-"+Guid.NewGuid().ToString("N"));
    readonly ProgressBar progress=new(){Height=3,Visibility=Visibility.Collapsed};
    MediaInfo326 info;
    VideoResult326 result;
    CancellationTokenSource active;
    bool closed,playable,playing,updating;
    int selection=-1;
    string path;

    public static VideoStudio326 Open(Window owner,string path=null){
        var w=new VideoStudio326(path);
        if(owner!=null){w.Resources=owner.Resources;if(owner.IsVisible)w.Owner=owner;}
        w.Show();return w;
    }

    public VideoStudio326(string path=null){
        Title=L("视频与音频工作台","Media studio")+"  ·  MIU";
        Width=Math.Min(1132,SystemParameters.WorkArea.Width-28);Height=Math.Min(882,SystemParameters.WorkArea.Height-28);
        MinWidth=660;MinHeight=480;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        FontFamily=new FontFamily("Segoe UI Variable Text, Microsoft YaHei UI, Segoe UI");FontSize=14;
        if(Application.Current?.Windows.OfType<Desk>().FirstOrDefault() is {} desk)Resources=desk.Resources;
        var content=new StackPanel{Margin=new Thickness(22,6,22,19)};
        var scroller=new ScrollViewer{Content=content,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        Desk.StickerWindow(this,scroller);
        var heading=new DockPanel{Margin=new Thickness(0,1,0,12)};content.Children.Add(heading);
        open=Command(L("打开媒体","Open media"),"\uE8B7",Pick,"uiButton");
        DockPanel.SetDock(open,Dock.Right);heading.Children.Add(open);
        name.Text=L("媒体时间线","Media timeline");meta.Text=L("在本机截取画面、音频和字幕。","Extract frames, audio and subtitles on this device.");
        var details=new StackPanel{Margin=new Thickness(1,0,20,0)};
        details.Children.Add(name);details.Children.Add(meta);heading.Children.Add(details);

        main.ColumnDefinitions.Add(new());main.ColumnDefinitions.Add(new(){Width=new GridLength(342)});
        for(int i=0;i<3;i++)main.RowDefinitions.Add(new(){Height=GridLength.Auto});
        content.Children.Add(main);
        main.Children.Add(left);
        drop=Pane(stage,0,"choiceGlass",15);left.Children.Add(drop);
        stage.SizeChanged+=(_,a)=>stage.Clip=new RectangleGeometry(new Rect(a.NewSize),14,14);
        stage.Children.Add(player);stage.Children.Add(preview);stage.Children.Add(empty);
        var emblem=WorkView.Icon("\uE8B2",32,"brand");
        emblem.HorizontalAlignment=HorizontalAlignment.Center;
        var medallion=Pane(emblem,15,"homeGlass",22);medallion.HorizontalAlignment=HorizontalAlignment.Center;
        medallion.Margin=new Thickness(0,0,0,17);empty.Children.Add(medallion);
        stageTitle.Text=L("把视频或音频拖到这里","Drop a video or audio file here");
        stageTitle.TextAlignment=TextAlignment.Center;empty.Children.Add(stageTitle);
        stageHelp.Text="MP4  ·  MOV  ·  MKV  ·  GIF  ·  MP3  ·  WAV";stageHelp.TextAlignment=TextAlignment.Center;
        stageHelp.Margin=new Thickness(0,6,0,0);empty.Children.Add(stageHelp);
        stage.Cursor=Cursors.Hand;stage.MouseLeftButtonUp+=(_,_)=>{if(active==null){if(info==null)Pick();else if(playable)Toggle();}};
        var transport=new DockPanel{Margin=new Thickness(0,8,0,0)};left.Children.Add(transport);
        play=Command(L("播放","Play"),"\uE768",Toggle,"primaryBtn",true);
        transport.Children.Add(play);
        markIn=Command(L("设为起点","Set start"),"\uE892",()=>from.Text=Media326.N(seek.Value));
        markOut=Command(L("设为终点","Set end"),"\uE893",()=>to.Text=Media326.N(seek.Value));
        foreach(var mark in new[]{markOut,markIn}){DockPanel.SetDock(mark,Dock.Right);transport.Children.Add(mark);}
        position.Text="00:00.000  /  00:00.000";position.FontFamily=new FontFamily("Cascadia Mono, Consolas");
        position.Margin=new Thickness(10,0,4,0);transport.Children.Add(position);
        seek.ScrubStarted+=()=>SetPlaying(false);
        seek.Edited+=SetRange;
        seek.ValueChanged+=(_,_)=>{if(!updating&&info!=null)Seek(seek.Value,false);};
        player.MediaOpened+=(_,_)=>{
            if(closed||info==null)return;playable=true;
            if(info.HasVideo&&preview.Source==null)empty.Visibility=Visibility.Collapsed;
            if(seek.Value>0)player.Position=TimeSpan.FromSeconds(seek.Value);
            Refresh();
        };
        player.MediaFailed+=(_,_)=>{
            if(closed||info==null)return;playable=false;SetPlaying(false);
            if(!info.HasVideo)hint.Text=L("系统无法播放此音频，仍可选段提取。","Playback unavailable. You can still extract audio.");
            else StageMessage(L("系统播放器无法解码","Playback unavailable"),L("仍可在本机提取时间线。","You can still extract the timeline locally."));
            Refresh();
        };
        player.MediaEnded+=(_,_)=>{if(!closed){SetPlaying(false);SetTime(seek.Maximum);}};
        var rulerBar=new DockPanel{Margin=new Thickness(0,0,0,2)};
        selectAll=Command(L("全选","Select all"),"\uE8B3",()=>SetRange(0,seek.Maximum));
        playRange=Command(L("播放选区","Play range"),"\uE768",()=>{
            SetPlaying(false);Seek(seek.In,false);SetPlaying(true,true);
        });
        foreach(var button in new[]{selectAll,playRange}){
            DockPanel.SetDock(button,Dock.Right);rulerBar.Children.Add(button);
        }
        var title=Text(L("时间线","Timeline"),16);title.VerticalAlignment=VerticalAlignment.Center;
        title.Margin=new Thickness(0,0,17,0);rulerBar.Children.Add(title);
        hint.Text=L("拖动轨道选段，拖动刻度定位。","Drag a track to select. Scrub the ruler to seek.");
        hint.ToolTip=hint.Text;hint.VerticalAlignment=VerticalAlignment.Center;rulerBar.Children.Add(hint);
        editor.Children.Add(rulerBar);
        var trackPane=Pane(seek,0,"homeGlass",13);trackPane.Padding=new Thickness(0,5,0,8);
        editor.Children.Add(trackPane);Grid.SetRow(editor,1);Grid.SetColumnSpan(editor,2);main.Children.Add(editor);

        var options=new StackPanel();var side=Pane(options,16);main.Children.Add(side);
        var selectionHeader=new DockPanel();options.Children.Add(selectionHeader);
        duration.VerticalAlignment=VerticalAlignment.Center;duration.FontFamily=position.FontFamily;
        DockPanel.SetDock(duration,Dock.Right);selectionHeader.Children.Add(duration);
        selectionHeader.Children.Add(Text(L("选取片段","Selection"),17));
        var range=new UniformGrid{Columns=3,Margin=new Thickness(0,12,-8,0)};options.Children.Add(range);
        foreach(var b in new[]{from,to,budget})AddField(range,AutomationProperties.GetName(b),b);
        var tracks=new UniformGrid{Columns=2,Margin=new Thickness(0,12,-8,0)};options.Children.Add(tracks);
        audio.ToolTip=L("用于波形显示和导出。播放预览使用文件默认音轨。","For the waveform and exports. Playback uses the default track.");
        AddField(tracks,L("音轨","Audio track"),audio);AddField(tracks,L("字幕轨","Subtitle track"),subs);
        var row=new DockPanel{Margin=new Thickness(-2,17,-2,0)};options.Children.Add(row);
        cancel=Command(L("取消","Cancel"),"\uE711",()=>active?.Cancel());
        DockPanel.SetDock(cancel,Dock.Right);row.Children.Add(cancel);
        analyze=Command(L("提取选区","Extract selection"),"\uE8B2",()=>_=Extract(),"primaryBtn");row.Children.Add(analyze);
        progress.Margin=new Thickness(0,9,0,0);options.Children.Add(progress);
        status.Margin=new Thickness(0,12,0,0);AutomationProperties.SetLiveSetting(status,AutomationLiveSetting.Polite);options.Children.Add(status);
        status.Text=L("打开媒体后，选择区间。单次最多提取 16 帧。","Open a file and choose a range. Extract up to 16 frames.");
        attach=Command(L("将选区画面加入对话","Add selected frames to chat"),"\uE8F2",()=>_=UseFrames(),"uiButton");
        attach.Margin=new Thickness(0,15,0,0);options.Children.Add(attach);
        void Layout(double w){
            bool wide=w>=890;main.ColumnDefinitions[1].Width=new GridLength(wide?342:0);
            Grid.SetColumn(side,wide?1:0);Grid.SetRow(side,wide?0:2);
            side.Margin=wide?new Thickness(18,0,0,0):new Thickness(0,14,0,0);
            double cap=Math.Clamp(ActualHeight-554,242,474);
            stage.Height=Math.Min(Math.Clamp((w-(wide?342:0)-2)*9/16,222,474),cap);
        }
        SizeChanged+=(_,_)=>Layout(main.ActualWidth);
        main.SizeChanged+=(_,a)=>Layout(a.NewSize.Width);Layout(Width-44);
        foreach(var t in new[]{from,to})t.TextChanged+=(_,_)=>{if(!editingFields&&active==null){UpdateRange();InvalidateSelection();}};
        budget.TextChanged+=(_,_)=>InvalidateSelection();
        subs.SelectionChanged+=(_,_)=>InvalidateSelection();
        audio.SelectionChanged+=(_,_)=>{if(active==null&&info!=null){InvalidateSelection();ReadWave();}};
        content.Children.Add(tools);
        laneChoice=new ChoiceTrack(laneRow){Margin=new Thickness(-2,0,18,0)};tools.Children.Add(laneChoice);
        for(int i=0;i<lanes.Length;i++){
            int lane=i;var button=new Button{Content=new[]{L("画面","Frames"),L("音量","Audio"),L("字幕","Captions")}[i]};
            button.SetResourceReference(StyleProperty,"sectionTab");
            button.Click+=(_,_)=>Lane(lane);lanes[i]=button;laneRow.Children.Add(button);
        }
        Export(tools,L("保存画面","Save frame"),()=>selection>=0?result?.Frames[selection].Path:null);
        Export(tools,L("联系表","Contact sheet"),()=>result?.SheetPath);
        Export(tools,L("镜头清单 CSV","Shots CSV"),()=>result?.Frames.Count>0?result.ShotListPath:null);
        Export(tools,L("音频 WAV","Audio WAV"),()=>result?.AudioPath);
        Export(tools,L("字幕 SRT","Subtitles SRT"),()=>result?.SubtitlePath);
        strip=new ScrollViewer{Content=frames,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled};
        strip.PreviewMouseWheel+=(_,k)=>{if(strip.ScrollableWidth>0){strip.ScrollToHorizontalOffset(strip.HorizontalOffset-k.Delta);k.Handled=true;}};
        content.Children.Add(strip);content.Children.Add(timeline);
        emptyLine.Margin=new Thickness(5,14,5,14);content.Children.Add(emptyLine);
        AutomationProperties.SetName(timeline,L("时间线，选择条目预览","Timeline, choose an item to preview"));
        timeline.SelectionChanged+=(_,_)=>{if(timeline.SelectedItem is ListBoxItem{Tag:double at}){SetPlaying(false);Seek(at,false);}};
        Lane(0);Refresh();
        AllowDrop=true;
        DragOver+=(_,k)=>{k.Effects=active==null&&k.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;k.Handled=true;};
        Drop+=async(_,k)=>{
            if(active!=null)return;
            if(k.Data.GetData(DataFormats.FileDrop) is string[] files&&files.Length==1)await LoadFile(files[0]);
            else status.Text=L("请一次打开一个文件。","Open one file at a time.");
        };
        PreviewKeyDown+=(_,k)=>{
            if(k.Key==Key.O&&Keyboard.Modifiers==ModifierKeys.Control&&open.IsEnabled){k.Handled=true;Pick();}
            else if(Keyboard.Modifiers==ModifierKeys.None&&Keyboard.FocusedElement is not (TextBox or ComboBox)&&seek.IsEnabled&&k.Key is Key.I or Key.O){
                k.Handled=true;if(k.Key==Key.I)from.Text=Media326.N(seek.Value);else to.Text=Media326.N(seek.Value);
            }
            else if(k.Key==Key.Space&&Keyboard.FocusedElement is not (TextBox or Button or ComboBox)&&play.IsEnabled){k.Handled=true;Toggle();}
        };
        Loaded+=async(_,_)=>{if(path!=null)await LoadFile(path);};
        Closed+=(_,_)=>{closed=true;SetPlaying(false);filmJob?.Cancel();waveJob?.Cancel();active?.Cancel();player.Close();if(active==null)Clean();};
    }

    internal void Connect(string source,Func<VideoResult326,CancellationToken,Task> save){
        linkedPath=source;addRange=save;Refresh();
    }
    async Task UseFrames(){
        if(result?.Frames.Count>0&&addRange!=null&&StoragePaths.Same(path,linkedPath)){
            await Work(async ct=>{
                await addRange(result,ct);
                status.Text=L("选区画面已加入对话，尚未发送。","Selected frames added to chat. Nothing sent.");
            });
        }
    }
    static void AddField(Panel host,string label,Control control){
        var group=new StackPanel{Margin=new Thickness(0,0,8,0)};
        group.Children.Add(Text(label,12,"secondary"));AutomationProperties.SetName(control,label);
        control.Height=38;control.Margin=new Thickness(0,4,0,0);group.Children.Add(control);host.Children.Add(group);
    }
    async void Pick(){
        var dialog=new OpenFileDialog{Title=L("选择本地视频、音频或 GIF","Choose a video, audio file or GIF"),
            Filter=L("媒体文件","Media")+"|*.mp4;*.m4v;*.mov;*.mkv;*.webm;*.avi;*.wmv;*.asf;*.flv;*.mpg;*.mpeg;*.ts;*.m2ts;*.gif;*.mp3;*.wav;*.flac;*.aac;*.m4a;*.ogg;*.oga;*.opus;*.wma"};
        if(dialog.ShowDialog(this)==true)await LoadFile(dialog.FileName);
    }
    static string Time(double t){
        var text=Video326.Stamp(t);return text.StartsWith("00:")?text[3..]:text;
    }
    bool ReadRange(out double start,out double end){
        start=end=0;
        bool Seconds(TextBox field,out double seconds)=>double.TryParse(field.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out seconds)&&double.IsFinite(seconds);
        return info!=null&&Seconds(from,out start)&&Seconds(to,out end)&&start>=0&&end>start&&end<=info.DurationSeconds+.000001;
    }
    void UpdateRange(){
        bool valid=ReadRange(out double start,out double end);
        duration.Text=valid?Time(end-start):"—";
        playRange.IsEnabled=valid&&play.IsEnabled;
        if(valid)seek.Select(start,Math.Min(seek.Maximum,end));
    }
    void SetRange(double start,double end){
        editingFields=true;
        from.Text=Media326.N(start);to.Text=Media326.N(end);
        editingFields=false;UpdateRange();InvalidateSelection();
    }

    async void ReadStrip(){
        filmJob?.Cancel();
        if(!info.HasVideo)return;
        using var job=filmJob=new CancellationTokenSource();
        var current=info;
        try{
            var images=await Task.Run(async ()=>{
                var tiles=await Video326.Filmstrip(current,job.Token);
                return tiles.Select(bytes=>{
                    if(bytes==null)return null;
                    using var stream=new MemoryStream(bytes,false);
                    var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;
                    image.StreamSource=stream;image.EndInit();image.Freeze();return (ImageSource)image;
                }).ToArray();
            },job.Token);
            if(!job.IsCancellationRequested)seek.SetImages(images);
        }catch(Exception){if(!job.IsCancellationRequested)seek.SetImages(null);}
        finally{if(filmJob==job)filmJob=null;}
    }
    async void ReadWave(){
        waveJob?.Cancel();
        if(!info.HasAudio)return;
        if((audio.SelectedItem as ComboBoxItem)?.Tag is not int index){
            seek.SetAudio(null,L("已跳过音轨","Audio skipped"));return;
        }
        seek.SetAudio(null,L("正在读取音频…","Reading audio…"));
        using var job=waveJob=new CancellationTokenSource();
        var current=info;
        try{
            var data=await Task.Run(()=>Video326.Waveform(current,index,job.Token),job.Token);
            if(!job.IsCancellationRequested)seek.SetAudio(data);
        }catch(Exception){if(!job.IsCancellationRequested)seek.SetAudio(null,L("波形不可用","Waveform unavailable"));}
        finally{if(waveJob==job)waveJob=null;}
    }

    void StageMessage(string title,string help){
        stageTitle.Text=title;stageHelp.Text=help;empty.Visibility=Visibility.Visible;stage.Background=Brushes.Transparent;
    }
    void SetTime(double at){
        updating=true;seek.Value=Math.Clamp(at,0,seek.Maximum);updating=false;
        position.Text=Time(seek.Value)+"  /  "+Time(seek.Maximum);
    }
    void Seek(double at,bool frame){
        if(!frame){preview.Visibility=Visibility.Collapsed;if(playable&&info.HasVideo)empty.Visibility=Visibility.Collapsed;}
        SetTime(at);
        if(playable)player.Position=TimeSpan.FromSeconds(seek.Value);
    }
    void OnFrame(object sender,EventArgs args){
        if(!playing||!playable||closed)return;
        double now=player.Position.TotalSeconds;
        if(rangePlayback&&now>=seek.Out){
            SetPlaying(false);Seek(seek.Out,false);
        }else SetTime(now);
    }
    void SetPlaying(bool on,bool onlyRange=false){
        if(playing==on)return;
        playing=on;
        rangePlayback=on&&onlyRange;
        if(on){
            var start=seek.Value>=seek.Maximum-.001&&!onlyRange?0:seek.Value;
            player.Play();Seek(start,false);CompositionTarget.Rendering+=OnFrame;
        }else{
            CompositionTarget.Rendering-=OnFrame;
            player.Pause();
        }
        play.Content=WorkView.Icon(on?"\uE769":"\uE768",15,"onBrand");
        play.ToolTip=on?L("暂停","Pause"):L("播放","Play");AutomationProperties.SetName(play,(string)play.ToolTip);
    }
    void Toggle(){if(playable)SetPlaying(!playing);}
    void Export(Panel bar,string label,Func<string> source){
        var button=Command(label,"",()=>{
            var file=source();if(file==null)return;
            var ext=Path.GetExtension(file);
            var dialog=new SaveFileDialog{FileName=Path.GetFileName(file),DefaultExt=ext,Filter=$"{ext[1..].ToUpperInvariant()}|*{ext}"};
            if(dialog.ShowDialog(this)!=true)return;
            try{SaveFile(file,dialog.FileName);status.Text=L("已保存  ·  ","Saved  ·  ")+Path.GetFileName(dialog.FileName);}
            catch(Exception ex){status.Text=L("保存失败，请检查目标文件。","Could not save. Check the destination.")+"  "+ex.Message;}
        },"uiButton");
        button.Margin=new Thickness(2,3,3,3);exports.Add((button,source));bar.Children.Add(button);
    }
    void SaveFile(string file,string destination){
        if(string.Equals(Path.GetFullPath(destination),path,StringComparison.OrdinalIgnoreCase))
            throw new IOException(L("请选择其他文件名以保留原件。","Use a new name to keep the original."));
        File.Copy(file,destination,true);
    }
    static BitmapImage ReadImage(string file){
        using var stream=File.OpenRead(file);
        var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;
        image.StreamSource=stream;image.EndInit();image.Freeze();return image;
    }
    void ChooseFrame(int i){
        if(result==null||i<0||i>=frames.Children.Count)return;
        SetPlaying(false);selection=i;var frame=result.Frames[i];
        Seek(frame.Seconds,true);
        for(int k=0;k<frames.Children.Count;k++){
            var button=(Button)frames.Children[k];
            button.SetResourceReference(BackgroundProperty,i==k?"navHighlight":"choiceHover");
            var edge=(Border)button.Content;edge.SetResourceReference(Border.BorderBrushProperty,i==k?"brand":"separator");
            if(k!=i)continue;
            preview.Source=((Image)((StackPanel)edge.Child).Children[0]).Source;
            preview.Visibility=Visibility.Visible;empty.Visibility=Visibility.Collapsed;stage.Background=Material.B("#0C1220");
            button.BringIntoView();
        }
        Refresh();
    }
    void FillFrames(){
        for(int i=0;i<result.Frames.Count;i++){
            int index=i;var f=result.Frames[i];
            var tile=new StackPanel();
            var pic=new Image{Width=136,Height=76,Source=ReadImage(f.Path),Stretch=Stretch.Uniform};
            pic.Clip=new RectangleGeometry(new Rect(0,0,136,76),7,7);
            tile.Children.Add(pic);
            var label=Text(Time(f.Seconds),12,"secondary");label.Margin=new Thickness(2,5,0,1);label.HorizontalAlignment=HorizontalAlignment.Center;
            label.FontFamily=position.FontFamily;tile.Children.Add(label);
            var b=new Button{Content=Pane(tile,4,"homeGlass",10),Margin=new Thickness(0,1,6,0),Padding=new Thickness(0),ToolTip=Video326.Stamp(f.Seconds)};
            b.SetResourceReference(StyleProperty,"auxBtn");AutomationProperties.SetName(b,Video326.Stamp(f.Seconds));
            b.Click+=(_,_)=>ChooseFrame(index);frames.Children.Add(b);
        }
    }
    void Lane(int lane){
        laneChoice.Select(lanes[lane]);timeline.Items.Clear();
        if(result!=null&&lane>0){
            void Add(double time,string text,double? level=null){
                var row=new DockPanel();var stamp=Text(Time(time),13,"secondary");stamp.FontFamily=position.FontFamily;
                stamp.MinWidth=92;row.Children.Add(stamp);
                if(level.HasValue){
                    var value=Text(text,12,"muted");value.Margin=new Thickness(14,0,0,0);DockPanel.SetDock(value,Dock.Right);row.Children.Add(value);
                    var meter=new ProgressBar{Minimum=0,Maximum=1,Value=Math.Min(1,Math.Sqrt(level.Value)),Height=6,VerticalAlignment=VerticalAlignment.Center};
                    meter.SetResourceReference(ForegroundProperty,"brand");meter.SetResourceReference(BackgroundProperty,"separator");row.Children.Add(meter);
                }else row.Children.Add(Text(text,13,"ink",true));
                var line=new ListBoxItem{Tag=time,Content=row,HorizontalContentAlignment=HorizontalAlignment.Stretch};
                AutomationProperties.SetName(line,Time(time)+"  "+text);timeline.Items.Add(line);
            }
            if(lane==1)foreach(var v in result.AudioTimeline)Add(v.StartSeconds,$"RMS  {v.Rms:0.000}",v.Rms);
            else foreach(var cue in result.Subtitles)Add(cue.StartSeconds,cue.Text.Replace('\n',' '));
        }
        strip.Visibility=lane==0&&frames.Children.Count>0?Visibility.Visible:Visibility.Collapsed;
        timeline.Visibility=lane>0&&timeline.Items.Count>0?Visibility.Visible:Visibility.Collapsed;
        tools.Visibility=result==null?Visibility.Collapsed:Visibility.Visible;
        emptyLine.Visibility=result==null||strip.Visibility==Visibility.Visible||timeline.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;
        emptyLine.Text=L("选区内没有此轨道的内容。","No content for this track in the selected range.");
    }
    void Clean(){
        try{if(Directory.Exists(cache))Directory.Delete(cache,true);}catch(IOException){}catch(UnauthorizedAccessException){}
    }
    void ClearResult(){
        result=null;selection=-1;preview.Source=null;preview.Visibility=Visibility.Collapsed;frames.Children.Clear();
        Lane(0);Clean();
    }
    void InvalidateSelection(){
        if(active!=null||result==null)return;
        ClearResult();Refresh();status.Text=L("选区或轨道已更改，请重新提取。","Selection changed. Extract again to refresh the timeline.");
    }
    void Refresh(){
        bool busy=active!=null,ready=info!=null&&!busy;
        attach.Visibility=addRange!=null&&path!=null&&StoragePaths.Same(path,linkedPath)?Visibility.Visible:Visibility.Collapsed;
        attach.IsEnabled=!busy&&result?.Frames.Count>0;
        open.IsEnabled=!busy;cancel.Visibility=progress.Visibility=busy?Visibility.Visible:Visibility.Collapsed;
        progress.IsIndeterminate=busy;analyze.IsEnabled=from.IsEnabled=to.IsEnabled=markIn.IsEnabled=markOut.IsEnabled=ready;
        play.IsEnabled=ready&&playable;seek.IsEnabled=selectAll.IsEnabled=ready;
        playRange.IsEnabled=play.IsEnabled&&ReadRange(out _,out _);
        budget.IsEnabled=ready&&info.HasVideo;audio.IsEnabled=ready&&audio.Items.Count>1;subs.IsEnabled=ready&&subs.Items.Count>1;
        foreach(var item in exports)item.button.IsEnabled=!busy&&item.source()!=null;
        laneRow.IsEnabled=frames.IsEnabled=timeline.IsEnabled=!busy;
    }
    async Task Work(Func<CancellationToken,Task> task){
        if(active!=null||closed)return;
        using var op=new CancellationTokenSource();active=op;SetPlaying(false);Refresh();
        try{await task(op.Token);}
        catch(OperationCanceledException){status.Text=L("已取消。","Cancelled.");}
        catch(Exception ex){status.Text=Words.English&&ex.Message.Any(c=>c>=0x4e00&&c<=0x9fff)
            ?"Could not process the media. Check the file, range and tracks.":Data.Short(ex.Message,200);}
        finally{active=null;if(closed)Clean();else Refresh();}
    }

    async Task LoadFile(string file)=>await Work(async ct=>{
        string candidate=Media326.Local(file);
        if(!Media326.Supports(candidate))throw new IOException(L("请选择视频、音频或 GIF。","Choose a video, audio file or GIF."));
        status.Text=L("正在读取本地媒体…","Reading local media…");
        var next=await Media326.ProbeAsync(candidate,ct);ct.ThrowIfCancellationRequested();
        if(!double.IsFinite(next.DurationSeconds)||next.DurationSeconds<=0)throw new IOException(L("未能读取媒体时长。","Could not determine the duration."));
        player.Close();playable=false;info=next;path=candidate;ClearResult();
        name.Text=Path.GetFileName(path);name.ToolTip=path;
        var video=info.Tracks.FirstOrDefault(t=>t.Type=="video");
        int audios=info.Tracks.Count(t=>t.Type=="audio"),captions=info.Tracks.Count(t=>t.Type=="subtitle");
        meta.Text=string.Join("   ·   ",new[]{Time(info.DurationSeconds),video!=null?$"{video.Width} × {video.Height}   ·   {video.FrameRate:0.##} fps":null,
            L($"{audios} 条音轨",$"Audio tracks  {audios}"),L($"{captions} 条字幕",$"Subtitle tracks  {captions}")}.Where(x=>x!=null));
        meta.ToolTip=Words.English?meta.Text:info.Summary;
        from.Text="0";to.Text=Media326.N(info.DurationSeconds);budget.Text=info.HasVideo?"6":"0";
        void Tracks(ComboBox list,string kind){
            list.Items.Clear();
            foreach(var t in info.Tracks.Where(t=>t.Type==kind)){
                string lang=t.Language switch{"zho" or "chi" or "zh"=>L("中文","Chinese"),"eng" or "en"=>L("英文","English"),"" or "und"=>t.Codec.ToUpperInvariant(),_=>t.Language};
                list.Items.Add(new ComboBoxItem{Content=$"{t.Index}  ·  {lang}",Tag=t.Index,ToolTip=t.Codec.ToUpperInvariant()});
            }
            list.Items.Add(new ComboBoxItem{Content=list.Items.Count==0?L("无轨道","No track"):L("不提取","Skip")});list.SelectedIndex=0;
        }
        Tracks(audio,"audio");Tracks(subs,"subtitle");
        updating=true;seek.Reset(info);updating=false;SetTime(0);UpdateRange();
        if(info.HasVideo&&editor.Parent==left){left.Children.Remove(editor);main.Children.Add(editor);}
        if(!info.HasVideo&&editor.Parent==main){main.Children.Remove(editor);left.Children.Insert(0,editor);}
        drop.Visibility=info.HasVideo?Visibility.Visible:Visibility.Collapsed;
        editor.Margin=new Thickness(0,info.HasVideo?12:0,0,0);hint.Text=(string)hint.ToolTip;
        editor.Visibility=Visibility.Visible;ReadStrip();ReadWave();
        if(info.HasVideo){
            empty.Visibility=Visibility.Collapsed;stage.Background=Material.B("#0C1220");
        }
        status.Text=L("拖动两侧手柄微调，或按 I / O 标记起点和终点。","Drag the handles to trim, or use I / O to mark in and out.");
        player.Source=new Uri(path);player.Pause();
    });

    async Task Extract(){
        if(active!=null||info==null)return;
        if(!ReadRange(out double start,out double end)){
            status.Text=L("起点需早于终点，区间不能超出媒体时长。","Start must precede end. Keep both times within the file.");return;
        }
        if(!int.TryParse(budget.Text,out int count)||count is <0 or >16){status.Text=L("帧数上限请输入 0 到 16 的整数。","Enter a whole frame count from 0 to 16.");return;}
        int? track=(audio.SelectedItem as ComboBoxItem)?.Tag as int?,caption=(subs.SelectedItem as ComboBoxItem)?.Tag as int?;
        if(count==0&&!track.HasValue&&!caption.HasValue){status.Text=L("请选择至少一种需要提取的内容。","Select at least one track or one frame.");return;}
        await Work(async ct=>{
            status.Text=L("正在解码所选片段…","Decoding selection…");ClearResult();
            var data=await Video326.AnalyzeAsync(path,cache,new(start,end,count,track.HasValue,caption.HasValue,track,caption),ct);
            ct.ThrowIfCancellationRequested();result=data;
            FillFrames();
            Lane(data.Frames.Count>0?0:data.AudioTimeline.Count>0?1:2);
            if(data.Frames.Count>0)ChooseFrame(0);
            status.Text=L($"已提取 {data.Frames.Count} 帧、{data.AudioTimeline.Count} 段音量、{data.Subtitles.Count} 条字幕。",
                $"Frames  {data.Frames.Count}   ·   Audio levels  {data.AudioTimeline.Count}   ·   Captions  {data.Subtitles.Count}");
            if(data.Notes.Count>0)status.Text+="\n"+(Words.English?"Check the available tracks. Audio extraction is limited to five minutes.":Data.Short(string.Join("；",data.Notes),136));
        });
    }
}
