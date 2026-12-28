using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Miu;

static partial class Release082Checks
{
    // Synthetic test fixtures never read from or write to the user's clipboard.
    static BitmapSource Sample(int w,int h,int n)
    {
        var visual=new DrawingVisual();
        using(var draw=visual.RenderOpen()){
            draw.DrawRoundedRectangle(new LinearGradientBrush(Color.FromRgb(214,227,254),Color.FromRgb(198,240,250),34),null,new Rect(0,0,w,h),w*.067,w*.067);
            var colors=new[]{Colors.OrangeRed,Colors.RoyalBlue,Colors.SeaGreen};
            for(int i=0;i<=n;i++)draw.DrawEllipse(new SolidColorBrush(colors[n]),null,new Point(w*(i+1)/(n+2.0),h*.5),w*.10,w*.10);
        }
        var bitmap=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        bitmap.Render(visual);bitmap.Freeze();return bitmap;
    }
    static async Task Until(Func<bool> success,string name,int seconds=10)
    {
        for(int i=0;i<seconds*20;i++){if(success()){Check(true,name);return;}await Task.Delay(50);}
        throw new InvalidOperationException(name);
    }
    static async Task Pictures(Engine e,string dir)
    {
        e.S.S["attachmentsLocalOnly"]=true;e.S.S["keepAttachmentCopy"]=false;
        e.Books.Session=U.Id();string sid=e.Books.Session;
        var d=e.Desk;d.Select("聊天");e.Dispatch("bubble");await Task.Delay(390);
        var edit=Find<TextBox>(d,"消息草稿");var w=e.bubble;
        for(int i=0;i<3;i++){
            var data=SharedAttachments326.PictureData(Sample(1600+i,970,i));
            var receiver=i==1?w.Draft:edit;
            receiver.RaiseEvent(new DataObjectPastingEventArgs(data,false,"PNG"));
            d.UpdateLayout();Check(Nodes<Border>(d).Any(x=>AutomationProperties.GetName(x)=="正在准备图片"),"Preview before asynchronous file import "+i+" "+e.Attachments.Pasting.Count+" "+e.Activity);
            await Until(()=>e.Attachments.Pasting.Count==0,"Paste complete");
            Check(e.Attachments.Pending(sid).Count==i+1,"Pasted item selected exactly once");
        }
        var images=e.Attachments.Pending(sid);
        Check(images.All(a=>a.Copied&&File.Exists(e.Attachments.PathOf(a))),"Paste managed independently of source paths");
        e.Attachments.MoveBeforeOrAfter(images[2].Id,images[0].Id);
        string[] order={images[2].Id,images[0].Id,images[1].Id};
        Check(e.Attachments.Pending(sid).Select(x=>x.Id).SequenceEqual(order),"Pending order follows drop target");
        await Task.Delay(230);d.UpdateLayout();w.UpdateLayout();var preview=Find<Button>(d,"预览 图片3");
        Check(Find<Button>(w,"预览 图片3").IsVisible,"Preview synchronized with floating window");
        await Capture(d,dir,"three-images");w.SavePreview(Path.Combine(dir,"bubble-photos.png"));
        var third=Find<Button>(w,"移出 图片2");
        var strip=Nodes<ScrollViewer>(w).Single(x=>Nodes<Button>(x).Contains(third)&&x.HorizontalScrollBarVisibility==ScrollBarVisibility.Auto);
        Check(strip.ScrollableWidth<1,"First three image controls fully visible in compact composer");
        Press(preview);await Task.Delay(440);
        var view=Application.Current.Windows.OfType<Window>().Single(x=>x.Title.Contains("图片预览"));
        var picture=Find<Image>(view,"图片3");
        Check(picture.Source is BitmapSource src&&src.PixelWidth<=1440&&Nodes<TextBlock>(view).Any(x=>x.Text.Contains("1602×970")),"True resolution displayed above reduced-size preview");
        var menu=picture.ContextMenu;
        Check(menu.Items.Count==3,"Viewer has copy, save, original");
        menu.Items.OfType<MenuItem>().First().RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        await Until(()=>picture.Source is BitmapSource bmp&&bmp.PixelWidth==1602,"Full-resolution decode");
        byte[] pixel=new byte[4];var rgba=new FormatConvertedBitmap((BitmapSource)picture.Source,PixelFormats.Bgra32,null,0);
        rgba.CopyPixels(new Int32Rect(0,0,1,1),pixel,4,0);Check(pixel[3]==0,"Transparent corner survives paste and full preview");
        rgba.CopyPixels(new Int32Rect(800,485,1,1),pixel,4,0);Check(pixel[3]==255&&pixel[1]>pixel[2],"Content remains visible");
        var scroller=Nodes<ScrollViewer>(view).First(x=>x.Content==picture);
        double before=picture.Width;
        scroller.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice,Environment.TickCount,120){RoutedEvent=Mouse.PreviewMouseWheelEvent});
        Check(picture.Width>before,"Wheel zoom");
        Press(Find<Button>(view,"适应窗口"));await Task.Delay(240);
        Check(picture.ActualWidth<=scroller.ActualWidth+1,"Fit resets zoom");
        Frame((FrameworkElement)view.Content,Path.Combine(dir,"image-view.png"));
        view.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(view),Environment.TickCount,Key.Right){RoutedEvent=Keyboard.PreviewKeyDownEvent});
        await Task.Delay(180);Check(Find<Image>(view,"图片1").IsVisible,"Arrow navigation respects new order");
        view.Close();
        edit.Text="分析这些参考画面";w.Submit();
        await Until(()=>!e.Busy&&e.Books.TailRows(sid,2).Count==2,"Attachment send stored");
        Check(edit.Text==""&&w.Draft.Text==""&&e.Attachments.Pending(sid).Count==0&&e.Books.LoadDraft(sid)=="","Both drafts and strip clear after acceptance");
        var msg=e.Books.TailRows(sid,2)[1];
        Check(e.Attachments.Sent(sid,msg[4]).Select(a=>a.Id).SequenceEqual(order),"History and retry preserve new order");
        await Capture(d,dir,"image-message");w.Hide();
    }
}
