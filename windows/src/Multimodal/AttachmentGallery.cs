using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Miu;

internal static partial class SharedAttachments326 {
    internal static FrameworkElement Gallery(Engine e,string ids,bool compact){
        if(string.IsNullOrEmpty(ids))return null;
        var items=e.Attachments.Sent(e.Books.Session,ids);
        if(items.Count==0)return null;
        var panel=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Left,MaxWidth=compact?208:334,Margin=new Thickness(-3,-3,-3,4)};
        foreach(var a in items)panel.Children.Add(Tile(e,a,items,false,compact));
        return panel;
    }

    static void DraftTiles(Engine e,Panel strip,List<MediaAsset326> items,bool compact,BitmapSource[] pasting){
        var panel=new StackPanel{Orientation=Orientation.Horizontal};
        var sc=new ScrollViewer{Content=panel,Focusable=false,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,Margin=new Thickness(0,0,0,compact?4:6)};
        sc.PreviewMouseWheel+=(_,a)=>{
            if(sc.ScrollableWidth<=0)return;
            sc.ScrollToHorizontalOffset(sc.HorizontalOffset-a.Delta*.72);a.Handled=true;
        };
        strip.Children.Add(sc);
        foreach(var a in items)panel.Children.Add(Tile(e,a,items,true,compact));
        foreach(var image in pasting){
            var waiting=new Border{Width=compact?84:116,Height=compact?68:88,Margin=new Thickness(3),
                Background=new ImageBrush(image){Stretch=Stretch.UniformToFill},CornerRadius=new CornerRadius(11),Opacity=.77};
            AutomationProperties.SetName(waiting,WorkView.L("正在准备图片","Preparing image"));panel.Children.Add(waiting);
        }
        if(compact&&panel.Children.Count>1)sc.SizeChanged+=(_,args)=>{
            double room=Math.Floor(args.NewSize.Width/Math.Min(panel.Children.Count,3))-6;
            foreach(FrameworkElement child in panel.Children)child.MaxWidth=Math.Max(66,room);
        };
        if(BubbleMotion.Enabled)Material.Fade(panel,160,.65);
    }

    static Grid Tile(Engine e,MediaAsset326 a,List<MediaAsset326> items,bool draft,bool compact){
        var image=Cover(e,a,draft?320:640);
        bool single=items.Count==1;
        double width=draft?(compact?88:116):single?(compact?184:256):(compact?98:160);
        double height=draft?(compact?68:88):(compact?76:112);
        if(image!=null&&draft){
            width=height*Math.Clamp((double)image.PixelWidth/image.PixelHeight,.84,1.78);
        }
        if(image!=null&&!draft&&!single)height=Math.Min(height,width/Math.Min(1.78,(double)image.PixelWidth/image.PixelHeight));
        if(image!=null&&single&&!draft){
            double ratio=Math.Clamp((double)image.PixelWidth/image.PixelHeight,.65,2.3);
            height=Math.Min(width/ratio,compact?142:206);
            width=height*ratio;
        }
        if(image==null){width=compact?148:192;height=52;}
        var tile=new Grid{Width=width,Height=height,Margin=new Thickness(3),HorizontalAlignment=HorizontalAlignment.Left};
        string tag=DisplayTag(a);
        var b=Button(e,"",()=>{
            if(a.Kind=="图片"&&(image!=null||a.State=="已解析"))OpenPicture(e,a,items);
            else Preview(e,a);
        });
        b.Style=(Style)e.Desk.FindResource("mediaTile");
        b.Padding=b.Margin=new Thickness(0);
        string dest=e.S.Bool("attachmentsLocalOnly")?Words.T("本机"):e.S.Get("provider");
        b.ToolTip=tag+" · "+a.Label+"\n"+Words.T(a.State)+" · "+a.Size.ToString("N0")+" B"+
            (!draft||string.IsNullOrWhiteSpace(dest)?"":WorkView.L("\n发送所选预览至 ","\nSend selected previews to ")+dest);
        AutomationProperties.SetName(b,WorkView.L("预览 ","Preview ")+tag);
        if(image!=null){
            var brush=new ImageBrush(image){Stretch=Stretch.UniformToFill};
            b.Background=brush;
            RenderOptions.SetBitmapScalingMode(b,BitmapScalingMode.HighQuality);
        }else{
            var file=new StackPanel{Margin=new Thickness(11,3,draft?30:10,3)};
            file.Children.Add(WorkView.Text(tag,11,"brand"));
            var title=WorkView.Text(a.Label,12,"ink");
            title.TextTrimming=TextTrimming.CharacterEllipsis;title.TextWrapping=TextWrapping.NoWrap;
            file.Children.Add(title);
            b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.Content=file;
        }
        if(a.Kind=="图片"){
            PhotoMenu(e,b,()=>a,src=>OpenPicture(e,a,items,src));
            b.ToolTip+="\n"+PictureDetails(a);
        }
        if(draft&&!single)ArrangeTile(e,b,a);
        tile.Children.Add(b);
        if(image!=null&&!single){
            var text=new TextBlock{Text=tag,Foreground=Brushes.White,FontSize=10,FontWeight=FontWeights.SemiBold};
            tile.Children.Add(new Border{Background=Material.B("#B5121F37"),CornerRadius=new CornerRadius(6),
                IsHitTestVisible=false,Padding=new Thickness(5,2,5,2),Margin=new Thickness(5),HorizontalAlignment=HorizontalAlignment.Left,
                VerticalAlignment=VerticalAlignment.Bottom,Child=text});
        }
        if(draft){
            var remove=Button(e,"",()=>e.Attachments.Choose(a.Id,false));
            remove.Style=(Style)e.Desk.FindResource("mediaTile");
            remove.Content=new TextBlock{FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),Text="\uE711",FontSize=10,Foreground=Brushes.White};
            remove.Width=remove.Height=23;remove.Background=Material.B("#C015223A");
            remove.Padding=new Thickness(0);remove.Margin=new Thickness(0,4,4,0);
            remove.HorizontalAlignment=HorizontalAlignment.Right;remove.VerticalAlignment=VerticalAlignment.Top;
            string action=WorkView.L("移出 ","Remove ")+tag;
            remove.ToolTip=action+WorkView.L("（原件保留）"," (keep original)");
            AutomationProperties.SetName(remove,action);tile.Children.Add(remove);
        }
        return tile;
    }

    static void OpenPicture(Engine e,MediaAsset326 current,List<MediaAsset326> items,BitmapSource original=null){
        var photos=items.Where(a=>a.Kind=="图片").ToList();
        int index=photos.IndexOf(current);
        var box=new DockPanel{Margin=new Thickness(15,0,15,12)};
        var tools=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,9,0,0)};
        DockPanel.SetDock(tools,Dock.Bottom);box.Children.Add(tools);
        var details=WorkView.Text("",12,"secondary");details.TextAlignment=TextAlignment.Center;details.Margin=new Thickness(0,10,0,0);
        DockPanel.SetDock(details,Dock.Bottom);box.Children.Add(details);
        var picture=new Image{Stretch=Stretch.Fill,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        RenderOptions.SetBitmapScalingMode(picture,BitmapScalingMode.HighQuality);
        var viewport=new ScrollViewer{Content=picture,HorizontalScrollBarVisibility=ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,HorizontalContentAlignment=HorizontalAlignment.Center,
            VerticalContentAlignment=VerticalAlignment.Center,Focusable=false};
        var stage=new Border{Child=viewport,ClipToBounds=true,CornerRadius=new CornerRadius(12)};
        stage.SetResourceReference(Border.BackgroundProperty,"surface2");box.Children.Add(stage);
        var window=Dialog(e,WorkView.L("图片预览","Image preview"),box,
            Math.Min(970,SystemParameters.WorkArea.Width*.88),Math.Min(700,SystemParameters.WorkArea.Height*.86));
        window.ShowInTaskbar=false;
        var percent=WorkView.Text("",12,"secondary");percent.Width=54;percent.TextAlignment=TextAlignment.Center;percent.VerticalAlignment=VerticalAlignment.Center;
        var count=WorkView.Text("",12,"secondary");count.VerticalAlignment=VerticalAlignment.Center;count.Margin=new Thickness(6,0,6,0);
        double zoom=1;
        bool fitted=true;
        void Zoom(double target,Point? anchor=null){
            if(picture.Source is not BitmapSource src||viewport.ActualWidth<1||viewport.ActualHeight<1)return;
            double native=1/VisualTreeHelper.GetDpi(window).DpiScaleX;
            double fit=Math.Min(viewport.ActualWidth/src.PixelWidth,viewport.ActualHeight/src.PixelHeight);
            var pt=anchor??new Point(viewport.ActualWidth/2,viewport.ActualHeight/2);
            double x=(pt.X+viewport.HorizontalOffset-Math.Max(0,(viewport.ActualWidth-picture.ActualWidth)/2))/zoom;
            double y=(pt.Y+viewport.VerticalOffset-Math.Max(0,(viewport.ActualHeight-picture.ActualHeight)/2))/zoom;
            fitted=target==0;
            zoom=fitted?fit:Math.Clamp(target,Math.Min(fit,native)*.5,Math.Max(fit,native*8));
            picture.Width=src.PixelWidth*zoom;picture.Height=src.PixelHeight*zoom;
            picture.Cursor=zoom>fit?Cursors.SizeAll:Cursors.Hand;
            percent.Text=(zoom/native).ToString("P0");
            viewport.ScrollToHorizontalOffset(fitted?0:x*zoom-pt.X);
            viewport.ScrollToVerticalOffset(fitted?0:y*zoom-pt.Y);
        }
        bool loading=false;
        async void Load(int delta){
            if(loading)return;
            index=(index+photos.Count+delta)%photos.Count;
            var a=photos[index];
            loading=true;
            try{await EnsurePicture(e,a,e.PC.Stopper.Token);}
            catch(Exception ex){
                if(window.IsVisible){e.Event(U.Safe(ex.Message));window.Close();}
                return;
            }finally{loading=false;}
            if(!window.IsVisible)return;
            picture.Source=original??Cover(e,a,0);picture.ToolTip=a.Label;
            details.Text=PictureDetails(a)+(original==null?"":WorkView.L("   ·   原图","   ·   Original"));
            original=null;
            count.Text=$"{index+1} / {photos.Count}";
            if(picture.Source==null){e.Event(WorkView.L("图片预览不可用。","Preview unavailable."));window.Close();return;}
            AutomationProperties.SetName(picture,DisplayTag(a));Zoom(0);
        }
        void Tool(string label,string tip,Action task){
            var button=Button(e,label,task);button.Style=(Style)e.Desk.FindResource("auxBtn");
            button.ToolTip=tip;AutomationProperties.SetName(button,tip);button.MinWidth=32;
            tools.Children.Add(button);
        }
        if(photos.Count>1){
            Tool("‹",WorkView.L("上一张","Previous"),()=>Load(-1));tools.Children.Add(count);
            Tool("›",WorkView.L("下一张","Next"),()=>Load(1));
        }
        Tool("−",WorkView.L("缩小","Zoom out"),()=>Zoom(zoom/1.24));tools.Children.Add(percent);
        Tool("+",WorkView.L("放大","Zoom in"),()=>Zoom(zoom*1.24));
        Tool(WorkView.L("适应","Fit"),WorkView.L("适应窗口","Fit to window"),()=>Zoom(0));
        viewport.SizeChanged+=(_,_)=>{if(fitted)Zoom(0);};
        viewport.PreviewMouseWheel+=(_,k)=>{Zoom(zoom*Math.Pow(1.16,k.Delta/120d),k.GetPosition(viewport));k.Handled=true;};
        Point origin=new();double left=0,top=0;
        viewport.MouseLeftButtonDown+=(_,k)=>{
            origin=k.GetPosition(viewport);
            if(k.ClickCount==2){Zoom(0);k.Handled=true;return;}
            left=viewport.HorizontalOffset;top=viewport.VerticalOffset;viewport.CaptureMouse();
        };
        viewport.MouseMove+=(_,k)=>{
            if(!viewport.IsMouseCaptured)return;
            var offset=k.GetPosition(viewport)-origin;
            viewport.ScrollToHorizontalOffset(left-offset.X);viewport.ScrollToVerticalOffset(top-offset.Y);
        };
        viewport.MouseLeftButtonUp+=(_,_)=>viewport.ReleaseMouseCapture();
        window.PreviewKeyDown+=(_,k)=>{
            switch(k.Key){
                case Key.Escape:window.Close();break;
                case Key.Left when photos.Count>1:Load(-1);break;
                case Key.Right when photos.Count>1:Load(1);break;
                case Key.Add:case Key.OemPlus:Zoom(zoom*1.24);break;
                case Key.Subtract:case Key.OemMinus:Zoom(zoom/1.24);break;
                case Key.D0:Zoom(0);break;
                default:return;
            }
            k.Handled=true;
        };
        PhotoMenu(e,picture,()=>photos[index],src=>{
            picture.Source=src;details.Text=PictureDetails(photos[index])+WorkView.L("   ·   原图","   ·   Original");
            Zoom(1/VisualTreeHelper.GetDpi(window).DpiScaleX);
        });
        window.Loaded+=(_,_)=>Load(0);window.Show();
    }
}
