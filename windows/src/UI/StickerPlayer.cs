using System;using System.Windows;using System.Windows.Controls;using System.Windows.Media;using System.Windows.Threading;using System.Windows.Automation;using System.Threading;
namespace Miu;
internal sealed class StickerPlayer:Grid {
 readonly StickerEngine e;readonly string id;readonly Image image=new(){Stretch=Stretch.Uniform};readonly TextBlock label=new(){TextAlignment=TextAlignment.Center,VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap};readonly DispatcherTimer tick=new(DispatcherPriority.Background);StickerFrames data;ScrollViewer scroll;Window owner;CancellationTokenSource loading;int current;internal int Advances{get;private set;} internal bool Running=>tick.IsEnabled||live!=null; internal bool Realtime=>live!=null;internal bool HasFrame=>image.Source!=null;
 public StickerPlayer(StickerEngine engine,string asset,double size){e=engine;id=asset;Width=Height=size;RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);Margin=new Thickness(1);Children.Add(label);Children.Add(image);label.SetResourceReference(TextBlock.ForegroundProperty,"secondary");label.Text=Words.T("载入表情…");AutomationProperties.SetName(this,"动态表情");Loaded+=(_,_)=>{for(DependencyObject p=VisualTreeHelper.GetParent(this);p!=null;p=VisualTreeHelper.GetParent(p))if(p is ScrollViewer sv&&sv.CanContentScroll==false&&sv.ComputedVerticalScrollBarVisibility!=Visibility.Collapsed){scroll=sv;break;}if(scroll!=null)scroll.ScrollChanged+=Scrolled;owner=Window.GetWindow(this);if(owner!=null)owner.StateChanged+=Changed;Sync();};Unloaded+=(_,_)=>{if(scroll!=null)scroll.ScrollChanged-=Scrolled;scroll=null;if(owner!=null)owner.StateChanged-=Changed;owner=null;Stop();data=null;image.Source=null;};IsVisibleChanged+=(_,_)=>Sync();tick.Tick+=(_,_)=>{if(!OnScreen()){Stop();return;}current=(current+1)%data.Images.Count;image.Source=data.Images[current];Advances++;tick.Interval=TimeSpan.FromMilliseconds(data.Delays[current]);};}
 void Changed(object o,EventArgs a)=>Sync();void Scrolled(object o,ScrollChangedEventArgs a)=>Sync();bool OnScreen(){if(!IsVisible||!IsLoaded||owner?.WindowState==WindowState.Minimized)return false;if(scroll==null)return true;try{var rect=TransformToAncestor(scroll).TransformBounds(new Rect(RenderSize));return rect.IntersectsWith(new Rect(scroll.RenderSize));}catch(InvalidOperationException){return false;}}
 // Repeated copies of the same MIU share a GPU frame. Hidden messages release the
 // context. Very dense sticker pages can use the matching packaged clips instead.
 sealed class Clip {
    internal readonly RealtimePet Renderer=new();
    internal int Users;
    internal double Last=-1;
    internal int Size;
 }
 static readonly System.Collections.Generic.Dictionary<string,Clip> visible=new();
 Clip live;
 string mood;
 bool fallback;
 bool StartLive(StickerAsset asset){
    if(fallback||!asset.Builtin||!e.Realtime||!SystemParameters.ClientAreaAnimation)return false;
    if(!visible.TryGetValue(id,out var clip)){
        if(visible.Count>=6)return false;
        clip=new Clip();
        if(!clip.Renderer.Ready){clip.Renderer.Dispose();fallback=true;return false;}
        visible.Add(id,clip);
    }
    live=clip;live.Users++;mood=id[4..];
    CompositionTarget.Rendering+=Animate;
    return true;
 }
 void Animate(object sender,EventArgs args){
    var clip=live;
    if(clip==null)return;
    if(!OnScreen()){Stop();return;}
    var now=((RenderingEventArgs)args).RenderingTime.TotalSeconds;
    if(clip.Renderer.Ready&&clip.Last!=now){
        clip.Last=now;
        int pixels=(int)Math.Ceiling(Width*VisualTreeHelper.GetDpi(this).DpiScaleX*1.5);
        clip.Size=Math.Clamp(Math.Max(pixels,clip.Size),256,768);
        clip.Renderer.Sticker(mood,now,clip.Size);
    }
    if(!clip.Renderer.Ready||!SystemParameters.ClientAreaAnimation||!e.Realtime){
        fallback=true;Stop();Sync();return;
    }
    if(clip.Renderer.Frame is { } frame){
        image.Source=frame;label.Visibility=Visibility.Collapsed;Advances++;
    }
 }
 void Stop(){
    if(live!=null){
        CompositionTarget.Rendering-=Animate;
        if(--live.Users==0){visible.Remove(id);live.Renderer.Dispose();}
        live=null;
    }
    tick.Stop();loading?.Cancel();loading=null;}
 async void Sync(){if(!OnScreen()){Stop();return;}if(live!=null)return;if(data==null){if(loading!=null)return;var c=loading=new();try{var a=e.Get(id);if(a==null)throw new System.IO.FileNotFoundException();if(StartLive(a)){ToolTip=a.Name;AutomationProperties.SetName(this,"MIU · "+a.Name);return;}
    var frames=await e.LoadAsync(a,c.Token);if(c.IsCancellationRequested)return;data=frames;current=0;image.Source=data.Images[0];label.Visibility=Visibility.Collapsed;ToolTip=a.Name;AutomationProperties.SetName(this,"表情："+a.Name);}catch(OperationCanceledException){return;}catch(Exception){if(!c.IsCancellationRequested){label.Text="[表情不可用]";label.Visibility=Visibility.Visible;AutomationProperties.SetName(this,label.Text);}return;}finally{if(loading==c)loading=null;c.Dispose();}}if(OnScreen()&&data.Images.Count>1&&!tick.IsEnabled&&SystemParameters.ClientAreaAnimation){tick.Interval=TimeSpan.FromMilliseconds(data.Delays[current]);tick.Start();}}
}
