#nullable enable
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace MiuStudio;

public partial class Studio
{
    Action<bool>? finishFlyout;
    IInputElement? returnFocus;
    private void CloseFlyout(bool accept)
    {
        if(finishFlyout==null)return;
        var finish=finishFlyout;
        finishFlyout=null;
        var focus=returnFocus;returnFocus=null;
        Flyout.Visibility=Visibility.Collapsed;
        Flyout.Children.Clear();
        MainArea.IsHitTestVisible=true;
        Inspector.Child.Opacity=Footer.Opacity=Header.Opacity=Tools.Opacity=Gallery.Opacity=1;
        KeyboardNavigation.SetTabNavigation(MainArea,KeyboardNavigationMode.Continue);
        finish(accept);
        if(finishFlyout==null&&focus is FrameworkElement el&&el.IsVisible)el.Focus();
    }
    private void ShowPanel(FrameworkElement content,Action<bool> finish,bool side=false,double width=388)
    {
        CloseFlyout(false);
        returnFocus=Keyboard.FocusedElement;
        finishFlyout=finish;
        var card=new Border{
            CornerRadius=new CornerRadius(17),Background=B("menu"),BorderBrush=B("rim"),BorderThickness=new Thickness(1),
            Padding=new Thickness(19,15,19,17),Width=width,
            Effect=new DropShadowEffect{Color=C(dark?"#02060C":"#38557F"),Opacity=dark?.46:.22,Direction=270,ShadowDepth=7,BlurRadius=26}
        };
        var scroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Content=content};
        card.Child=scroll;
        void Place(object? sender,SizeChangedEventArgs? e){
            card.MaxHeight=Math.Max(320,ActualHeight-36);
            if(!side){card.VerticalAlignment=VerticalAlignment.Center;return;}
            card.Width=narrow?width:Math.Min(width,Math.Max(354,Inspector.ActualWidth));
            card.VerticalAlignment=narrow?VerticalAlignment.Bottom:VerticalAlignment.Center;
            card.HorizontalAlignment=narrow?HorizontalAlignment.Center:HorizontalAlignment.Right;
            card.Margin=narrow?new Thickness(0,0,0,14):new Thickness(0,0,Math.Max(3,(Inspector.ActualWidth-card.Width)/2),0);
            Inspector.Child.Opacity=0;
            Header.Opacity=Tools.Opacity=Gallery.Opacity=.57;
            Footer.Opacity=narrow?0:.57;
        }
        Place(null,null);
        Inspector.SizeChanged+=Place;
        Flyout.Background=side?Brushes.Transparent:Brush("#54121E35");
        Flyout.Children.Add(card);
        KeyboardNavigation.SetTabNavigation(card,KeyboardNavigationMode.Cycle);
        Flyout.Visibility=Visibility.Visible;
        MainArea.IsHitTestVisible=false;
        KeyboardNavigation.SetTabNavigation(MainArea,KeyboardNavigationMode.None);
        MouseButtonEventHandler outside=null!;
        outside=(_,e)=>{
            if(e.OriginalSource==Flyout){CloseFlyout(false);e.Handled=true;}
        };
        Flyout.MouseLeftButtonDown+=outside;
        finishFlyout=ok=>{Inspector.SizeChanged-=Place;Flyout.MouseLeftButtonDown-=outside;finish(ok);};
        content.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
    }
    private static TextBlock Paragraph(string message,Brush color)
    {
        var body=Text(message,14,false,color);
        body.TextTrimming=TextTrimming.None;body.TextWrapping=TextWrapping.Wrap;body.LineHeight=22;
        body.Margin=new Thickness(0,10,0,15);return body;
    }
    private void Alert(string message)=>Ask(L("外观工作室","Appearance Studio"),message,L("知道了","OK"),()=>{});
    private void Ask(string title,string message,string confirm,Action action,string? alternative=null,Action? other=null,string? cancel=null)
    {
        var body=new StackPanel();
        body.Children.Add(Text(title,18,true));
        body.Children.Add(Paragraph(message,B("muted")));
        var controls=Row();controls.HorizontalAlignment=HorizontalAlignment.Right;
        if(cancel!=null){
            var back=ButtonFor(cancel,()=>CloseFlyout(false));
            back.Margin=new Thickness(0,0,8,0);controls.Children.Add(back);
        }
        if(alternative!=null){
            var alt=ButtonFor(alternative,()=>{CloseFlyout(false);other?.Invoke();});
            alt.Margin=new Thickness(0,0,10,0);controls.Children.Add(alt);
        }
        var accept=ButtonFor(confirm,()=>CloseFlyout(true));Primary(accept);accept.Height=37;
        controls.Children.Add(accept);body.Children.Add(controls);
        ShowPanel(body,ok=>{if(ok)action();},width:420);
    }
    private DockPanel PanelTitle(string title)
    {
        var line=new DockPanel();
        DockIn(line,Tiny("\uE8BB",L("关闭面板","Close panel"),()=>CloseFlyout(false),32),Dock.Right);
        line.Children.Add(Text(title,18,true));
        return line;
    }
}
