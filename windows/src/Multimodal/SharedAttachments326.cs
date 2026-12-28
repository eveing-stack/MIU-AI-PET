using System;using System.IO;using System.Linq;using System.Windows;using System.Windows.Controls;using System.Windows.Media;using System.Windows.Media.Imaging;using System.Windows.Threading;using System.Windows.Input;using System.Windows.Automation;using System.Collections.Generic;using System.Threading;using System.Threading.Tasks;using System.Text;using System.Text.RegularExpressions;using Microsoft.Win32;
namespace Miu {
sealed partial class Engine {
    internal void MediaWaiting(bool waiting){
        if(WaitingForReply==waiting)return;
        WaitingForReply=waiting;
        Pet?.Set("chat","Thinking",8,waiting?300:0);
        bubble?.Sync();
    }
}
internal static partial class SharedAttachments326 {
 internal static string Summary(string value){
    string s=value?.Trim()??"";
    if(!Words.English)return s;
    s=Words.T(s);
    if(s.Contains("。实际解码 "))return Regex.Replace(s,@"。实际解码 (\d+) 个预览帧、(\d+) 段音量、(\d+) 条字幕。"," · Decoded frames $1 · Audio sections $2 · Subtitles $3").Replace(" 声道"," ch");
    if(s.StartsWith("PDF · "))return Regex.Replace(s,@"^PDF · (\d+) 页 · 已读页内 (\d+) 个图像对象 · (\d+) 个正文片段$","PDF · Pages $1 · Images $2 · Text sections $3");
    if(s.StartsWith("Word · "))return Regex.Replace(s,@"^Word · (\d+) 个表格 · (\d+) 个媒体对象 · (\d+) 处修订标记$","Word · Tables $1 · Media $2 · Tracked changes $3");
    if(s.StartsWith("PowerPoint · "))return Regex.Replace(s,@"^PowerPoint · (\d+) 张幻灯片 · (\d+) 个媒体对象 · (\d+) 个图表（文字与备注，不等同于视觉渲染）$","PowerPoint · Slides $1 · Media $2 · Charts $3 · Text and notes only");
    if(s.StartsWith("Excel · "))return Regex.Replace(s,@"^Excel · (\d+) 个工作表 · 读取 (\d+) 个数值单元格，读取值合计 (.+?) · (\d+) 个图表$","Excel · Sheets $1 · Numeric cells $2 · Sum $3 · Charts $4");
    if(Regex.IsMatch(s,@"^\d+×\d+ · 比例 "))return s.Replace("比例 ","Aspect ratio ").Replace("预览含透明像素","Transparent pixels").Replace("预览不含透明像素","Opaque").Replace("采样均色","Sampled color").Replace(" · 1 帧"," · 1 frame").Replace(" 帧"," frames");
    return Regex.Replace(s,@"^([A-Z0-9]+) · 已索引 (\d+) 段(（达到本次上限）)?$",m=>
        m.Groups[1].Value+" · "+m.Groups[2].Value+(m.Groups[2].Value=="1"?" section indexed":" sections indexed")+
        (m.Groups[3].Success?" (limit reached)":""));
 }
 internal static string SourceLabel(string source){
    if(!Words.English||string.IsNullOrEmpty(source))return source;
    // Translate only generated location markers. Leave sheet names and the document body untouched.
    var s=Regex.Replace(source,@" · 段 (\d+)$"," · Part $1");
    s=Regex.Replace(s,@"^文本段 (\d+)","Section $1");
    s=Regex.Replace(s,@"^第 (\d+) 页","Page $1");
    s=Regex.Replace(s,@"^幻灯片 (\d+) 备注","Slide $1 notes");
    s=Regex.Replace(s,@"^幻灯片 (\d+)","Slide $1");
    return Regex.Replace(Words.T(s),@"^工作表 ","Sheet ");
 }
 internal static bool Has(Engine e)=>e.Attachments!=null&&e.Attachments.Pending(e.Books.Session).Count>0;static Window Owner(Engine e)=>Application.Current.Windows.OfType<Window>().FirstOrDefault(w=>w.IsActive)??(Window)e.Desk;
 static readonly System.Collections.Generic.HashSet<Engine> awaiting=new();static Window Dialog(Engine e,string title,UIElement content,double w,double h){var owner=Owner(e);var win=new Window{Title=Words.T(title),Resources=e.Desk.Resources,FontFamily=e.Desk.FontFamily,Background=(Brush)e.Desk.Resources["content"],Foreground=(Brush)e.Desk.Resources["ink"],Width=w,Height=h,MinWidth=392,MinHeight=288,WindowStartupLocation=owner.IsVisible?WindowStartupLocation.CenterOwner:WindowStartupLocation.CenterScreen,Topmost=owner.Topmost};if(owner.IsVisible)win.Owner=owner;Desk.StickerWindow(win,content);return win;}
 static Button Button(Engine e,string label,Action a){var b=new Button{Content=Words.T(label),Margin=new Thickness(2),Padding=new Thickness(8,4,8,4)};b.Click+=(o,k)=>{try{a();}catch(Exception ex){e.Event(U.Safe(ex.Message));}};AutomationProperties.SetName(b,Words.T(label));return b;}
 internal static BitmapImage Picture(string path,int width=160){if(!File.Exists(path))return null;using var fs=File.OpenRead(path);var b=new BitmapImage();b.BeginInit();b.CacheOption=BitmapCacheOption.OnLoad;if(width>0){
    var src=BitmapFrame.Create(fs,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
    if(src.PixelWidth>width||src.PixelHeight>width){
        if(src.PixelWidth>=src.PixelHeight)b.DecodePixelWidth=width;else b.DecodePixelHeight=width;
    }
    fs.Position=0;
 }b.StreamSource=fs;b.EndInit();b.Freeze();return b;}
 internal static void Bind(Engine e,TextBox editor,UIElement zone,Panel strip){if(e.Attachments==null)return;var owner=(FrameworkElement)zone;
    string old="";
    void Update(){
        if(!owner.IsVisible)return;
        string id=e.Books.Session;
        var list=e.Attachments.Pending(id);
        var pasting=e.Attachments.Pasting.Where(x=>x.Sid==id).Select(x=>x.Source).ToArray();
        var sig=id+"|"+Words.English+"|"+pasting.Length+"|"+string.Join("/",list.Select(a=>a.Id+a.State+a.Role+a.Summary));
        if(sig==old)return;
        old=sig;strip.Children.Clear();
        strip.Visibility=list.Count==0&&pasting.Length==0?Visibility.Collapsed:Visibility.Visible;
        if(list.Count+pasting.Length>0)DraftTiles(e,strip,list,Window.GetWindow(strip) is CompanionBubble,pasting);
    }
    void Hook(){e.Attachments.Changed-=Update;e.Attachments.Changed+=Update;old="";Update();}owner.Loaded+=(a,b)=>Hook();owner.Unloaded+=(a,b)=>e.Attachments.Changed-=Update;if(owner.IsLoaded)Hook();owner.IsVisibleChanged+=(a,b)=>{if(owner.IsVisible){old="";Update();}};zone.AllowDrop=true;zone.PreviewDragOver+=(o,k)=>{if(k.Data.GetDataPresent(DataFormats.FileDrop)){k.Effects=DragDropEffects.Copy;k.Handled=true;}};zone.PreviewDrop+=(o,k)=>{if(k.Data.GetData(DataFormats.FileDrop) is string[] paths){k.Handled=true;_=Import(e,paths);}};
    DataObject.AddPastingHandler(editor,(o,k)=>{
        try{
            var data=k.SourceDataObject;
            var format=ClipboardPicture.Format(data);
            if(format==null)return;
            k.CancelCommand();
            if(format==DataFormats.FileDrop&&data.GetData(DataFormats.FileDrop) is string[] paths)_=Import(e,paths);
            else StoreBitmap(e,ClipboardPicture.Read(data));
        }catch(Exception ex){k.CancelCommand();e.Event(U.Safe(ex.Message));}
    });
 }
 internal static void Pick(Engine e,bool imagesOnly=false){var dlg=new OpenFileDialog{Multiselect=true,Title=Words.T("选择本次会话的附件"),Filter=imagesOnly?Words.T("图片与设计文件")+"|*.png;*.jpg;*.jpeg;*.webp;*.gif;*.bmp;*.tif;*.tiff;*.heic;*.heif;*.avif;*.svg;*.psd;*.psb;*.ai;*.eps;*.hdr;*.exr|"+Words.T("所有文件")+"|*.*":Words.T("文档、图片、视频或音频")+"|*.*"};if(dlg.ShowDialog(Owner(e))==true)_=Import(e,dlg.FileNames);}
 internal static void Open(Engine e)=>e.Open("附件分析");internal static void Folder(Engine e){var dlg=new OpenFolderDialog{Title=Words.T("仅列出目录内容，不会自动全部加入或上传")};if(dlg.ShowDialog(Owner(e))==true)_=Import(e,new[]{dlg.FolderName});}
 internal static async Task Import(Engine e,IEnumerable<string> paths){string sid=e.Books.Session;try{var selected=new List<string>();foreach(var p in paths){if(Directory.Exists(p)){var files=await Task.Run(()=>FileTools.Scan(p,e.PC.Stopper.Token).Where(f=>{try{Attachments326.Kind(f.Name);return true;}catch{return false;}}).Take(300).Select(f=>f.FullName).ToArray());var pane=new DockPanel{Margin=new Thickness(14)};var list=new ListBox{SelectionMode=SelectionMode.Extended,ItemsSource=files.Select(x=>Path.GetRelativePath(p,x)).ToArray()};var d=Dialog(e,"仅加入选中素材（Ctrl / Shift 多选）",pane,640,440);var ok=Button(e,"加入选中项",()=>{if(list.SelectedItems.Count>0)d.DialogResult=true;});ok.IsEnabled=false;ok.HorizontalAlignment=HorizontalAlignment.Right;ok.Margin=new Thickness(0,12,0,0);
        ok.SetResourceReference(FrameworkElement.StyleProperty,"primaryBtn");
        list.SelectionChanged+=(_,_)=>ok.IsEnabled=list.SelectedItems.Count>0;
        DockPanel.SetDock(ok,Dock.Bottom);pane.Children.Add(ok);
        list.Background=Brushes.Transparent;list.BorderThickness=new Thickness(0);
        var unavailable=WorkView.Text(WorkView.L("此文件夹里没有可添加的素材。","This folder has no supported files."),13,"secondary",true);
        unavailable.VerticalAlignment=VerticalAlignment.Center;unavailable.TextAlignment=TextAlignment.Center;
        pane.Children.Add(WorkView.Pane(files.Length>0?list:unavailable,9));if(d.ShowDialog()==true)foreach(string x in list.SelectedItems)selected.Add(Path.Combine(p,x));}else selected.Add(p);}if(selected.Count>24)throw new IOException(Words.T("单次最多 24 项，请分批选择"));foreach(var f in selected){try{var a=await e.Attachments.Import(sid,f,e.S.Bool("keepAttachmentCopy"),e.PC.Stopper.Token);e.Event(DisplayTag(a)+" · "+Words.T(a.State)+" · "+a.Label);}catch(Exception ex)when(ex is not OperationCanceledException){e.Event(Path.GetFileName(f)+"："+U.Safe(ex.Message));}}e.Attachments.Notify();}catch(Exception ex){e.Event(U.Safe(ex.Message));}}
 internal static async void StoreBitmap(Engine e,BitmapSource img){
    string sid=e.Books.Session;
    try{
        if(!img.IsFrozen){img=img.CloneCurrentValue();img.Freeze();}
        e.Attachments.Pasting.Add((sid,img));e.Attachments.Notify();
        using var hold=e.S.HoldStorage();
        var dir=Path.Combine(e.S.CacheRoot,"paste");
        StoragePaths.Plain(dir);Directory.CreateDirectory(dir);
        string path=Path.Combine(dir,"截图-"+U.Id()+".png");
        try{
            await Task.Run(()=>{
                var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(img));
                using var st=new FileStream(path,FileMode.CreateNew,FileAccess.Write);encoder.Save(st);
            });
            var a=await e.Attachments.Import(sid,path,true,e.PC.Stopper.Token);
            e.Event(DisplayTag(a)+" · "+Words.T(a.State));
        }finally{if(File.Exists(path))File.Delete(path);}
    }catch(Exception ex){e.Event(U.Safe(ex.Message));e.Desk.Notice082(WorkView.L("粘贴失败，请再试一次。","Paste failed. Please try again."));}
    finally{e.Attachments.Pasting.Remove((sid,img));e.Attachments.Notify();}
 }
 internal static string DisplayTag(MediaAsset326 a)=>Words.English?a.EnglishTag:a.Tag;
 internal static BitmapImage Cover(Engine e,MediaAsset326 a,int width){
    try{return Picture(a.Kind=="视频"?e.AttachmentPictures326(a).FirstOrDefault():InspectorIndex326.SafeThumb(e,a),width);}
    catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException or FormatException or System.Runtime.InteropServices.COMException){return null;}
 }
 static async Task EnsurePicture(Engine e,MediaAsset326 a,CancellationToken ct){
    if(a.Kind!="图片"||a.State!="已解析"||File.Exists(InspectorIndex326.SafeThumb(e,a)))return;
    // A restored original may have no cached preview. Verify the original before rebuilding.
    await InspectorIndex326.Retry(e,a,ct);
    if(!File.Exists(InspectorIndex326.SafeThumb(e,a)))throw new IOException(WorkView.L("无法重建图片预览，请检查原件。","Could not rebuild the preview. Check the original."));
 }
 internal static void Preview(Engine e,MediaAsset326 a){
    if(a.Kind=="图片"&&(a.State=="已解析"||Cover(e,a,96)!=null)){OpenPicture(e,a,new(){a});return;}
    var box=new DockPanel{Margin=new Thickness(19,0,19,18)};
    var title=WorkView.Text(DisplayTag(a)+"   ·   "+a.Label,17);title.ToolTip=a.Label;DockPanel.SetDock(title,Dock.Top);box.Children.Add(title);
    var details=WorkView.Text(Words.T(a.State)+"   ·   "+(a.Kind is "音频" or "视频"?Path.GetExtension(a.Label).TrimStart('.').ToUpperInvariant():Summary(a.Summary)),12,"secondary",true);
    details.Margin=new Thickness(0,5,0,12);DockPanel.SetDock(details,Dock.Top);box.Children.Add(details);
    if(a.Kind=="视频"){
        var section=new System.Windows.Controls.Primitives.UniformGrid{Columns=3};
        foreach(string path in e.AttachmentPictures326(a)){
            var img=Picture(path,420);if(img==null)continue;
            section.Children.Add(new Image{Source=img,Stretch=Stretch.Uniform,Margin=new Thickness(3)});
        }
        if(section.Children.Count>0)box.Children.Add(section);
    }else if(Cover(e,a,960) is {} cover)box.Children.Add(new Image{Source=cover,Stretch=Stretch.Uniform});
    if(box.Children.Count==2)box.Children.Add(new TextBox{Text=string.Join("\n\n",e.Attachments.Retrieve(a,"",12000).Select(x=>SourceLabel(x.Source)+"\n"+x.Text)),IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
    Dialog(e,Words.English?"Attachment preview":"本地附件预览",box,690,490).Show();
 }
 internal static async Task<bool> TrySendAsync(Engine e,string text,string retryIds=null){
    if(e.Attachments==null)return false;
    string sid=e.Books.Session;
    bool retry=retryIds!=null;
    if(!retry&&e.Attachments.Pasting.Any(x=>x.Sid==sid)){
        e.Desk.Notice082(WorkView.L("正在准备粘贴的图片，请稍候再发。","Your image is still loading. Send it in a moment."));return true;
    }
    var items=retry?e.Attachments.Sent(sid,retryIds):e.Attachments.Mentioned(sid,text);
    if(retry&&items.Count!=retryIds.Split(',').Length){
        e.Event(WorkView.L("原附件已移除，请重新添加。","A sent attachment is missing. Add it again."));return true;
    }
    if(!retry&&items.Count==0)items=e.Attachments.Pending(sid);
    if(items.Count==0)return false;
    if(e.Busy||!awaiting.Add(e))return true;
    bool accepted=false,started=false;
    var stop=e.PC.Stopper.Token;
    try{
        if(items.Any(a=>a.State is "失败" or "取消" or "needs_relocation"))
            throw new IOException(WorkView.L("附件未就绪，请在附件库中重试或重新定位。","Retry or relink the unavailable files in the attachment library."));
        if(items.Count>16)throw new IOException(WorkView.L("请一次选择最多 16 项。","Select up to 16 items at once."));
        var groups=new List<ModelFileGroup>();
        var local=new StringBuilder();
        bool visualWanted=false;
        started=e.HandlingMedia326=e.Busy=true;
        e.ChatCancel.Dispose();e.ChatCancel=new();
        using var ct=CancellationTokenSource.CreateLinkedTokenSource(e.ChatCancel.Token,stop);
        foreach(var a in items){
            string label=DisplayTag(a)+" · "+a.Label+(a.Role!=""?" · "+Data.Short(a.Role,60):"");
            if(a.Copied&&!Regex.IsMatch(a.Hash,@"^[A-Fa-f0-9]{64}$"))throw new IOException(WorkView.L("无效的附件内容标识。","Invalid attachment ID."));
            if(!File.Exists(e.Attachments.PathOf(a)))throw new IOException(WorkView.L("原文件已移动，请在附件库重新定位。","File moved. Relink it in the attachment library."));
            var selection=Engine.SavedRange(a);
            var bits=e.Attachments.Retrieve(a,text,Math.Clamp(10000/items.Count,450,5000)).Where(part=>Engine.MatchesRange(part.Source,selection));
            string data=a.Summary+"\n"+string.Join("\n",bits.Select(c=>c.Source+"："+c.Text));
            local.AppendLine(label+"\n"+data);
            await EnsurePicture(e,a,ct.Token);
            var frames=e.AttachmentPictures326(a);
            if(selection!=null&&frames.Length!=selection.MaxFrames)throw new IOException(WorkView.L("选区预览不完整，请在视频分析页重新提取。","The selection is incomplete. Extract its frames again."));
            if(frames.Length>0){
                if(frames.Length+groups.Sum(g=>g.Images?.Count??0)>16)throw new IOException(WorkView.L("图片和关键帧合计不能超过 16 张。","Use up to 16 images and video frames in total."));
                visualWanted=true;var encoded=new List<string>();
                foreach(var file in frames){
                    var bytes=await File.ReadAllBytesAsync(file,ct.Token);
                    if(bytes.Length>12*1024*1024)throw new IOException(WorkView.L("预览文件过大。","Preview file is too large."));
                    string mime=file.EndsWith(".jpg",StringComparison.OrdinalIgnoreCase)||file.EndsWith(".jpeg",StringComparison.OrdinalIgnoreCase)?"jpeg":"png";
                    encoded.Add("data:image/"+mime+";base64,"+Convert.ToBase64String(bytes));
                }
                groups.Add(new(a.Kind=="视频"?"keyframes":"image",label,data,encoded,a.Id,a.Hash,frames));
            }else groups.Add(new(a.Kind=="音频"?"audio":"document",label,data,null,a.Id,a.Hash));
        }
        var target=ReverseInstructions.Target(text,groups);
        var route=e.AI.TaskRoute(target??Models.SelectTask(text,groups),visualWanted);
        bool localOnly=e.S.Bool("attachmentsLocalOnly")||route.LocalFallback;
        if(route.LocalFallback&&visualWanted&&!e.S.Bool("attachmentsLocalOnly")&&route.Task!=AttachmentTask326.Generate){
            string how=route.Role=="reversePrompt"?WorkView.L("验证反推模型视觉","Verify reverse prompt vision"):
                route.Role=="videoPrompt"?WorkView.L("验证分镜模型视觉","Verify storyboard vision"):WorkView.L("测试图片理解","Test image understanding");
            local.Insert(0,WorkView.L($"本次未发送图片。请先在「模型与连接」中配置模型，点击「{how}」后重试。\n\n",
                $"The image stayed on this PC. In Models, configure a model and choose “{how}”, then retry.\n\n"));
        }
        if(!localOnly&&(e.AI.Base().AbsoluteUri!=route.Base||e.S.Get("provider")!=route.Provider))throw new OperationCanceledException(WorkView.L("服务配置刚刚改变，请重新发送。","Connection settings changed. Send again."));
        ct.Token.ThrowIfCancellationRequested();
        if(e.Books.Session!=sid)return true;
        string ids=string.Join(",",items.Select(a=>a.Id));
        if(!retry){
            e.Books.AddMediaMessage(string.IsNullOrWhiteSpace(text)?WorkView.L("分析附件","Analyze attachments"):text,ids);
            e.Desk.AcceptShared326(sid,text);
            e.Attachments.Consume(items);
        }
        accepted=true;e.Activity="";e.Partial="";e.LastBubbleReply="";
        e.bubble?.BeginMedia();e.Desk.FollowMedia(sid);e.Pet?.Interact();
        e.MediaWaiting(!localOnly);e.Desk.RenderChat();
        string result=localOnly?WorkView.L("【本机提取；未进行模型语义分析】\n","[Local extraction only]\n")+local:
            await e.AI.TalkGroups(ReverseInstructions.Compose(e.S,text,target),groups,d=>{
                e.MediaWaiting(false);e.Partial+=d;e.Desk.Stream(e.Partial);e.ShowMultimodal326(e.Partial);
            },ct.Token,route,sendSelected:true);
        if(e.Books.Session!=sid)return true;
        e.Books.Add("assistant",result);
        e.Partial="";e.ShowMultimodal326(result);
        try{e.Attachments.KeepAnalysis(sid,ids,result);}catch(IOException ex){e.Event(U.Safe(ex.Message));}
        return true;
    }catch(Exception ex){
        bool stopped=started&&(e.ChatCancel.IsCancellationRequested||stop.IsCancellationRequested);
        string message=stopped?WorkView.L("已停止。","Stopped."):
            Engine.Friendly082(ex);
        e.Event(message);
        if(e.Books.Session==sid){
            if(accepted)e.Interrupted082(message,ex is BudgetLimit082);
            else{e.Partial=message;e.ShowMultimodal326(message);}
        }
        return true;
    }finally{
        awaiting.Remove(e);
        if(started){e.Busy=false;e.HandlingMedia326=false;e.MediaWaiting(false);}
        e.bubble?.Sync();e.Desk.RenderChat();
    }
 }
}}




