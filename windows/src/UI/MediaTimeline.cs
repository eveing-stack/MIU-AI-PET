using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static Miu.WorkView;

namespace Miu;

// Both tracks, the ruler and the edit handles share one time-to-pixel transform.
// Retain Slider's keyboard/UI Automation range. Only the overlays change on playback.
internal sealed class MediaTimeline : Slider
{
    const double Header=31, LeftPad=72, RightPad=16;
    enum Drag { None, Scrub, Pending, Range, Start, End }
    Drag drag;
    double origin,anchor,grabOffset,hover=-1;
    double Span=>Math.Max(1,ActualWidth-LeftPad-RightPad);
    double Bottom=>ActualHeight-6;
    double X(double seconds)=>LeftPad+Span*seconds/Maximum;
    double At(double x)=>Math.Clamp((x-LeftPad)/Span,0,1)*Maximum;
    DrawingGroup tracks;
    ImageSource[] pictures;
    float[] peaks,rms;
    string videoNote,audioNote;
    bool video,audio;
    internal double In {get;private set;}
    internal double Out {get;private set;}=1;
    internal event Action ScrubStarted;
    internal event Action<double,double> Edited;
    internal MediaTimeline(){
        Minimum=0;Maximum=1;Height=151;Focusable=true;OverridesDefaultStyle=true;Template=null;
        SetResourceReference(ForegroundProperty,"ink");
        SetResourceReference(FocusVisualStyleProperty,"keyFocus");
        AutomationProperties.SetName(this,L("媒体时间线，播放位置（秒）","Timeline, position in seconds"));
        AutomationProperties.SetHelpText(this,L("拖动轨道选择区间，拖动上方刻度定位，左右键微调。","Drag a track to select. Drag the ruler to seek. Use arrow keys to step."));
        SizeChanged+=(_,_)=>Redraw();
        IsEnabledChanged+=(_,_)=>{if(!IsEnabled)Finish();InvalidateVisual();};
    }

    internal void Reset(MediaInfo326 info){
        Finish();hover=-1;Maximum=info.DurationSeconds;
        video=info.HasVideo;audio=info.HasAudio;
        double rate=info.Tracks.FirstOrDefault(t=>t.Type=="video")?.FrameRate??0;
        SmallChange=Math.Min(Maximum,rate>0?1/rate:.01);
        LargeChange=Math.Min(Maximum,1);
        Height=video?audio?151:121:244;
        pictures=null;peaks=rms=null;
        videoNote=L("正在读取画面…","Loading frames…");
        audioNote=L("正在读取音频…","Reading audio…");
        Select(0,Maximum);Redraw();
    }
    internal void SetImages(ImageSource[] data){
        pictures=data;videoNote=L("画面预览不可用","Filmstrip unavailable");Redraw();
    }
    internal void SetAudio((float[] Peaks,float[] Rms)? data,string note=""){
        peaks=data?.Peaks;rms=data?.Rms;audioNote=note;Redraw();
    }
    internal void Select(double start,double end){
        In=start;Out=end;InvalidateVisual();
    }
    void Change(double start,double end){
        if(start>=end||(start==In&&end==Out))return;
        Select(start,end);Edited?.Invoke(In,Out);
    }
    Drag Hit(Point p){
        if(p.Y<Header)return Drag.Scrub;
        double l=Math.Abs(p.X-X(In)+4),r=Math.Abs(p.X-X(Out)-4);
        if(Math.Min(l,r)<=10)return l<=r?Drag.Start:Drag.End;
        return Drag.Pending;
    }
    void Begin(Point p){
        if(!IsEnabled||p.X<LeftPad-14)return;
        Focus();if(!CaptureMouse())return;
        ScrubStarted?.Invoke();
        origin=p.X;anchor=At(origin);drag=Hit(p);
        grabOffset=drag==Drag.Start?origin-X(In):drag==Drag.End?origin-X(Out):0;
        Value=drag==Drag.Start?In:drag==Drag.End?Out:anchor;
        InvalidateVisual();
    }
    void MovePointer(Point p){
        hover=p.X>=LeftPad&&p.X<=LeftPad+Span?p.X:-1;
        if(drag==Drag.Pending&&Math.Abs(p.X-origin)>=SystemParameters.MinimumHorizontalDragDistance)drag=Drag.Range;
        double t=At(p.X-grabOffset);
        switch(drag){
            case Drag.Start: t=Math.Max(0,Math.Min(Out-SmallChange,t));Change(t,Out);break;
            case Drag.End: t=Math.Min(Maximum,Math.Max(In+SmallChange,t));Change(In,t);break;
            case Drag.Range: Change(Math.Min(anchor,t),Math.Max(anchor,t));break;
        }
        if(drag!=Drag.None)Value=t;
        Cursor=(drag==Drag.None?Hit(p):drag) switch{
            Drag.Start or Drag.End=>Cursors.SizeWE,Drag.Scrub=>Cursors.Hand,_=>hover<0?Cursors.Arrow:Cursors.Cross};
        InvalidateVisual();
    }
    void Finish(){
        drag=Drag.None;
        if(IsMouseCaptured)ReleaseMouseCapture();
        InvalidateVisual();
    }
    protected override void OnPreviewMouseLeftButtonDown(MouseButtonEventArgs e){e.Handled=true;Begin(e.GetPosition(this));}
    protected override void OnMouseMove(MouseEventArgs e){MovePointer(e.GetPosition(this));e.Handled=true;}
    protected override void OnPreviewMouseLeftButtonUp(MouseButtonEventArgs e){
        if(drag!=Drag.None){if(drag!=Drag.Pending||Math.Abs(e.GetPosition(this).X-origin)>=SystemParameters.MinimumHorizontalDragDistance)MovePointer(e.GetPosition(this));Finish();}
        e.Handled=true;
    }
    protected override void OnLostMouseCapture(MouseEventArgs e){base.OnLostMouseCapture(e);drag=Drag.None;InvalidateVisual();}
    protected override void OnMouseLeave(MouseEventArgs e){base.OnMouseLeave(e);hover=-1;InvalidateVisual();}
    protected override void OnValueChanged(double oldValue,double newValue){base.OnValueChanged(oldValue,newValue);InvalidateVisual();}

    void Redraw(){tracks=null;InvalidateVisual();}
    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e){
        base.OnPropertyChanged(e);if(e.Property==ForegroundProperty)Redraw();
    }
    Brush Ink(string resource)=>TryFindResource(resource) as Brush??Foreground;
    static readonly Typeface Mono=new("Cascadia Mono, Consolas");
    static readonly Typeface Symbol=new("Segoe Fluent Icons, Segoe MDL2 Assets");
    FormattedText Label(string text,Brush color,double size=11,Typeface face=null)=>
        new(text,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,face??Mono,size,color,VisualTreeHelper.GetDpi(this).PixelsPerDip);
    static string Tick(double t,double step){
        string s=Video326.Stamp(t);
        if(s.StartsWith("00:"))s=s[3..];
        return step>=1?s[..^4]:s[..^1];
    }
    static double Interval(double seconds){
        double unit=Math.Pow(10,Math.Floor(Math.Log10(seconds)));
        double v=seconds/unit;
        return unit*(v<=1?1:v<=2?2:v<=5?5:10);
    }

    DrawingGroup DrawTracks(){
        var group=new DrawingGroup();
        using(var dc=group.Open()){
            var subtle=Ink("secondary");var hint=Ink("muted");var marker=new Pen(Ink("thumb"),1);
            double step=Interval(Maximum*89/Span);
            var endLabel=Label(Tick(Maximum,step),hint);
            double endLeft=LeftPad+Span-endLabel.Width;
            for(int i=0;i*step/5<=Maximum+step*1e-6;i++){
                double t=i*step/5,x=X(t);
                dc.DrawLine(marker,new Point(x,Header-(i%5==0?8:4)),new Point(x,Header-2));
                if(i%5!=0)continue;
                var text=Label(Tick(t,step),hint);
                if(i==0||x+text.Width/2<endLeft-10)dc.DrawText(text,new Point(x-(i==0?0:text.Width/2),3));
            }
            dc.DrawText(endLabel,new Point(endLeft,3));
            void Lane(double y,double height,string glyph,string name,string note){
                var rect=new Rect(LeftPad,y,Span,height);
                var zone=new RectangleGeometry(rect,6,6);
                var face=new Typeface(FontFamily,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal);
                var icon=Label(glyph,subtle,17,Symbol);var caption=Label(name,subtle,11,face);
                dc.DrawText(icon,new Point((LeftPad-icon.Width)/2-2,y+height/2-18));
                dc.DrawText(caption,new Point((LeftPad-caption.Width)/2-2,y+height/2+2));
                dc.DrawGeometry(Ink("tint"),null,zone);dc.PushClip(zone);
                if(!string.IsNullOrEmpty(note)){
                    var msg=Label(note,subtle,12,face);
                    dc.DrawText(msg,new Point(LeftPad+(Span-msg.Width)/2,y+(height-msg.Height)/2));
                }
            }
            double split=video&&audio?Header+61:video?Bottom:Header;
            if(video){
                double height=split-Header-(audio?3:0);
                Lane(Header,height,"\uE714",L("画面","Video"),pictures==null?videoNote:null);
                if(pictures!=null){
                    double width=Span/pictures.Length;
                    for(int i=0;i<pictures.Length;i++){
                        if(pictures[i]==null)continue;
                        var tile=new ImageBrush(pictures[i]){Stretch=Stretch.UniformToFill};
                        dc.DrawRectangle(tile,null,new Rect(LeftPad+i*width,Header,Math.Max(0,width-.45),height));
                    }
                }
                dc.Pop();
            }
            if(audio){
                double height=Bottom-split;
                Lane(split,height,"\uE9D9",L("声音","Audio"),peaks==null?audioNote:null);
                if(peaks!=null){
                    double mid=split+height/2;
                    int count=Math.Clamp((int)Math.Ceiling(Span*VisualTreeHelper.GetDpi(this).DpiScaleX),1,peaks.Length);
                    double gain=(height/2-4)/Math.Max(.16,peaks.Max());
                    void Envelope(float[] bins,double opacity){
                        var path=new StreamGeometry();
                        using(var lines=path.Open()){
                            lines.BeginFigure(new Point(LeftPad,mid),true,true);
                            for(int side=-1;side<=1;side+=2){
                                for(int j=0;j<count;j++){
                                    int i=side<0?j:count-1-j;
                                    int end=(i+1)*bins.Length/count;
                                    float peak=0;
                                    for(int k=i*bins.Length/count;k<end;k++)peak=Math.Max(peak,bins[k]);
                                    double h=Math.Max(.5,gain*peak);
                                    lines.LineTo(new Point(LeftPad+Span*i/Math.Max(1,count-1),mid+side*h),true,false);
                                }
                            }
                        }
                        path.Freeze();dc.PushOpacity(opacity);dc.DrawGeometry(Ink("brand"),null,path);dc.Pop();
                    }
                    Envelope(peaks,.47);Envelope(rms,.92);
                }
                dc.Pop();
            }
        }
        return group;
    }

    static readonly Brush Wash=Material.B("#88101B36"), Head=Material.B("#FA485B");
    static readonly Pen HeadEdge=new(Head,1.65);
    protected override void OnRender(DrawingContext dc){
        if(ActualWidth<LeftPad+RightPad+1||ActualHeight<Header+10||(!video&&!audio))return;
        dc.DrawRectangle(Brushes.Transparent,null,new Rect(RenderSize));
        dc.DrawDrawing(tracks??=DrawTracks());
        double a=X(In),b=X(Out),y=Header,h=Bottom-y;
        dc.PushClip(new RectangleGeometry(new Rect(LeftPad,y,Span,h),6,6));
        if(a>LeftPad)dc.DrawRectangle(Wash,null,new Rect(LeftPad,y,a-LeftPad,h));
        if(b<LeftPad+Span)dc.DrawRectangle(Wash,null,new Rect(b,y,LeftPad+Span-b,h));
        dc.Pop();
        Brush accent=Ink("brand");
        dc.DrawRectangle(null,new Pen(accent,1.5),new Rect(a,y-.75,b-a,h+1.5));
        void Handle(double x,bool hot){
            dc.DrawRoundedRectangle(accent,null,new Rect(x-5.5,y-1.5,11,h+3),3.5,3.5);
            double grip=hot?13:9;
            dc.DrawLine(new Pen(Ink("onBrand"),1.7),new Point(x,y+h/2-grip),new Point(x,y+h/2+grip));
        }
        Handle(a-4,drag==Drag.Start);Handle(b+4,drag==Drag.End);
        double x=X(Value);
        if(hover>=0&&drag==Drag.None&&Math.Abs(hover-x)>3){
            dc.DrawLine(new Pen(Ink("secondary"),1),new Point(hover,Header-5),new Point(hover,Bottom));
            string t=Video326.Stamp(At(hover));if(t.StartsWith("00:"))t=t[3..];
            var stamp=Label(t,Ink("ink"));
            double start=Math.Clamp(hover-stamp.Width/2,6,Math.Max(6,ActualWidth-stamp.Width-6));
            dc.DrawRoundedRectangle(Ink("menu"),null,new Rect(start-5,0,stamp.Width+10,21),5,5);
            dc.DrawText(stamp,new Point(start,3));
        }
        dc.DrawLine(new Pen(Brushes.White,3),new Point(x,Header-3),new Point(x,Bottom+3));
        dc.DrawLine(HeadEdge,new Point(x,Header-3),new Point(x,Bottom+3));
        dc.DrawRoundedRectangle(Head,null,new Rect(x-5.5,Header-11,11,9),2,2);
        dc.PushTransform(new RotateTransform(45,x,Header-3));
        dc.DrawRectangle(Head,null,new Rect(x-3.8,Header-6.8,7.6,7.6));dc.Pop();
    }
}