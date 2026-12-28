using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using static Miu.WorkView;

namespace Miu;

internal static partial class SharedAttachments326
{
    const string OrderFormat="MIU.Attachment.Order";
    static MediaAsset326 dragging;

    static void ArrangeTile(Engine e,Button button,MediaAsset326 item)
    {
        Point? start=null;
        button.AllowDrop=true;
        button.PreviewMouseLeftButtonDown+=(_,a)=>start=a.GetPosition(button);
        button.PreviewMouseLeftButtonUp+=(_,_)=>start=null;
        button.PreviewMouseMove+=(_,a)=>{
            if(start==null||a.LeftButton!=MouseButtonState.Pressed||dragging!=null)return;
            var distance=a.GetPosition(button)-start.Value;
            if(Math.Abs(distance.X)<SystemParameters.MinimumHorizontalDragDistance&&
               Math.Abs(distance.Y)<SystemParameters.MinimumVerticalDragDistance)return;
            start=null;dragging=item;button.ReleaseMouseCapture();button.Opacity=.55;
            try{DragDrop.DoDragDrop(button,new DataObject(OrderFormat,item.Id),DragDropEffects.Move);}
            finally{dragging=null;button.Opacity=1;}
        };
        bool CanDrop(DragEventArgs a)=>dragging?.Sid==item.Sid&&dragging.Id!=item.Id&&a.Data.GetDataPresent(OrderFormat);
        button.DragOver+=(_,a)=>{
            if(!CanDrop(a))return;
            a.Handled=true;a.Effects=DragDropEffects.Move;button.Opacity=.65;
            button.BringIntoView();
        };
        button.DragLeave+=(_,_)=>button.Opacity=1;
        button.Drop+=(_,a)=>{
            button.Opacity=1;
            if(!CanDrop(a))return;
            a.Handled=true;a.Effects=DragDropEffects.Move;
            e.Attachments.MoveBeforeOrAfter(dragging.Id,item.Id);
        };
    }

    internal static string PictureDetails(MediaAsset326 asset)
    {
        string format=Path.GetExtension(asset.Label).TrimStart('.').ToUpperInvariant();
        var dimensions=Regex.Match(asset.Summary??"", @"(\d{1,6})\s*[×x]\s*(\d{1,6})");
        string size=asset.Size>=1048576?$"{asset.Size/1048576d:0.##} MB":$"{asset.Size/1024d:0.#} KB";
        return format+(dimensions.Success?"   ·   "+dimensions.Value+" px":"")+"   ·   "+size;
    }
    internal static DataObject PictureData(BitmapSource source)
    {
        var encoded=new PngBitmapEncoder();encoded.Frames.Add(BitmapFrame.Create(source));
        var stream=new MemoryStream();encoded.Save(stream);stream.Position=0;
        var data=new DataObject();data.SetImage(source);data.SetData("PNG",stream,false);
        return data;
    }

    static void PhotoMenu(Engine e,FrameworkElement target,Func<MediaAsset326> current,Action<BitmapSource> original)
    {
        var menu=Material.Flyout(Owner(e),218);
        target.ContextMenu=menu;
        menu.Opened+=(_,_)=>{if(Window.GetWindow(target) is {} owner)menu.Resources=owner.Resources;};
        void Item(string title,string glyph,Func<MediaAsset326,string,Task> task)
        {
            var button=Material.MenuAction(title,glyph);
            button.Click+=async(_,_)=>{
                var asset=current();
                try{
                    using var op=e.S.HoldStorage();
                    await InspectorIndex326.VerifyOriginal(e,asset,e.PC.Stopper.Token);
                    if(asset==current()&&target.IsLoaded)await task(asset,e.Attachments.PathOf(asset));
                }catch(Exception ex){
                    e.Event(U.Safe(ex.Message));
                    MessageBox.Show(Window.GetWindow(target)??Owner(e),L("无法读取这张图片，请在附件库检查原件。","Unable to read this file. Check the original in Attachments."),title,MessageBoxButton.OK,MessageBoxImage.Information);
                }
            };
            menu.Items.Add(button);
        }
        async Task<BitmapImage> Full(string path)=>await Task.Run(()=>{
            using var f=File.OpenRead(path);
            var header=BitmapDecoder.Create(f,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None).Frames[0];
            if((long)header.PixelWidth*header.PixelHeight>100_000_000)throw new IOException("Image too large");
            return Picture(path,0);
        });
        Item(L("查看原图","View original"),"\uE740",async(a,path)=>{
            var source=await Full(path);
            if(current()==a&&target.IsLoaded)original(source);
        });
        Item(L("复制图片","Copy image"),"\uE8C8",async(_,path)=>Clipboard.SetDataObject(PictureData(await Full(path)),true));
        Item(L("图片另存为…","Save image as…"),"\uE74E",async(a,path)=>{
            var ext=Path.GetExtension(a.Label).ToLowerInvariant();
            if(Attachments326.Kind(a.Label)!="图片"||ext.Length<2||ext.Skip(1).Any(c=>!char.IsLetterOrDigit(c)))throw new IOException();
            var dialog=new SaveFileDialog{FileName=Path.GetFileName(a.Label),DefaultExt=ext,Filter=ext[1..].ToUpperInvariant()+"|*"+ext,AddExtension=true};
            if(dialog.ShowDialog(Window.GetWindow(target))!=true)return;
            if(!Path.GetExtension(dialog.FileName).Equals(ext,StringComparison.OrdinalIgnoreCase)||string.Equals(path,dialog.FileName,StringComparison.OrdinalIgnoreCase))throw new IOException();
            string pending=dialog.FileName+"."+U.Id()+".part";
            try{
                using(var input=File.OpenRead(path))using(var output=new FileStream(pending,FileMode.CreateNew,FileAccess.Write))
                    await input.CopyToAsync(output,e.PC.Stopper.Token);
                if(!string.Equals(await Task.Run(()=>U.Hash(pending)),a.Hash,StringComparison.OrdinalIgnoreCase))throw new IOException();
                File.Move(pending,dialog.FileName,true);
            }finally{if(File.Exists(pending))File.Delete(pending);}
        });
    }
}
