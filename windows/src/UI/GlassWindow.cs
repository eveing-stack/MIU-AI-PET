using System;
using System.Windows;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;

namespace Miu;

sealed partial class Desk {
    Button minimizeButton,maximizeButton,hideButton,pageMenu;

    internal static void StickerWindow(Window win,UIElement content){
        bool sizable=win.ResizeMode==ResizeMode.CanResize;
        win.WindowStyle=WindowStyle.None;
        win.UseLayoutRounding=true;win.SnapsToDevicePixels=true;
        TextOptions.SetTextFormattingMode(win,TextFormattingMode.Display);
        win.SetResourceReference(BackgroundProperty,"menu");
        win.SetResourceReference(ForegroundProperty,"ink");
        WindowChrome.SetWindowChrome(win,new WindowChrome{
            CaptionHeight=46,UseAeroCaptionButtons=false,CornerRadius=new CornerRadius(0),
            GlassFrameThickness=new Thickness(0),ResizeBorderThickness=sizable?SystemParameters.WindowResizeBorderThickness:new Thickness(0)
        });
        win.SourceInitialized+=(_,_)=>{
            var hwnd=new WindowInteropHelper(win).Handle;int rounded=2,theme=Material.Dark?1:0;
            DwmSetWindowAttribute(hwnd,33,ref rounded,4);DwmSetWindowAttribute(hwnd,20,ref theme,4);
            if(sizable)HwndSource.FromHwnd(hwnd)?.AddHook((IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled)=>{
                if(msg==0x24&&l!=IntPtr.Zero){FitMonitor(h,l);handled=true;}return IntPtr.Zero;
            });
        };
        var frame=new Grid();frame.Children.Add(Material.Art(Material.Dark));
        var pane=new DockPanel();pane.SetResourceReference(Panel.BackgroundProperty,"content");frame.Children.Add(pane);
        var bar=new DockPanel{Margin=new Thickness(19,8,5,4),Height=37};
        DockPanel.SetDock(bar,Dock.Top);pane.Children.Add(bar);
        var actions=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Top};
        WindowChrome.SetIsHitTestVisibleInChrome(actions,true);DockPanel.SetDock(actions,Dock.Right);bar.Children.Add(actions);
        Button ActionButton(string symbol,string name,Action click){
            var icon=new TextBlock{FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),FontSize=12,Text=symbol};
            icon.SetResourceReference(TextBlock.ForegroundProperty,"secondary");
            var b=new Button{Content=icon,MinHeight=32,Height=32,Width=37,Padding=new Thickness(0),Margin=new Thickness(0),ToolTip=Words.T(name)};
            b.SetResourceReference(StyleProperty,"auxBtn");AutomationProperties.SetName(b,Words.T(name));
            b.Click+=(_,_)=>click();actions.Children.Add(b);return b;
        }
        if(sizable){
            ActionButton("\uE921","最小化",()=>SystemCommands.MinimizeWindow(win));
            var zoom=ActionButton("\uE922","最大化",()=>{
                if(win.WindowState==WindowState.Maximized)SystemCommands.RestoreWindow(win);else SystemCommands.MaximizeWindow(win);
            });
            win.StateChanged+=(_,_)=>{
                bool max=win.WindowState==WindowState.Maximized;
                ((TextBlock)zoom.Content).Text=max?"\uE923":"\uE922";
                string name=Words.T(max?"还原窗口":"最大化");zoom.ToolTip=name;AutomationProperties.SetName(zoom,name);
                WindowChrome.GetWindowChrome(win).ResizeBorderThickness=max?new Thickness(0):SystemParameters.WindowResizeBorderThickness;
            };
        }
        ActionButton("\uE8BB","关闭",win.Close).Resources["tapWash"]=Material.B("#31FA5358");
        var title=new TextBlock{Text=win.Title,TextTrimming=TextTrimming.CharacterEllipsis,FontSize=19,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center};
        title.SetResourceReference(TextBlock.ForegroundProperty,"ink");bar.Children.Add(title);
        pane.Children.Add(content);win.Content=frame;
    }

    void WindowActions(DockPanel headerRow){
        WindowStyle=WindowStyle.None;
        WindowChrome.SetWindowChrome(this,new WindowChrome{
            CaptionHeight=52,UseAeroCaptionButtons=false,CornerRadius=new CornerRadius(0),
            GlassFrameThickness=new Thickness(-1),ResizeBorderThickness=SystemParameters.WindowResizeBorderThickness
        });
        // Keep caption controls anchored to the frame, independent of page title height.
        headerRow.MinHeight=36;
        headerRow.Margin=new Thickness(0,0,170,0);
        var actions=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Top,
            HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,8,4,0)};
        WindowChrome.SetIsHitTestVisibleInChrome(actions,true);
        Grid.SetColumn(actions,1);
        root.Children.Add(actions);
        Button ControlButton(string code,Action action){
            var button=Btn("",action);
            button.Style=(Style)FindResource("auxBtn");
            button.Height=button.MinHeight=32;button.Width=40;
            button.Padding=new Thickness(0);button.Margin=new Thickness(0);
            var symbol=Glyph(code,12);
            symbol.SetResourceReference(TextBlock.ForegroundProperty,"secondary");
            symbol.HorizontalAlignment=HorizontalAlignment.Center;
            button.Content=symbol;
            actions.Children.Add(button);
            return button;
        }
        pageMenu=ControlButton("E712",MenuR);
        ((TextBlock)pageMenu.Content).FontSize=16;
        var hair=new Border{Width=1,Height=15,Margin=new Thickness(7,0,7,0)};
        hair.SetResourceReference(Border.BackgroundProperty,"hair");actions.Children.Add(hair);
        minimizeButton=ControlButton("E921",()=>SystemCommands.MinimizeWindow(this));
        maximizeButton=ControlButton("E922",()=>{
            if(WindowState==WindowState.Maximized)SystemCommands.RestoreWindow(this);
            else SystemCommands.MaximizeWindow(this);
        });
        hideButton=ControlButton("E8BB",()=>SystemCommands.CloseWindow(this));
        hideButton.Resources["tapWash"]=Material.B("#31FA5358");
        StateChanged+=(_,_)=>WindowLabels();
        WindowLabels();
    }
    // WindowStyle.None hides the native caption. Keep maximized bounds inside this monitor's taskbar.
    [StructLayout(LayoutKind.Sequential)]
    struct SizeInfo {
        public int reservedX,reservedY,width,height,x,y,minX,minY,maxX,maxY;
    }
    static void FitMonitor(IntPtr hwnd,IntPtr data){
        var screen=System.Windows.Forms.Screen.FromHandle(hwnd);
        var area=screen.WorkingArea;
        var size=Marshal.PtrToStructure<SizeInfo>(data);
        size.x=area.Left-screen.Bounds.Left;size.y=area.Top-screen.Bounds.Top;
        size.width=area.Width;size.height=area.Height;
        Marshal.StructureToPtr(size,data,false);
    }
    void WindowLabels(){
        if(pageMenu==null)return;
        void Name(Button button,string label){
            button.ToolTip=Words.T(label);
            AutomationProperties.SetName(button,Words.T(label));
        }
        bool max=WindowState==WindowState.Maximized;
        WindowChrome.GetWindowChrome(this).ResizeBorderThickness=max?new Thickness(0):SystemParameters.WindowResizeBorderThickness;
        ((TextBlock)maximizeButton.Content).Text=max?"\uE923":"\uE922";
        Name(pageMenu,"页面操作");Name(minimizeButton,"最小化");
        Name(maximizeButton,max?"还原窗口":"最大化");Name(hideButton,"关闭到托盘");
    }
}

// Keep the gradients in the WPF scene. Only transforms and the pointer glow change per frame.
sealed class GlassLight : FrameworkElement {
    readonly TranslateTransform[] centers={new(),new(),new(),new(),new()};
    readonly RadialGradientBrush[] colors;
    Window host;
    Point cursor=new(.5,.5),target=new(.5,.5);
    bool inside;
    double seconds,previous=-1;
    internal bool Running{get;private set;}
    internal double Elapsed=>seconds;
    internal double Glow=>colors[4].Opacity;

    internal GlassLight(bool dark){
        IsHitTestVisible=false;ClipToBounds=true;
        RadialGradientBrush Wash(string hex,byte opacity){
            var c=Material.C(hex);c.A=opacity;
            var fade=c;fade.A=(byte)(opacity*.44);
            var end=c;end.A=0;
            return new RadialGradientBrush(new GradientStopCollection{new(c,0),new(fade,.54),new(end,1)});
        }
        colors=dark?new[]{Wash("#5943B2",127),Wash("#278AC7",134),Wash("#2257BA",115),Wash("#78438E",102),Wash("#64C5FF",106)}
                   :new[]{Wash("#AC96FA",185),Wash("#61DAF8",180),Wash("#79B6FF",152),Wash("#F5AEDE",131),Wash("#79CDFF",154)};
        colors[4].Opacity=0;
        Position(0);
        Loaded+=(_,_)=>{
            host=Window.GetWindow(this);
            if(host==null)return;
            host.StateChanged+=Sync;host.PreviewMouseMove+=Follow;host.MouseLeave+=Leave;
            SystemParameters.StaticPropertyChanged+=SystemChange;
            Sync(null,null);
        };
        IsVisibleChanged+=(_,_)=>Sync(null,null);
        Unloaded+=(_,_)=>{
            if(host==null)return;
            host.StateChanged-=Sync;host.PreviewMouseMove-=Follow;host.MouseLeave-=Leave;
            SystemParameters.StaticPropertyChanged-=SystemChange;
            host=null;Sync(null,null);
        };
    }
    void SystemChange(object sender,System.ComponentModel.PropertyChangedEventArgs args){
        if(args.PropertyName=="HighContrast")InvalidateVisual();
        if(args.PropertyName is "ClientAreaAnimation" or "HighContrast")Sync(null,null);
    }
    void Sync(object sender,EventArgs args){
        bool active=host!=null&&IsVisible&&host.WindowState!=WindowState.Minimized&&BubbleMotion.Enabled;
        if(active==Running)return;
        Running=active;previous=-1;
        if(active)CompositionTarget.Rendering+=Tick;
        else{CompositionTarget.Rendering-=Tick;inside=false;colors[4].Opacity=0;}
    }
    void Follow(object sender,MouseEventArgs args){
        if(!Running||ActualWidth<1||ActualHeight<1)return;
        FollowAt(args.GetPosition(this));
    }
    internal void FollowAt(Point? position){
        inside=position.HasValue;
        if(position is Point p)target=new Point(Math.Clamp(p.X/ActualWidth,0,1),Math.Clamp(p.Y/ActualHeight,0,1));
    }
    void Leave(object sender,MouseEventArgs args)=>FollowAt(null);
    void Tick(object sender,EventArgs args){
        double now=((RenderingEventArgs)args).RenderingTime.TotalSeconds;
        double dt=previous<0?0:Math.Clamp(now-previous,0,.08);
        previous=now;
        if(dt==0)return;
        seconds+=dt;Position(dt);
    }
    void Position(double dt){
        double t=seconds;
        cursor+=(target-cursor)*(1-Math.Exp(-dt/.16));
        double level=colors[4].Opacity;
        level+=((inside?1:0)-level)*(1-Math.Exp(-dt/(inside?.19:.37)));
        colors[4].Opacity=level<.001?0:level;
        double x=(cursor.X-.5)*level*.092,y=(cursor.Y-.5)*level*.088;
        void Center(int i,double u,double v){centers[i].X=u;centers[i].Y=v;}
        Center(0,.11+.22*Math.Sin(t*.155)+x,.09+.16*Math.Sin(t*.19-.55)+y);
        Center(1,.79+.18*Math.Sin(t*.17+.33)-x,.14+.22*Math.Sin(t*.134-.6)-y);
        Center(2,.19+.21*Math.Sin(t*.14-.26)-x,.82+.14*Math.Cos(t*.21+.54)+y);
        Center(3,.72+.23*Math.Sin(t*.17+.58)+x,.92+.12*Math.Sin(t*.16-.5)-y);
        Center(4,cursor.X,cursor.Y);
    }
    // Fixed, one-pixel dither under the frosted pane. It stays still as the lights move.
    static readonly BitmapSource grain=CreateGrain();
    static BitmapSource CreateGrain(){
        const int side=128,alpha=5;
        var noise=new Random(41);
        var pixels=new int[side*side];
        for(int i=0;i<pixels.Length;i+=2){
            int value=noise.Next(alpha+1);
            pixels[i]=(alpha<<24)|value*0x010101;
            pixels[i+1]=(alpha<<24)|(alpha-value)*0x010101;
        }
        var tile=BitmapSource.Create(side,side,96,96,PixelFormats.Pbgra32,null,pixels,side*4);
        tile.Freeze();return tile;
    }
    protected override void OnDpiChanged(DpiScale oldDpi,DpiScale newDpi){
        base.OnDpiChanged(oldDpi,newDpi);InvalidateVisual();
    }
    protected override void OnRender(DrawingContext dc){
        if(ActualWidth<1||ActualHeight<1||SystemParameters.HighContrast)return;
        dc.PushTransform(new ScaleTransform(ActualWidth,ActualHeight));
        void Pool(int index,double rx,double ry){
            dc.PushTransform(centers[index]);dc.DrawEllipse(colors[index],null,new Point(),rx,ry);dc.Pop();
        }
        Pool(0,.53,.62);Pool(1,.56,.56);Pool(2,.57,.59);Pool(3,.54,.55);
        Pool(4,.33,.33*ActualWidth/ActualHeight);
        dc.Pop();
        dc.DrawRectangle(Dither(this),null,new Rect(RenderSize));
    }
    internal static Brush Dither(Visual target){
        var dpi=VisualTreeHelper.GetDpi(target);
        var dither=new ImageBrush(grain){TileMode=TileMode.Tile,ViewportUnits=BrushMappingMode.Absolute,
            Viewport=new Rect(0,0,grain.PixelWidth/dpi.DpiScaleX,grain.PixelHeight/dpi.DpiScaleY)};
        dither.Freeze();return dither;
    }
}
