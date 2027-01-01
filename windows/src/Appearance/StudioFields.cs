#nullable enable
using System;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace MiuStudio;

public partial class Studio
{
    public void RefreshPanel(bool keepScroll=false)
    {
        double offset=keepScroll?Scroller.VerticalOffset:0;
        BuildHeader();
        if(!pro||tab!=1)View.Solo=-1;
        sync.Clear();
        Tabs.Children.Clear();
        lookRows.Clear();upcoming.Clear();
        Fields.Children.Clear();

        if(pro)
        {
            Tabs.Columns=6;
            string[] captions=english ? ["Surface","Light","Face","Motion","Saved","Style"] : ["材质","光影","表情","动画","方案","造型"];
            for(int i=0;i<captions.Length;i++)
            {
                int index=i;
                var button=ButtonFor(captions[i],()=>Mode(true,index));
                button.Height=narrow?38:43;button.FontSize=english?12.5:14;
                if(i==4)AutomationProperties.SetName(button,L("我的方案","My looks"));
                if(i==5)AutomationProperties.SetName(button,L("造型与穿搭","Style & outfits"));
                button.Padding=Zero;
                if(i==tab) { button.Foreground=B("brand");button.FontWeight=FontWeights.Bold; }
                Tabs.Children.Add(new Border { Child=button, BorderBrush=B(i==tab?"brand":"line"), BorderThickness=new Thickness(0,0,0,i==tab?2.5:1) });
            }
            switch(tab)
            {
                case 0: Material(); break;
                case 1: Lighting(); break;
                case 2: Face(); break;
                case 3: MotionPanel(); break;
                case 4: MyLooks(); break;
                case 5: StyleOptions(); break;
            }
        }
        else
        {
            View.LightIndex=0;
            StyleOptions();
        }
        SyncValues();
        UpdateHistory();
        Scroller.ScrollToVerticalOffset(offset);
    }
    private void Add(FrameworkElement element,double top=0)
    {
        element.Margin=new Thickness(0,top,0,0);
        Fields.Children.Add(element);
    }
    private void Line() => Add(new Border { Background=B("line"), Height=1 },shortWindow?9:18);
    private void Label(string name,Action? reset=null,bool major=false,double space=13)
    {
        var row=new DockPanel { Height=major?30:28,LastChildFill=false };
        DockIn(row,Text(name,major?20:17,true),Dock.Left);
        if(reset!=null)
            DockIn(row,Tiny("\uE72C",L("重置","Reset ")+name,reset,32),Dock.Right);
        Add(row,shortWindow?Math.Min(6,space):space);
    }
    private TextBox Number(string label,Func<double> get,Action<double> set,double min,double max,string unit,double step)
    {
        string Format()=>get().ToString(step>=1?"0":"0.##",CultureInfo.InvariantCulture);
        var number=new TextBox { MinWidth=69,Height=30,FontSize=14,TextAlignment=TextAlignment.Center,
            ToolTip=$"{label}  {min} – {max}{unit}" };
        AutomationProperties.SetName(number,label);
        sync.Add(()=>{if(!number.IsKeyboardFocused)number.Text=Format()+unit;});
        void Submit()
        {
            if(number.Text!=Format()+unit && number.Text!=Format() && double.TryParse(number.Text.Trim().TrimEnd(unit.ToCharArray()),NumberStyles.Float,CultureInfo.InvariantCulture,out double value) && double.IsFinite(value))
                Adjust(_=>set(Math.Clamp(value,min,max)));
            number.Text=Format()+unit;
        }
        number.GotKeyboardFocus+=(_,_)=>{number.Text=Format();number.SelectAll();};
        number.LostKeyboardFocus+=(_,_)=>Submit();
        number.PreviewKeyDown+=(_,e)=>
        {
            if(e.Key==Key.Escape) number.Text=Format();
            else if(e.Key is Key.Up or Key.Down)
            {
                double delta=(e.Key==Key.Up?1:-1)*step;
                double next=Math.Round(get()+delta,3);
                if(unit=="°"&&max==360)next=(next+360)%360;
                Adjust(_=>set(Math.Clamp(next,min,max)));
                number.Text=Format();number.SelectAll();
            }
            else if(e.Key!=Key.Enter)return;
            if(e.Key is Key.Enter or Key.Escape) Keyboard.ClearFocus();
            e.Handled=true;
        };
        return number;
    }
    private Slider ScaleControl(string label,Func<double> get,Action<double> set,double min,double max,double step)
    {
        var slider=new Slider { Minimum=min, Maximum=max, TickFrequency=step, SmallChange=step, LargeChange=Math.Max(step,(max-min)*.1),
            IsSnapToTickEnabled=true,VerticalAlignment=VerticalAlignment.Center };
        AutomationProperties.SetName(slider,label);
        void Scrub(MouseEventArgs e){
            if(slider.Template.FindName("PART_Track",slider) is not Track track)return;
            double value=track.ValueFromPoint(e.GetPosition(track));
            if(double.IsFinite(value))slider.Value=Math.Clamp(min+Math.Round((value-min)/step)*step,min,max);
        }
        slider.PreviewMouseLeftButtonDown+=(_,e)=>{
            slider.Focus();BeginEdit();
            if(slider.Template.FindName("PART_Track",slider) is Track track&&track.Thumb.IsMouseOver)return;
            if(slider.CaptureMouse()){Scrub(e);e.Handled=true;}
        };
        slider.MouseMove+=(_,e)=>{if(slider.IsMouseCaptured)Scrub(e);};
        slider.AddHandler(Mouse.PreviewMouseUpEvent,new MouseButtonEventHandler((_,_)=>{
            if(slider.IsMouseCaptured)slider.ReleaseMouseCapture();
            EndEdit();
        }),true);
        slider.AddHandler(Mouse.LostMouseCaptureEvent,new MouseEventHandler((_,_)=>EndEdit()),true);
        slider.ValueChanged+=(_,e)=>
        {
            if(syncing)return;
            bool single=before==null;
            if(single)BeginEdit();
            set(Math.Round(e.NewValue,3));
            if(single)EndEdit();else SyncValues();
        };
        sync.Add(()=>slider.Value=get());
        return slider;
    }
    private void Parameter(string label,Func<double> get,Action<double> set,double reset,double min=0,double max=100,string unit="%",double step=1,Func<bool>? enabled=null)
    {
        var row=new DockPanel { Height=shortWindow?38:42 };
        var name=Text(label,14.5); name.Width=english ? 103 : 81;
        var slider=ScaleControl(label,get,set,min,max,step);
        slider.Margin=new Thickness(0,0,12,0);
        var number=Number(label,get,set,min,max,unit,step);
        number.Width=78;
        var restore=Tiny("\uE72C",L("复位","Reset ")+label+$"  {reset:0.##}{unit}",()=>Adjust(_=>set(reset)),26);
        restore.Padding=Zero;
        ((TextBlock)restore.Content).FontSize=12;
        restore.Margin=new Thickness(3,0,0,0);
        sync.Add(()=>{restore.IsEnabled=Math.Abs(get()-reset)>.0001;});
        DockIn(row,name,Dock.Left); DockIn(row,restore,Dock.Right);DockIn(row,number,Dock.Right);
        row.Children.Add(slider);
        if(unit==" K")
        {
            slider.Foreground=Brush("#00000000");
            slider.Background=Gradient("#FFAA22","#FFDC9A","#68B8FF",0);
        }
        if(enabled!=null)sync.Add(()=>{row.IsEnabled=enabled();row.Opacity=row.IsEnabled?1:.48;});
        Add(row);
    }
    private static RadialGradientBrush Pearl(string hex)
    {
        var baseColor=C(hex);
        var brush=new RadialGradientBrush { GradientOrigin=new Point(.27,.21), Center=new Point(.38,.24), RadiusX=.75, RadiusY=.8 };
        brush.GradientStops.Add(new GradientStop(C("#FFFFFF"),0));
        brush.GradientStops.Add(new GradientStop(baseColor,.39));
        brush.GradientStops.Add(new GradientStop(Color.FromRgb((byte)(baseColor.R*.68),(byte)(baseColor.G*.73),(byte)(baseColor.B*.84)),.88));
        brush.GradientStops.Add(new GradientStop(baseColor,1));
        return brush;
    }
    private void MotionPanel()
    {
        Label(L("动画试播","Try a motion"));
        void Play(string name,Action action){var b=ButtonFor(name,action);Outline(b);b.Height=46;Add(b,10);}
        if(View.Reduced) Play(L("关闭「减少动效」后试播","Disable Reduce motion to preview"),ToggleMotion);
        else { Play(L("眨眼","Blink"),View.Blink);Play(L("弹跳","Bounce"),View.Bounce);Play(L("转身","Spin"),View.Spin); }
        Play(L("体验拖动与回弹","Drag and release"),()=>SetTool(2));
        var tip=Text(L("选择体验互动，在预览区拖动 MIU 后松手。","In Interact mode, drag MIU in the preview and release."),14,false,B("muted"));tip.TextWrapping=TextWrapping.Wrap;
        Add(tip,12);
    }
    private void Face()
    {
        Label(L("预览表情","Preview face"));
        string[] names=english?["Natural","Smile","Sleep","Thinking","Heart"]:["自然","微笑","睡眠","思考","爱心"];
        for(int i=0;i<names.Length;i++)
        {
            int index=i;
            var b=ButtonFor(names[i],()=>{View.Expression=index;RefreshPanel();});Outline(b);b.Height=42;
            if(i==View.Expression) { b.Background=B("selected"); b.Foreground=B("brand"); }
            Add(b,8);
        }
        Line();
        Label(L("眼睛","Eyes"));PartParams(3);
    }
}
