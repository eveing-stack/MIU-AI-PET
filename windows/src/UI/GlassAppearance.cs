using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Microsoft.Win32;

namespace Miu;
sealed partial class Desk {
    bool dark;
    Grid glassScene;
    internal static bool ResolveDark(string choice,int appsLight) =>
        choice=="深色" || choice=="跟随系统" && appsLight==0;
    void ReadAppearance(){
        int light=1;
        try{light=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1) as int? ?? 1;}
        catch(Exception ex) when(ex is System.IO.IOException or UnauthorizedAccessException){}
        dark=ResolveDark(s.Get("theme"),light);
        Material.Dark=dark;BubbleMotion.Reduced=s.Bool("reduceMotion");s.UpdatePlan();
    }
    IntPtr ThemeMessage(IntPtr hwnd,int msg,IntPtr w,IntPtr l,ref bool handled){
        if(msg==0x24&&l!=IntPtr.Zero){FitMonitor(hwnd,l);handled=true;return IntPtr.Zero;}
        if(msg==0x1a || msg==0x31a)Dispatcher.BeginInvoke(new Action(()=>{
            if(!e.Shutting && s.Get("theme")=="跟随系统")Paint();
        }));
        return IntPtr.Zero;
    }
    void Appearance(){
        body=SegmentR(canvas,WorkView.L("伙伴外观","Companion appearance"));
        var actions=new WrapPanel();body.Children.Add(actions);
        actions.Children.Add(Btn("外观工作室",()=>OpenStudio()));
        actions.Children.Add(LinkR("渲染与画质",()=>Select("渲染与画质")));
        RuleR(canvas);
        body=SegmentR(canvas,WorkView.L("界面主题","Interface theme"));
        var themes=new[]{"浅色","深色","跟随系统"};
        var row=new Grid{Margin=new Thickness(0,4,0,18),MaxWidth=620,HorizontalAlignment=HorizontalAlignment.Left};
        body.Children.Add(row);
        for(int i=0;i<themes.Length;i++){
            var choice=themes[i];
            row.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
            var pick=Btn("",()=>{s.S["theme"]=choice;s.Save();Paint();FreshR("设置");});
            pick.Style=(Style)FindResource("auxBtn");
            pick.Padding=new Thickness(5);pick.Margin=new Thickness(0,0,12,0);
            var content=new StackPanel();
            var preview=new Grid{Width=134,Height=70,ClipToBounds=true};
            for(int j=0;j<2;j++){
                bool night=i==1||i==2&&j==1;
                var pane=new Grid{Width=134,Height=70,Background=Material.B(night?"#263553":"#D2E4FF")};
                var sample=new Border{Margin=new Thickness(27,11,11,8),CornerRadius=new CornerRadius(6),Background=Material.B(night?"#171D29":"#FFFFFF")};
                pane.Children.Add(sample);
                pane.Children.Add(new Border{Width=34,Height=5,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(37,0,0,17),CornerRadius=new CornerRadius(3),Background=Material.B(night?"#97BCFF":"#326BE3")});
                pane.Children.Add(new Border{Width=71,Height=4,Margin=new Thickness(25,10,0,0),CornerRadius=new CornerRadius(2),Background=Material.B(night?"#465368":"#DDE5F5")});
                pane.Clip=new RectangleGeometry(new Rect(0,0,134,70),8,8);
                if(j==1) pane.OpacityMask=new LinearGradientBrush(new GradientStopCollection{new(Colors.Transparent,0.499),new(Colors.Black,0.5)},0);
                preview.Children.Add(pane);
                if(i!=2)break;
            }
            content.Children.Add(preview);
            var label=Ink(choice,13,choice==s.Get("theme")?"brand":"secondary",true);
            label.Margin=new Thickness(0,6,0,1);label.HorizontalAlignment=HorizontalAlignment.Center;
            var caption=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
            if(choice==s.Get("theme")){
                pick.SetResourceReference(BackgroundProperty,"choiceGlass");
                var tick=Glyph("E73E",12);tick.SetResourceReference(TextBlock.ForegroundProperty,"brand");
                tick.Margin=new Thickness(0,6,5,1);caption.Children.Add(tick);
            }
            caption.Children.Add(label);content.Children.Add(caption);pick.Content=content;
            System.Windows.Automation.AutomationProperties.SetName(pick,Words.T(choice));
            Grid.SetColumn(pick,i);row.Children.Add(pick);
        }
        var language=Choice("界面语言",new[]{"简体中文","English"},Words.English?"English":"简体中文");
        language.SelectionChanged+=(_,_)=>{
            if(language.SelectedIndex<0)return;
            Words.English=language.SelectedIndex==1;s.S["language"]=Words.English?"en-US":"zh-CN";s.Save();
            RefreshLanguage();FreshR("设置");e.bubble?.RefreshLanguage();e.Attachments?.Notify();
        };
        RuleR(canvas);body=SegmentR(canvas,"启动行为");StartupSwitch();
    }
    static Grid ComposerSurface(Border box){
        var surface=new Grid();
        if(!SystemParameters.HighContrast&&RenderCapability.Tier>0){
            var shadow=new Border{CornerRadius=box.CornerRadius,IsHitTestVisible=false};
            shadow.SetResourceReference(BackgroundProperty,"field");
            shadow.Effect=new System.Windows.Media.Effects.DropShadowEffect{
                BlurRadius=22,ShadowDepth=3,Opacity=Material.Dark?.22:.15,Color=Material.C(Material.Dark?"#030916":"#456393")
            };
            surface.Children.Add(shadow);
        }
        surface.Children.Add(box);
        return surface;
    }
    static void Enter(UIElement target){
        if(!BubbleMotion.Animate||RenderCapability.Tier==0)return;
        var move=new TranslateTransform();target.RenderTransform=move;
        move.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(6,0,TimeSpan.FromMilliseconds(210)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
        Material.Fade(target,170,.55);
    }
}
