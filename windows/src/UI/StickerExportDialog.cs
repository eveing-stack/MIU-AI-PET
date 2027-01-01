using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using static Miu.WorkView;

namespace Miu;

internal sealed class StickerExportDialog:Window
{
    readonly StickerEngine service;
    readonly StickerAsset asset;
    readonly string snapshot,lookNote;
    readonly StickerPlayer preview;
    readonly StackPanel fields=new();
    readonly TextBlock status,caption,details;
    readonly ProgressBar progress=new(){Height=5,Visibility=Visibility.Collapsed,Margin=new Thickness(0,4,0,9)};
    readonly ComboBox format,size,fps;
    readonly Slider duration,yaw,pitch;
    readonly Button save,cancel;
    readonly int[] sizes={256,512,1024,2048,4096},rates={12,15,24,25,30,48,50,60};
    CancellationTokenSource pending;
    bool closeAfter;
    StickerShot Current=>new((StickerFormat)format.SelectedIndex,sizes[size.SelectedIndex],duration.Value,rates[fps.SelectedIndex],yaw.Value,pitch.Value);
    internal StickerExportDialog(Window owner,StickerEngine engine,StickerAsset item,string snapshot=null){
        service=engine;asset=item;this.snapshot=snapshot;
        StickerEngine.LookAt(service.Appearance,snapshot,out lookNote);
        Owner=owner;Resources=owner.Resources;FontFamily=owner.FontFamily;FontSize=14;
        Title=L("导出表情","Export sticker")+"   ·   "+Words.T(item.Name);
        WindowStartupLocation=WindowStartupLocation.CenterOwner;ShowInTaskbar=false;
        ResizeMode=ResizeMode.NoResize;Width=Math.Min(SystemParameters.WorkArea.Width,728);Height=Math.Min(SystemParameters.WorkArea.Height,498);
        var root=new DockPanel{Margin=new Thickness(22,8,22,19)};
        Desk.StickerWindow(this,root);
        var footer=new DockPanel{Margin=new Thickness(0,13,0,0)};
        DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);
        save=Action(L("导出…","Export…"),"primaryBtn");
        cancel=Action(L("关闭","Close"),"uiButton");
        save.Click+=(_,_)=>Save();cancel.Click+=(_,_)=>{if(pending==null)Close();else pending.Cancel();};
        DockPanel.SetDock(save,Dock.Right);DockPanel.SetDock(cancel,Dock.Right);
        footer.Children.Add(save);footer.Children.Add(cancel);
        status=Label("",12,"secondary");footer.Children.Add(status);
        DockPanel.SetDock(progress,Dock.Bottom);root.Children.Add(progress);
        var columns=new Grid();columns.ColumnDefinitions.Add(new(){Width=new GridLength(46,GridUnitType.Star)});columns.ColumnDefinitions.Add(new(){Width=new GridLength(54,GridUnitType.Star)});
        var content=new ScrollViewer{Content=columns,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        root.Children.Add(content);
        var left=new StackPanel{Margin=new Thickness(0,0,20,0)};
        preview=new StickerPlayer(service,item.Id,231,snapshot);
        var box=new Border{Child=preview,Height=262,CornerRadius=new CornerRadius(14),BorderThickness=new Thickness(1)};
        box.SetResourceReference(Border.BackgroundProperty,"field");box.SetResourceReference(Border.BorderBrushProperty,"hair");
        left.Children.Add(box);
        caption=Label("",13,"ink");caption.FontWeight=FontWeights.Medium;caption.Margin=new Thickness(0,12,0,0);left.Children.Add(caption);
        details=Label("",12,"muted");details.Margin=new Thickness(0,6,0,0);left.Children.Add(details);
        columns.Children.Add(left);Grid.SetColumn(fields,1);columns.Children.Add(fields);
        format=Choice(L("文件格式","Format"),[L("PNG · 单张","PNG · Still"),L("PNG · 序列","PNG · Sequence"),"APNG",L("WebP · 动图","WebP · Animated"),"GIF"],2);
        size=Choice(L("分辨率","Resolution"),sizes.Select(n=>$"{n} × {n}"+(n==4096?"  ·  4K":"")).ToArray(),1);
        fps=Choice(L("帧率","Frame rate"),rates.Select(n=>n+" FPS").ToArray(),2);
        duration=Range(L("循环时长","Duration"),.5,12,.5,StickerMotion.Duration(item.Id[4..])," s");
        var line=new Border{Height=1,Margin=new Thickness(0,6,0,7)};line.SetResourceReference(Border.BackgroundProperty,"hair");fields.Children.Add(line);
        yaw=Range(L("水平角度","Yaw"),-180,180,1,0,"°");
        pitch=Range(L("俯仰角度","Pitch"),-85,85,1,0,"°");
        var reset=Action(L("复位镜头","Reset camera"),"auxBtn");
        reset.HorizontalAlignment=HorizontalAlignment.Right;
        reset.Click+=(_,_)=>{yaw.Value=pitch.Value=0;};fields.Children.Add(reset);
        foreach(var select in new[]{format,size,fps})select.SelectionChanged+=(_,_)=>RefreshShot();
        foreach(var control in new[]{duration,yaw,pitch})control.ValueChanged+=(_,_)=>RefreshShot();
        Closing+=(_,a)=>{if(pending!=null){a.Cancel=true;closeAfter=true;pending.Cancel();}};
        PreviewKeyDown+=(_,a)=>{if(a.Key==System.Windows.Input.Key.Escape){a.Handled=true;Close();}};
        RefreshShot();
    }
    TextBlock Label(string content,double font,string tone){
        var t=new TextBlock{Text=content,FontSize=font,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
        t.SetResourceReference(TextBlock.ForegroundProperty,tone);return t;
    }
    Button Action(string text,string style){
        var b=new Button{Content=text,MinWidth=94,MinHeight=37,Margin=new Thickness(8,0,0,0),Padding=new Thickness(15,4,15,5)};
        b.SetResourceReference(StyleProperty,style);AutomationProperties.SetName(b,text);return b;
    }
    void Row(string name,FrameworkElement field){
        AutomationProperties.SetName(field,name);
        var row=new DockPanel{Margin=new Thickness(0,4,0,6),MinHeight=35};
        var label=Label(name,13,"secondary");label.Width=Words.English?90:78;
        DockPanel.SetDock(label,Dock.Left);row.Children.Add(label);row.Children.Add(field);
        fields.Children.Add(row);
    }
    ComboBox Choice(string title,string[] items,int selected){
        var box=new ComboBox{ItemsSource=items,SelectedIndex=selected,MinHeight=35};
        Row(title,box);return box;
    }
    Slider Range(string title,double min,double max,double step,double initial,string unit){
        var panel=new DockPanel();
        var value=Label("",13,"ink");value.Width=54;value.TextAlignment=TextAlignment.Right;
        DockPanel.SetDock(value,Dock.Right);panel.Children.Add(value);
        var slider=new Slider{Minimum=min,Maximum=max,Value=initial,TickFrequency=step,SmallChange=step,IsSnapToTickEnabled=true,
            IsMoveToPointEnabled=true,VerticalAlignment=VerticalAlignment.Center,Style=(Style)FindResource("personaSlider")};
        AutomationProperties.SetName(slider,title);
        void Sync()=>value.Text=slider.Value.ToString("0.#")+unit;
        slider.ValueChanged+=(_,_)=>Sync();Sync();
        panel.Children.Add(slider);Row(title,panel);return slider;
    }
    void RefreshShot(){
        var shot=Current;
        bool animated=shot.Format!=StickerFormat.Png;
        duration.IsEnabled=fps.IsEnabled=animated;
        preview.Shot=shot;preview.Replay();
        caption.Text=animated?L($"{shot.Count} 帧  ·  {shot.Seconds:0.#} 秒  ·  无限循环",$"{shot.Count} frames  ·  {shot.Seconds:0.#} s  ·  Loop") : L("透明背景 · 单帧","Transparent still");
        details.Text=(lookNote.Length==0?L("当前外观","Current look"):lookNote)+"\n"+
            (shot.Format==StickerFormat.Gif?L("GIF 只支持全透明或不透明，时长精度为 0.01 秒。","GIF uses binary transparency and 0.01 s timing."):
            L("保留半透明边缘。","Preserves translucent edges."));
        status.Text=service.Realtime?L("导出使用影院级画质","Export at Cinema quality"):L("静态预览 · 导出会单独使用显卡","Still preview · Export uses the GPU");
    }
    async void Save(){
        if(pending!=null)return;
        try{
            var shot=Current;
            string path;
            if(shot.Format==StickerFormat.Sequence){
                var folder=new OpenFolderDialog{Title=L("为 PNG 序列选择保存位置","Choose where to save the PNG sequence")};
                if(folder.ShowDialog(this)!=true)return;
                path=Path.Combine(folder.FolderName,"MIU-"+asset.Id[4..]+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            }else{
                string ext=shot.Format.ToString().ToLowerInvariant();
                var file=new SaveFileDialog{FileName="MIU-"+asset.Id[4..],Filter=$"{shot.Format} (*.{ext})|*.{ext}",DefaultExt="."+ext,AddExtension=true,OverwritePrompt=true};
                if(file.ShowDialog(this)!=true)return;
                path=file.FileName;
            }
            service.CheckDestination(path);
            var export=new StickerExport(service.Appearance,asset.Id,snapshot);
            var token=pending=new();
            fields.IsEnabled=save.IsEnabled=false;cancel.Content=L("取消导出","Cancel export");
            progress.Maximum=shot.Count;progress.Value=0;progress.Visibility=Visibility.Visible;
            status.Text=L("正在渲染…","Rendering…");
            var advance=new Progress<int>(n=>{
                if(pending!=token)return;
                progress.Value=n;status.Text=L($"已完成 {n} / {shot.Count} 帧",$"Rendered {n} / {shot.Count} frames");
            });
            await Task.Run(()=>export.Save(path,shot,advance,token.Token));
            status.Text=L("已导出 · ","Saved · ")+Path.GetFileName(path);status.ToolTip=path;
        }catch(OperationCanceledException){status.Text=L("已取消导出","Export cancelled");}
        catch(Exception ex){status.Text=L("未能导出。","Export failed. ")+U.Safe(ex.Message);}
        finally{
            pending?.Dispose();pending=null;
            fields.IsEnabled=save.IsEnabled=true;cancel.Content=L("关闭","Close");
            progress.Visibility=Visibility.Collapsed;
            if(closeAfter)Close();
        }
    }
}
