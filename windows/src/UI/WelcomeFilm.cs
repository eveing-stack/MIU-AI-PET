using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Shell;
using static System.Math;
using static Miu.WelcomeMotion;

namespace Miu;

sealed partial class Desk {
    Image welcomePortrait;
    WelcomeFilm welcome;
    internal void PlayWelcome()=>PlayWelcome(false);
    internal void PlayWelcome(bool first){
        if(welcome!=null||!IsVisible)return;
        if(!e.S.Appearance.Plan.Enabled){
            if(first||welcomePackage082!=null)FirstSteps082();
            else Note(Words.English?"Turn on real-time 3D in Rendering quality to replay the intro.":"请在「渲染与画质」中开启实时 3D 后重播。");
            return;
        }
        dismissOverlay?.Invoke();
        var previous=Keyboard.FocusedElement;
        var film=new WelcomeFilm(this,e,welcomePortrait,dark);
        welcome=film;RevealDesk(0);
        film.Closed+=failed=>{
            glassScene.Children.Remove(film);welcome=null;
            root.IsHitTestVisible=true;RevealDesk(WelcomeMotion.Duration);
            if(previous is UIElement {IsVisible:true} control&&IsVisible)control.Focus();
            if(failed)Note("无法启动 3D 欢迎动画，请检查显卡驱动。");
            if(first||welcomePackage082!=null)FirstSteps082();
        };
        root.IsHitTestVisible=false;glassScene.Children.Add(film);film.Focus();
    }
    internal void RevealDesk(double seconds){
        var visibility=seconds>=25.7?Visibility.Visible:Visibility.Hidden;
        glassScene.Children[0].Visibility=visibility;root.Visibility=visibility;
        root.Opacity=Ease(seconds,26.39,27.26);
        if(welcomePortrait!=null)welcomePortrait.Opacity=seconds<27.155?0:1;
    }
}

sealed class WelcomeFilm:Grid {
    readonly Desk owner;
    readonly Engine engine;
    readonly Image destination;
    readonly Image screen=new(){Stretch=Stretch.Fill};
    FilmTitles titles;
    readonly StackPanel controls=new(){Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Top,
        HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,17,20,0)};
    readonly Button skip=new(),sound=new(),language=new();
    readonly MediaPlayer score=new();
    bool english=Words.English,muted,opened,playing;
    long startAt;
    double controlsUntil=2.55;
    readonly bool dark;
    WelcomeRenderer renderer;
    bool closed,skipping,pausedForDisplay;
    double last,resizeAt,next;
    internal double Elapsed{get;private set;}
    internal bool Direct=>renderer?.Direct==true;
    internal int Frames{get;private set;}
    internal double AudioTime=>opened?score.Position.TotalSeconds:0;
    internal event Action<bool> Closed;

    internal WelcomeFilm(Desk desk,Engine e,Image portrait,bool isDark){
        owner=desk;engine=e;destination=portrait;dark=isDark;
        Focusable=true;ClipToBounds=true;Background=Brushes.Black;
        KeyboardNavigation.SetTabNavigation(this,KeyboardNavigationMode.Cycle);
        AutomationProperties.SetName(this,Words.T("欢迎使用 MIU"));
        Children.Add(screen);Children.Add(titles=new FilmTitles(desk,english));
        foreach(Button b in new[]{language,sound,skip}){
            b.Style=(Style)desk.FindResource("filmSkip");b.Margin=new Thickness(8,0,0,0);
            if(b!=skip){b.Width=34;b.Padding=new Thickness(0,0,0,1);}
            controls.Children.Add(b);
        }
        sound.FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        sound.FontSize=15;language.FontSize=12;
        muted=e.S.Bool("mute");
        sound.Click+=(_,_)=>{muted=!muted;UpdateLabels();};
        language.Click+=(_,_)=>
        {
            english=!english;UpdateLabels();
            Children.Remove(titles);Children.Insert(1,titles=new FilmTitles(owner,english));
            UpdateLayout();titles.Sample(Elapsed);
        };
        UpdateLabels();
        skip.ToolTip="Esc";skip.Click+=(_,_)=>Skip();
        WindowChrome.SetIsHitTestVisibleInChrome(controls,true);Children.Add(controls);
        MouseMove+=(_,_)=>controlsUntil=Elapsed+2.32;
        PreviewKeyDown+=(_,_)=>controlsUntil=Elapsed+2.32;
        Loaded+=Start;
        Unloaded+=(_,_)=>Stop();
        SizeChanged+=(_,_)=>resizeAt=Elapsed+.138;
    }
    void UpdateLabels(){
        language.Content=english?"中":"EN";
        language.ToolTip=english?"简体中文":"English";
        AutomationProperties.SetName(language,(string)language.ToolTip);
        skip.Content=english?"Skip intro   ›":"跳过动画   ›";
        AutomationProperties.SetName(skip,english?"Skip intro":"跳过动画");
        sound.Content=muted?"\uE74F":"\uE767";
        sound.ToolTip=english?(muted?"Unmute intro":"Mute intro"):(muted?"开启动画声音":"关闭动画声音");
        AutomationProperties.SetName(sound,(string)sound.ToolTip);
        score.IsMuted=muted;
    }
    async void Start(object sender,RoutedEventArgs args){
        Loaded-=Start;
        startAt=Environment.TickCount64;
        score.MediaOpened+=(_,_)=>{if(!closed)opened=true;};
        score.MediaFailed+=(_,_)=>{opened=false;sound.Visibility=Visibility.Collapsed;};
        try{score.Open(new Uri(System.IO.Path.Combine(U.App,"assets","welcome.wav")));}
        catch(Exception){sound.Visibility=Visibility.Collapsed;}
        try{
            var library=engine.S.Appearance;
            var ready=await Task.Run(()=>WelcomeRenderer.Prepare(library));
            if(closed){ready?.Dispose();return;}
            if(ready==null){Stop(true);return;}
            renderer=ready;renderer.Attach(owner);
            owner.StateChanged+=State;
            State(null,null);
        }catch(Exception){Stop(true);}
    }
    void State(object sender,EventArgs args){
        CompositionTarget.Rendering-=Render;last=next=0;
        if(closed||skipping)return;
        if(owner.WindowState==WindowState.Minimized){
            if(playing)score.Pause();
            return;
        }
        if(playing&&!pausedForDisplay)score.Play();
        CompositionTarget.Rendering+=Render;
    }
    void Render(object sender,EventArgs args){
        if(closed||skipping||ActualWidth<64||ActualHeight<64)return;
        if(DisplayPower.Paused){
            if(!pausedForDisplay&&playing)score.Pause();
            pausedForDisplay=true;last=next=0;return;
        }
        if(pausedForDisplay){pausedForDisplay=false;if(playing)score.Play();}
        if(!opened&&sound.IsVisible&&Environment.TickCount64-startAt<650)return;
        // Composition time stalls under occlusion. Keep the 28 s choreography on the active clock.
        double now=(double)System.Diagnostics.Stopwatch.GetTimestamp()/System.Diagnostics.Stopwatch.Frequency;
        if(last==now||now+.0005<next)return;
        int limit=engine.S.Appearance.MaximumHz;
        if(limit>0)next=next==0||now-next>1d/limit?now+1d/limit:next+1d/limit;
        if(last!=0){
            double dt=Max(0,now-last);
            Elapsed+=dt;
            // Smooth out media-clock granularity while holding the choreography to the soundtrack.
            if(playing&&opened&&Frames%6==0){
                double error=AudioTime-Elapsed;
                if(Abs(error)>.034&&Abs(error)<.55)Elapsed+=Clamp(error*.28,-dt*.26,.013);
            }
        }
        last=now;
        if(Elapsed>=WelcomeMotion.Duration){Stop();return;}
        try{
            Draw(Elapsed);
            if(!playing&&opened&&Frames>0){
                if(Elapsed>.05)score.Position=TimeSpan.FromSeconds(Elapsed);
                score.Volume=1;score.Play();playing=true;
            }
        }catch(Exception){Stop(true);}
    }
    void Draw(double seconds){
        if(screen.Source==null||resizeAt>0&&seconds>=resizeAt){
            var dpi=VisualTreeHelper.GetDpi(this);
            double factor=Min(dpi.DpiScaleX,8192/Max(ActualWidth,ActualHeight));
            int w=(int)Round(ActualWidth*factor),h=(int)Round(ActualHeight*factor);
            if(w!=renderer.Width||h!=renderer.Height){
                renderer.Resize(w,h);screen.Source=renderer.Source;
            }
            resizeAt=0;
        }
        if(seconds>=25.7)owner.RevealDesk(seconds);
        double x=0,y=0,size=0;
        if(seconds>26&&destination?.IsVisible==true&&destination.IsDescendantOf(owner)){
            var p=destination.TranslatePoint(new Point(destination.ActualWidth/2,destination.ActualHeight/2),this);
            x=(2*p.X-ActualWidth)/ActualHeight;y=1-2*p.Y/ActualHeight;
            size=Min(destination.ActualWidth,destination.ActualHeight)/ActualHeight;
        }
        if(!renderer.Draw(seconds,dark,x,y,size,engine.Pet?.MotionSource))return;
        if(Frames++==0)Background=Brushes.Transparent;
        titles.Sample(seconds);
        double show=(controls.IsMouseOver||controls.IsKeyboardFocusWithin?1:1-Ease(seconds,controlsUntil-.44,controlsUntil))
            *(1-Ease(seconds,25.71,26.29));
        controls.Opacity=Min(show,controls.Opacity+.17);
    }
    internal void Skip(){
        if(skipping||closed)return;
        if(!BubbleMotion.Enabled||Frames==0){Stop();return;}
        skipping=true;owner.RevealDesk(WelcomeMotion.Duration);
        CompositionTarget.Rendering-=Render;
        var fade=new DoubleAnimation(1,0,TimeSpan.FromMilliseconds(230)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}};
        if(playing)fade.CurrentTimeInvalidated+=(_,_)=>{if(!closed)score.Volume=Opacity;};
        fade.Completed+=(_,_)=>Stop();
        BeginAnimation(OpacityProperty,fade);
    }
    internal void Stop(bool failed=false){
        if(closed)return;
        closed=true;CompositionTarget.Rendering-=Render;owner.StateChanged-=State;
        score.Close();opened=playing=false;
        screen.Source=null;
        renderer?.Dispose();renderer=null;
        Closed?.Invoke(failed);
    }
}

// Fixed text origins prevent previously typed letters moving as the glass expands.
sealed class FilmBubble:Canvas {
    readonly Border shell,caret;
    readonly TextBlock text;
    readonly StackPanel thinking;
    readonly Ellipse[] dots=new Ellipse[4];
    readonly string line;
    readonly double[] times,widths;
    readonly bool mine;
    readonly TranslateTransform cursor=new();
    readonly RadialGradientBrush catchLight;
    int shown=-1;
    internal FilmBubble(bool outgoing,bool english){
        mine=outgoing;Height=78;
        line=mine?(english?"I’d love to see a meteor shower.":"想看一场流星雨。"):(english?"Okay. Make a wish.":"好呀，记得许愿。");
        var font=new FontFamily("Segoe UI Variable Text, Noto Sans SC, Microsoft YaHei UI");
        var ink=Material.B(mine?"#FBFDFF":"#10274B");
        double size=english?25:28;
        var type=new Typeface(font,FontStyles.Normal,FontWeights.Medium,FontStretches.Normal);
        widths=new double[line.Length+1];times=new double[line.Length];
        double[] taps=mine?[9.573,9.667,9.751,9.867,9.981,10.078,10.174,10.276]:
            [12.467,12.558,12.683,12.884,12.989,13.095,13.195,13.311];
        for(int i=0;i<line.Length;i++){
            var prefix=new FormattedText(line[..(i+1)],System.Globalization.CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,type,size,ink,1);
            widths[i+1]=prefix.WidthIncludingTrailingWhitespace;
            times[i]=!english?taps[i]:mine?9.573+1.09*i/(line.Length-1):
                i<6?12.467+.231*i/5:12.884+.511*(i-6)/(line.Length-7);
        }
        Width=widths[^1]+(english?60:48);
        var rim=new LinearGradientBrush{StartPoint=new Point(.16,0),EndPoint=new Point(.67,1)};
        rim.GradientStops.Add(new GradientStop(Material.C("#E2E9FAFF"),0));
        rim.GradientStops.Add(new GradientStop(Material.C("#6381B8FA"),.32));
        rim.GradientStops.Add(new GradientStop(Material.C("#21779BE2"),.67));
        rim.GradientStops.Add(new GradientStop(Material.C("#A6D0EEFF"),1));
        var glass=new LinearGradientBrush{StartPoint=new Point(.07,0),EndPoint=new Point(.69,1)};
        string[] colors=mine?["#F35385DE","#EB3566CD","#ED3157B2","#E126418D"]:
            ["#FFFFFFFF","#FAF4FAFF","#F3E4F2FF","#F0BEDFFF"];
        double[] stops=[0,.22,.62,1];
        for(int j=0;j<4;j++)glass.GradientStops.Add(new GradientStop(Material.C(colors[j]),stops[j]));
        var corners=mine?new CornerRadius(30,30,9,30):new CornerRadius(30,30,30,9);
        shell=new Border{Height=Height,Background=glass,BorderBrush=rim,BorderThickness=new Thickness(1.15),
            CornerRadius=corners,Effect=new DropShadowEffect{BlurRadius=31,ShadowDepth=6.2,Direction=270,
                Opacity=.172,Color=Material.C("#234781")}};
        var sheen=new RadialGradientBrush(Material.C(mine?"#409BEAFF":"#DDFFFFFF"),Colors.Transparent){
            Center=new Point(.24,-.17),GradientOrigin=new Point(.24,-.17),RadiusX=.83,RadiusY=.91};
        catchLight=new RadialGradientBrush(Material.C(mine?"#558EE9FF":"#AAFFFFFF"),Colors.Transparent){
            Center=new Point(.8,1.12),GradientOrigin=new Point(.8,1.12),RadiusX=.57,RadiusY=.53};
        var edge=new LinearGradientBrush(Material.C("#81FFFFFF"),Colors.Transparent,90){EndPoint=new Point(0,.32)};
        shell.Child=new Border{Background=sheen,CornerRadius=corners,BorderBrush=edge,BorderThickness=new Thickness(0,1.35,0,0),
            Child=new Border{CornerRadius=corners,Background=catchLight}};
        Children.Add(shell);
        text=new TextBlock{FontFamily=font,FontSize=size,FontWeight=FontWeights.Medium,Foreground=ink,Text=line};
        text.Measure(new Size(1000,100));SetLeft(text,27);SetTop(text,(Height-text.DesiredSize.Height)*.5-1.2);
        Children.Add(text);
        caret=new Border{Width=2.4,Height=28,CornerRadius=new CornerRadius(2),
            Background=Material.B(mine?"#A6EDFF":"#3386EC"),RenderTransform=cursor};
        SetTop(caret,24.5);Children.Add(caret);
        if(mine)return;
        thinking=new StackPanel{Orientation=Orientation.Horizontal};
        thinking.Children.Add(new TextBlock{Text="Thinking",FontSize=23,FontFamily=font,Foreground=ink,FontWeight=FontWeights.SemiBold});
        for(int i=0;i<4;i++){
            dots[i]=new Ellipse{Width=4.5,Height=4.5,Margin=new Thickness(i==0?10:5,3,0,0),Fill=Material.B("#236BD2")};
            thinking.Children.Add(dots[i]);
        }
        thinking.Measure(new Size(1000,100));SetLeft(thinking,26);
        SetTop(thinking,(Height-thinking.DesiredSize.Height)*.5-1);Children.Add(thinking);
    }
    internal void Sample(double t){
        int count=0;
        double extent=0,at=0;
        for(int i=0;i<line.Length;i++){
            if(t>=times[i])count=i+1;
            double advance=widths[i+1]-widths[i];
            extent+=advance*WelcomeMotion.Ease(t,times[i]-.151,times[i]+.047);
            at+=advance*WelcomeMotion.Ease(t,times[i]-(line.Length>10?.029:.063),times[i]);
        }
        if(shown!=count){text.Text=line[..count];shown=count;}
        double w=Max(80,extent+Width-widths[^1]);
        if(!mine){
            double blend=WelcomeMotion.Ease(t,12.076,12.426);
            w+=(thinking.DesiredSize.Width+52-w)*(1-blend);
            thinking.Opacity=1-WelcomeMotion.Ease(t,11.966,12.218);
            double beat=Max(0,t-10.717)%1.063;
            for(int i=0;i<4;i++){
                double pulse=WelcomeMotion.Ease(beat,.031+i*.174,.19+i*.174);
                dots[i].Opacity=pulse*(1-WelcomeMotion.Ease(beat,.89,1.08));
            }
        }
        shell.Width=w;
        catchLight.Center=catchLight.GradientOrigin=new Point(.64+.22*Sin(2.07*t),1.12);
        cursor.X=32+at;
        caret.Opacity=WelcomeMotion.Ease(t,times[0]-.18,times[0])*(1-WelcomeMotion.Ease(t,times[^1]+.115,times[^1]+.36));
    }
}

sealed class FilmTitles:Canvas {
    readonly FrameworkElement companion,goodbye,credit,version;
    readonly Path make,wish;
    readonly FilmBubble question,answer;
    internal FilmTitles(Desk desk,bool english){
        IsHitTestVisible=false;UseLayoutRounding=false;SnapsToDevicePixels=false;
        TextOptions.SetTextFormattingMode(this,TextFormattingMode.Ideal);
        TextOptions.SetTextRenderingMode(this,TextRenderingMode.Grayscale);
        FrameworkElement Title(string cn,string en,bool main){
            var row=new StackPanel{Orientation=Orientation.Horizontal};
            var family=new FontFamily("Segoe UI Variable Display, Noto Sans SC, Microsoft YaHei UI");
            var color=Material.B(main?"#1D3452":"#294166");
            AutomationProperties.SetName(row,english?en:cn);
            if(main&&!english){
                // Custom monoline lettering for the six characters of 很高兴认识你.
                string[] strokes=[
                    "M28 9 Q22 20 10 28 M31 31 Q22 47 7 57 M20 47 V91 M43 51 H82 Q85 51 85 48 V16 Q85 13 82 13 H46 Q43 13 43 16 V86 Q43 89 46 88 L64 81 M43 32 H85 M62 52 Q68 76 92 89 M88 59 Q80 67 73 70",
                    "M48 7 L51 12 M9 20 H91 M31 30 H69 Q72 30 72 33 V41 Q72 44 69 44 H31 Q28 44 28 41 V33 Q28 30 31 30 Z M13 90 V58 Q13 54 17 54 H83 Q87 54 87 58 V84 Q87 90 81 90 H74 M36 65 H64 Q67 65 67 68 V78 Q67 81 64 81 H36 Q33 81 33 78 V68 Q33 65 36 65 Z",
                    "M17 16 Q24 25 29 39 M43 11 Q49 22 52 35 M82 12 Q75 30 65 43 M8 52 H92 M37 65 Q27 80 11 89 M63 65 Q78 76 88 89",
                    "M16 11 Q25 18 31 26 M8 41 H23 Q26 41 26 44 V82 Q26 85 29 83 L42 72 M64 11 C64 48 59 71 36 90 M63.5 27 Q69 70 93 89",
                    "M15 11 Q25 18 30 26 M8 41 H23 Q26 41 26 44 V82 Q26 85 29 83 L39 73 M48 15 H82 Q86 15 86 19 V49 Q86 53 82 53 H48 Q44 53 44 49 V19 Q44 15 48 15 Z M55 65 Q49 80 37 90 M74 65 Q84 75 92 89",
                    "M33 10 Q24 33 7 51 M21.5 34 V91 M53 9 Q47 27 35 40 M47 24 H88 Q91 24 90 27 L83 41 M63 37 V84 Q63 90 57 90 H49 M46 53 Q42 67 32 79 M79 53 Q87 65 92 78"];
                foreach(string data in strokes)row.Children.Add(new Path{
                    Data=Geometry.Parse(data),Width=100,Height=100,Margin=new Thickness(3.16,0,3.16,0),
                    Stroke=color,StrokeThickness=5.65,StrokeLineJoin=PenLineJoin.Round,
                    StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,
                    LayoutTransform=new ScaleTransform(.422,.422),RenderTransform=new TranslateTransform()});
                return row;
            }
            double tracking=english?0:1.18;
            var words=english?en.Split(' '):cn.Select(c=>c.ToString()).ToArray();
            for(int i=0;i<words.Length;i++){
                row.Children.Add(new TextBlock{Text=words[i]+(english&&i<words.Length-1?" ":""),
                    FontSize=main?42:22,FontFamily=family,Foreground=color,Margin=new Thickness(tracking,0,tracking,0),
                    FontWeight=main?FontWeights.Normal:FontWeights.Medium,RenderTransform=new TranslateTransform()});
            }
            return row;
        }
        Path Caption(string name){
            var outline=(Geometry)desk.FindResource(name);
            var fill=new LinearGradientBrush(Material.C("#203D64"),Material.C("#456C97"),22);
            fill.GradientStops.Add(new GradientStop(Material.C("#769EC7"),.48));
            return new Path{Data=outline,Stretch=Stretch.Fill,Fill=fill,Width=outline.Bounds.Width,Height=outline.Bounds.Height};
        }
        make=Caption("filmMake");wish=Caption("filmWish");
        TextBlock Footer(string text)=>new(){Text=text,
            FontFamily=new FontFamily("Segoe UI Variable Text, Segoe UI"),FontSize=16.5,
            FontWeight=FontWeights.Medium,Foreground=Material.B("#233953")};
        credit=Footer("Copyright©EVEING 2026");
        version=Footer("MIU AI PET V"+Program.Version);
        companion=Title("你的 AI 桌面伙伴","Your AI desktop companion",false);
        goodbye=Title("很高兴认识你","Nice to meet you",true);
        question=new FilmBubble(true,english);answer=new FilmBubble(false,english);
        foreach(var item in new FrameworkElement[]{companion,question,answer,make,wish,goodbye,credit,version}){
            item.Opacity=0;item.RenderTransform=new MatrixTransform();Children.Add(item);
        }
    }
    internal void Sample(double t){
        double w=ActualWidth,h=ActualHeight;
        bool narrow=w/h<1.31;
        double unit=Min(w/1230,h/774);
        void Place(FrameworkElement el,double cx,double cy,double start,double end,double ax){
            bool bubble=el is FilmBubble;
            double enter=Ease(t,start,start+(bubble?.245:.442)),exit=Ease(t,end,end+.368);
            el.Opacity=enter*(1-exit);
            if(el.Opacity==0)return;
            double u=Max(0,t-start);
            double spring=bubble?.041*Sin(17*(u-.188))*Exp(-7*Max(0,u-.188)):0;
            double s=unit*(1-(bubble?.118:.014)*(1-enter)+spring-.029*exit);
            double x=cx-ax*el.ActualWidth*s,y=cy-el.ActualHeight*.5*s+unit*(20*(1-enter)-13*exit-64*spring);
            ((MatrixTransform)el.RenderTransform).Matrix=new Matrix(s,0,0,s,x,y);
            if(el is FilmBubble panel)panel.Sample(t);
            if(el is StackPanel row){
                for(int j=0;j<row.Children.Count;j++){
                    double offset=.048*j;
                    var letter=row.Children[j];
                    letter.Opacity=Ease(u,offset,offset+.414);
                    ((TranslateTransform)letter.RenderTransform).Y=17*(1-letter.Opacity);
                }
            }
        }
        Place(companion,w*.5,h*(.5+.283*Min(1,w/h/1.49)),3.773,5.984,.5);
        double cx=narrow?w*.5:w*.732,cy=narrow?h*.798:h*.472;
        Place(question,cx+212*unit,cy-57*unit,9.204,13.889,1);
        Place(answer,cx-207*unit,cy+56*unit,10.482,14.314,0);
        Place(goodbye,w*.5,h*.795,22.73,25.567,.5);
        double inset=42*unit,baseline=h-39*unit;
        Place(credit,inset,baseline,23.13,25.52,0);
        Place(version,w-inset,baseline,23.13,25.52,1);
        credit.Opacity*=.70;version.Opacity*=.70;
        double cap=Min(h/1064,w/(narrow?1470:2048));
        void Lettering(Path shape,int side,double start){
            double enter=Ease(t,start,start+.82),exit=Ease(t,25.36,25.942);
            shape.Opacity=enter*(1-exit);
            if(shape.Opacity==0)return;
            double gap=narrow?35*cap:h*.262+cap*85;
            double edge=w*.5+side*(gap+cap*(48*(1-enter)-31*exit));
            edge+=(make.Width-wish.Width)*cap*(narrow?.5:.355);
            var fill=(LinearGradientBrush)shape.Fill;
            fill.GradientStops[2].Offset=.16+.68*Ease(t,start+.09,start+2.38);
            double left=side<0?edge-cap*shape.Width:edge;
            double top=h*(narrow?.127:.413)-cap*shape.Height*.5+cap*(11*(1-enter)-12*exit);
            ((MatrixTransform)shape.RenderTransform).Matrix=new Matrix(cap,0,0,cap,left,top);
        }
        Lettering(make,-1,22.51);
        Lettering(wish,1,22.635);
    }
}
