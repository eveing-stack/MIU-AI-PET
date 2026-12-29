using System;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using MiuStudio;

namespace Miu;

internal sealed class StickerPlayer:Grid
{
    readonly StickerEngine e;
    readonly string id,snapshot;
    readonly Image image=new(){Stretch=Stretch.Uniform};
    readonly TextBlock label=new(){TextAlignment=TextAlignment.Center,VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap};
    readonly DispatcherTimer tick=new(DispatcherPriority.Background);
    StickerFrames data;
    ScrollViewer scroll;
    Window owner;
    CancellationTokenSource loading;
    int current;
    internal int Advances{get;private set;}
    internal bool Running=>tick.IsEnabled||subscribed&&Realtime&&BubbleMotion.Animate;
    internal bool Realtime{get;private set;}
    internal bool HasFrame=>image.Source!=null;

    public StickerPlayer(StickerEngine engine,string asset,double size,string snapshot=null){
        e=engine;id=asset;this.snapshot=snapshot;
        Width=Height=size;
        RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
        Margin=new Thickness(1);Children.Add(label);Children.Add(image);
        label.SetResourceReference(TextBlock.ForegroundProperty,"secondary");
        label.Text=Words.T("载入表情…");
        AutomationProperties.SetName(this,Words.English?"Animated sticker":"动态表情");
        Loaded+=(_,_)=>{
            for(DependencyObject p=VisualTreeHelper.GetParent(this);p!=null;p=VisualTreeHelper.GetParent(p))
                if(p is ScrollViewer sv&&sv.VerticalScrollBarVisibility!=ScrollBarVisibility.Disabled)scroll=sv;
            if(scroll!=null)scroll.ScrollChanged+=Scrolled;
            owner=Window.GetWindow(this);
            if(owner!=null)owner.StateChanged+=Changed;
            Sync();
        };
        Unloaded+=(_,_)=>{
            if(scroll!=null)scroll.ScrollChanged-=Scrolled;scroll=null;
            if(owner!=null)owner.StateChanged-=Changed;owner=null;
            Stop();data=null;image.Source=null;
        };
        IsVisibleChanged+=(_,_)=>Sync();
        if(snapshot!=null&&asset.StartsWith("miu-",StringComparison.Ordinal)){
            Cursor=System.Windows.Input.Cursors.Hand;
            MouseLeftButtonUp+=(_,a)=>{if(!a.Handled)Replay();};
        }
        tick.Tick+=(_,_)=>{
            if(!OnScreen()||!BubbleMotion.Animate){Stop();return;}
            current=(current+1)%data.Images.Count;image.Source=data.Images[current];Advances++;
            tick.Interval=TimeSpan.FromMilliseconds(data.Delays[current]);
        };
    }
    void Changed(object o,EventArgs a)=>Sync();
    void Scrolled(object o,ScrollChangedEventArgs a)=>Sync();
    bool OnScreen(){
        if(!IsVisible||!IsLoaded||owner?.WindowState==WindowState.Minimized)return false;
        if(scroll==null)return true;
        try{
            var rect=TransformToAncestor(scroll).TransformBounds(new Rect(RenderSize));
            return rect.IntersectsWith(new Rect(scroll.RenderSize));
        }catch(InvalidOperationException){return false;}
    }
    internal StickerShot Shot;
    readonly float[] key=new float[28];
    bool subscribed,readback,historic;
    Look shown;
    LookBook library;
    string name,mood;
    int pixels;
    double elapsed;
    IntPtr surface;
    D3DImage shared;
    WriteableBitmap copy;
    internal void Disconnect(){
        Realtime=false;
        if(surface!=IntPtr.Zero){
            try{
                if(shared!=null){
                    shared.Lock();
                    try{shared.SetBackBuffer(D3DResourceType.IDirect3DSurface9,IntPtr.Zero);}
                    finally{shared.Unlock();}
                }
            }catch(Exception ex)when(Optics.DeviceError(ex)){}
            finally{Optics.ReleaseLive(surface);surface=IntPtr.Zero;}
        }
        shared=null;copy=null;shown=null;library=null;pixels=0;image.Source=null;readback=false;
    }
    internal void Still(){
        Disconnect();
        image.Source=Emergency.Still(mood);label.Visibility=Visibility.Collapsed;
        ToolTip=name+(Words.English?" · Still image":" · 静态保护");
    }
    internal void Replay(){elapsed=0;current=0;shown=null;Sync();}
    void SelectLook(LookBook book){
        library=book;historic=snapshot!=null&&book.KeepHistory;
        shown=historic?book.History(snapshot):book.Applied;
        string note="";
        if(shown==null){shown=Look.Preset(0);note=Words.English?" · Original look unavailable, using Pearl":" · 无历史外观，使用珍珠白";}
        else if(!book.HasLighting(shown.Map))note=Words.English?" · Missing lighting, using studio":" · 缺少环境光，使用内置灯光";
        else if(historic)note=Words.English?" · As sent":" · 发送时外观";
        ToolTip=name+note;
    }
    bool tiled;
    internal bool InForeground=>owner?.IsActive==true;
    internal bool CheckVisibility(){
        if(OnScreen())return true;
        Stop();return false;
    }
    internal int Pixels(LookBook book)=>Math.Clamp((int)Math.Ceiling(Width*VisualTreeHelper.GetDpi(this).DpiScaleX*book.Plan.Scale),128,768);
    internal void RenderLive(Optics gpu,LookBook book,double dt,StickerSurface sheet=null,int index=-1){
        int size=Pixels(book);
        bool animate=BubbleMotion.Animate;
        if(pixels!=size||tiled!=(sheet!=null)){Disconnect();pixels=size;tiled=sheet!=null;}
        if(shown==null||library!=book||historic!=(snapshot!=null&&book.KeepHistory)||!historic&&shown!=book.Applied)SelectLook(book);
        else if(!animate&&Realtime)return;
        if(animate&&Realtime)elapsed+=dt;
        double phase=animate?elapsed/(Shot?.Seconds??StickerMotion.Duration(mood))%1:0;
        StickerMotion.Sample(key,mood,pixels,Shot?.Format==StickerFormat.Png?.18:phase);
        var pose=Pose.From(key);
        if(Shot!=null){pose.Yaw+=Shot.Yaw*Math.PI/180;pose.Pitch+=Shot.Pitch*Math.PI/180;}
        if(sheet!=null){
            if(index<0)return;
            image.Source=sheet.Paint(gpu,index,shown,pose);
            label.Visibility=Visibility.Collapsed;Realtime=true;Advances++;
            return;
        }
        if(!readback&&surface==IntPtr.Zero){
            surface=gpu.NewSurface(pixels,out var back);
            if(surface==IntPtr.Zero)readback=true;
            else{
                shared=new D3DImage();
                shared.Lock();
                try{shared.SetBackBuffer(D3DResourceType.IDirect3DSurface9,back,true);}
                finally{shared.Unlock();}
            }
        }
        if(readback){
            copy=gpu.Frame(pixels,pixels,shown,pose,-1,1,copy,book.Plan.Samples);
            image.Source=copy;
        }else{
            bool locked=shared.TryLock(new Duration(TimeSpan.Zero));
            try{
                if(!locked)return;
                gpu.Animate(surface,pixels,shown,pose);
                shared.AddDirtyRect(new Int32Rect(0,0,pixels,pixels));
            }finally{shared.Unlock();}
            image.Source=shared;
        }
        label.Visibility=Visibility.Collapsed;Realtime=true;Advances++;
    }
    void Stop(){
        if(subscribed){subscribed=false;e.Stage.Remove(this);}
        tick.Stop();loading?.Cancel();loading=null;
    }
    async void Sync(){
        if(!OnScreen()){Stop();return;}
        if(subscribed)return;
        if(data==null){
            if(loading!=null)return;
            var c=loading=new();
            try{
                var a=e.Get(id)??throw new System.IO.FileNotFoundException();
                name=Words.T(a.Name);ToolTip=name;
                AutomationProperties.SetName(this,"MIU · "+name);
                if(a.Builtin){mood=id[4..];subscribed=true;e.Stage.Add(this);return;}
                var frames=await e.LoadAsync(a,c.Token);
                if(c.IsCancellationRequested)return;
                data=frames;current=0;image.Source=data.Images[0];label.Visibility=Visibility.Collapsed;
            }catch(OperationCanceledException){return;}
            catch(Exception){
                if(!c.IsCancellationRequested){
                    label.Text=Words.English?"[Unavailable]":"[表情不可用]";
                    label.Visibility=Visibility.Visible;AutomationProperties.SetName(this,label.Text);
                }
                return;
            }finally{if(loading==c)loading=null;c.Dispose();}
        }
        if(OnScreen()&&data.Images.Count>1&&!tick.IsEnabled&&BubbleMotion.Animate){
            tick.Interval=TimeSpan.FromMilliseconds(data.Delays[current]);tick.Start();
        }
    }
}
