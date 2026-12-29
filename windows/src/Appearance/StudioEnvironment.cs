#nullable enable
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using Microsoft.Win32;

namespace MiuStudio;

public partial class Studio
{
    void EnvironmentControls()
    {
        var row=new DockPanel();
        var change=ButtonFor(L("更换…","Change…"),LoadEnvironment);
        Outline(change);change.Height=37;DockIn(row,change,Dock.Right);
        var picture=new Image{Width=78,Height=39,Stretch=Stretch.Fill,Margin=new Thickness(0,0,10,0)};
        var path=Draft.Map==""?Optics.BuiltIn:book.TexturePath(Draft.Map);
        try{
            using var file=File.OpenRead(path);
            byte[] rgb=new byte[512*256*3],bytes=new byte[512*256*8];
            file.ReadExactly(bytes);
            for(int i=0;i<rgb.Length;i++){
                float value=(float)BitConverter.ToHalf(bytes,i/3*8+i%3*2);
                rgb[i]=(byte)Math.Clamp(255*Math.Sqrt(value/(value+1)),0,255);
            }
            picture.Source=BitmapSource.Create(512,256,96,96,PixelFormats.Rgb24,null,rgb,512*3);
        }catch(Exception ex)when(LookBook.IsInputError(ex)){}
        picture.Clip=new RectangleGeometry(new Rect(0,0,78,39),6,6);
        DockIn(row,picture,Dock.Left);
        row.Children.Add(Text(Draft.Map==""?L("内置摄影棚","Studio"):picture.Source!=null?L("本地环境","Local map"):L("文件缺失","Missing map"),14));
        Add(row,12);
        var hint=Paragraph(L("支持 2∶1 全景 HDR 和 EXR。仅用于反射和照明。","2:1 HDR and EXR panoramas. Used for reflections and lighting only."),B("muted"));
        Add(hint,8);
        if(Draft.Map!=""){
            var reset=ButtonFor(L("使用内置环境","Use built-in environment"),RestoreEnvironment);
            Outline(reset);Add(reset,12);
        }
        Add(new Border{Height=10});
    }
    void RestoreEnvironment(){
        Adjust(l=>l.Map="");RefreshPanel(true);
    }
    bool KeepMap(byte[] data){
        try{book.AddLighting(data);return true;}
        catch(Exception ex)when(LookBook.IsInputError(ex)){Alert(L("无法保存环境贴图。请检查文件权限和可用空间。","Could not save this map. Check permissions and disk space."));return false;}
    }
    void MissingEnvironment()=>Ask(L("找不到环境贴图","Missing environment"),
        L("预览暂用内置摄影棚，已保存的外观保持不变。","The preview uses the built-in studio. Saved looks are unchanged."),
        L("重新选择…","Locate…"),LoadEnvironment,L("改用内置","Use studio"),RestoreEnvironment,L("取消","Cancel"));
    async void LoadEnvironment()
    {
        var open=new OpenFileDialog{Title=L("选择本地环境贴图","Choose a local environment"),Filter="HDR / EXR|*.hdr;*.exr",AddToRecent=false};
        if(open.ShowDialog(Window.GetWindow(this))!=true)return;
        using var cancel=new CancellationTokenSource();
        var body=new StackPanel();
        body.Children.Add(PanelTitle(L("正在处理光照","Preparing lighting")));
        body.Children.Add(Paragraph(Path.GetFileName(open.FileName),B("muted")));
        var stop=ButtonFor(L("取消","Cancel"),()=>CloseFlyout(false));Outline(stop);body.Children.Add(stop);
        ShowPanel(body,_=>cancel.Cancel(),true);
        try{
            var texture=await Task.Run(()=>EnvironmentMap.Read(open.FileName,cancel.Token),cancel.Token);
            if(cancel.IsCancellationRequested||!IsVisible)return;
            CloseFlyout(false);
            var old=Draft;
            var next=old.Copy();next.Map=LookBook.Hash(texture);
            next.Aurora=next.Smart=false;
            View.Look=next;View.TempLighting=texture;
            var preview=new StackPanel();
            preview.Children.Add(PanelTitle(L("环境预览","Environment preview")));
            preview.Children.Add(Paragraph(Path.GetFileName(open.FileName)+"\n"+L("仅保留照明数据，不会复制原文件。","Keeps only the lighting data. The original file is not copied."),B("muted")));
            var controls=Row();controls.HorizontalAlignment=HorizontalAlignment.Right;
            var back=ButtonFor(L("取消","Cancel"),()=>CloseFlyout(false));back.Margin=new Thickness(0,0,8,0);
            var use=ButtonFor(L("使用环境","Use map"),()=>CloseFlyout(true));Primary(use);use.Height=38;
            controls.Children.Add(back);controls.Children.Add(use);preview.Children.Add(controls);
            ShowPanel(preview,ok=>{
                View.Look=old;View.TempLighting=null;
                if(ok&&KeepMap(texture))ReplaceLook(next);
            },true);
        }catch(OperationCanceledException){}
        catch(Exception e)when(LookBook.IsInputError(e)||e is FormatException or OverflowException){
            if(!cancel.IsCancellationRequested&&IsVisible){
                CloseFlyout(false);
                Alert(L("无法读取此环境。请使用宽 512–8192 的 2∶1 RGBE HDR，或 RGB 扫描线 EXR（未压缩、ZIP、ZIPS）。","Use a 2:1 panorama, 512–8192 px wide. Supported formats are RGBE HDR and scanline RGB EXR (none, ZIP, ZIPS)."));
            }
        }
    }
}
