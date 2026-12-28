using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace Miu;

// Shared by the workspace, its independent browser and its media window.
internal static class WorkView {
    internal static string L(string zh,string en)=>Words.English?en:zh;
    internal static TextBlock Text(string text,double size=13,string brush="ink",bool wrap=false) {
        var t=new TextBlock{Text=text,FontSize=size,FontWeight=size>=16?FontWeights.SemiBold:FontWeights.Normal,
            TextWrapping=wrap?TextWrapping.Wrap:TextWrapping.NoWrap,TextTrimming=wrap?TextTrimming.None:TextTrimming.CharacterEllipsis};
        t.SetResourceReference(TextBlock.ForegroundProperty,brush);return t;
    }
    internal static TextBlock Icon(string symbol,double size=15,string brush="secondary") {
        var g=Text(symbol,size,brush);g.FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        g.FontWeight=FontWeights.Normal;g.VerticalAlignment=VerticalAlignment.Center;return g;
    }
    internal static Button Command(string name,string symbol,Action click,string style="auxBtn",bool compact=false) {
        var button=new Button{ToolTip=name,MinHeight=34,Padding=new Thickness(compact?0:11,4,compact?0:11,4),Margin=new Thickness(2,0,2,0)};
        string ink=style=="primaryBtn"?"onBrand":style=="dangerBtn"?"danger":style=="auxBtn"?"secondary":"ink";
        var line=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        if(!string.IsNullOrEmpty(symbol)){
            var icon=Icon(symbol,15,ink);if(!compact)icon.Margin=new Thickness(0,0,7,0);line.Children.Add(icon);
        }
        if(compact)button.Width=34;else line.Children.Add(Text(name,13,ink));
        button.Content=line;button.SetResourceReference(FrameworkElement.StyleProperty,style);
        AutomationProperties.SetName(button,name);if(click!=null)button.Click+=(_,_)=>click();return button;
    }
    internal static void IconOnly(Button button,bool only){
        var content=((StackPanel)button.Content).Children;
        if(content.Count<2)return;
        content[1].Visibility=only?Visibility.Collapsed:Visibility.Visible;
        ((FrameworkElement)content[0]).Margin=new Thickness(0,0,only?0:7,0);
        button.Padding=only?new Thickness(0):new Thickness(11,4,11,4);
        button.Width=only?36:double.NaN;
    }
    internal static TextBox Input(string name,string placeholder="",string value=""){
        var box=new TextBox{Tag=placeholder,Text=value,MinHeight=36,Padding=new Thickness(6,1,6,1),VerticalContentAlignment=VerticalAlignment.Center};
        AutomationProperties.SetName(box,name);return box;
    }
    internal static Border Pane(UIElement content,double inset=16,string background="homeGlass",double radius=14){
        var panel=new Border{CornerRadius=new CornerRadius(radius),BorderThickness=new Thickness(1),Padding=new Thickness(inset),Child=content};
        panel.SetResourceReference(Border.BackgroundProperty,background);
        panel.SetResourceReference(Border.BorderBrushProperty,"separator");return panel;
    }
}
