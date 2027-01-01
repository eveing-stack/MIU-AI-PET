#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace MiuStudio;

internal static class Spectrum
{
    internal static Color Rgb(double h,double s,double v)
    {
        double f=((h%360+360)%360)/60,c=s*v,x=c*(1-Math.Abs(f%2-1)),m=v-c;
        (double r,double g,double b)=f switch{
            <1=>(c,x,0d),<2=>(x,c,0d),<3=>(0d,c,x),<4=>(0d,x,c),<5=>(x,0d,c),_=>(c,0d,x)
        };
        byte Byte(double n)=>(byte)Math.Clamp(Math.Round((n+m)*255),0,255);
        return Color.FromRgb(Byte(r),Byte(g),Byte(b));
    }
    internal static (double hue,double saturation,double value) Hsv(Color rgb,double hue=211)
    {
        double r=rgb.R/255d,g=rgb.G/255d,b=rgb.B/255d;
        double m=Math.Max(r,Math.Max(g,b)),d=m-Math.Min(r,Math.Min(g,b));
        if(d>0)hue=(360+60*(m==r?(g-b)/d:m==g?2+(b-r)/d:4+(r-g)/d))%360;
        return (hue,m>0?d/m:0,m);
    }
    internal static string Hex(Color color)=>$"#{color.R:X2}{color.G:X2}{color.B:X2}";
    internal static string? Parse(string value)
    {
        string code=value.Trim();
        if(code.StartsWith('#'))code=code[1..];
        if(code.Length==3)code=string.Concat(code.Select(x=>new string(x,2)));
        return code.Length==6&&code.All(Uri.IsHexDigit)?"#"+code.ToUpperInvariant():null;
    }
    internal static LinearGradientBrush HueBar()
    {
        var result=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,0)};
        for(int i=0;i<=6;i++)result.GradientStops.Add(new GradientStop(Rgb(60*i,1,1),i/6d));
        return result;
    }
}

public partial class Studio
{
    readonly List<string> recentColors=new();
    private void KeepColor(string key)
    {
        recentColors.Remove(key);recentColors.Insert(0,key);
        if(recentColors.Count>9)recentColors.RemoveAt(9);
    }
    private void ColorInput(string label,Func<string> get,Action<string> set)
    {
        var row=new DockPanel{Height=46};
        var name=Text(label,14);name.Width=english?91:84;DockIn(row,name,Dock.Left);
        var hex=new TextBox{Height=32,Width=86,MaxLength=7,FontSize=13,TextAlignment=TextAlignment.Center,ToolTip="#RRGGBB",Margin=new Thickness(9,0,0,0)};
        AutomationProperties.SetName(hex,label+" HEX");
        void Submit(){
            var next=Spectrum.Parse(hex.Text);
            if(next!=null&&next!=get()){Adjust(_=>set(next));KeepColor(next);}
            hex.Text=get();
        }
        hex.TextChanged+=(_,_)=>hex.Foreground=B(Spectrum.Parse(hex.Text)==null?"danger":"ink");
        hex.LostKeyboardFocus+=(_,_)=>Submit();
        hex.PreviewKeyDown+=(_,e)=>{
            if(e.Key==Key.Escape)hex.Text=get();
            else if(e.Key!=Key.Enter)return;
            Keyboard.ClearFocus();e.Handled=true;
        };
        DockIn(row,hex,Dock.Right);
        var swatch=new Border{Width=english?24:32,Height=22,CornerRadius=new CornerRadius(5),BorderThickness=new Thickness(1),BorderBrush=B("edge"),Margin=new Thickness(0,0,8,0)};
        var content=new DockPanel();
        DockIn(content,swatch,Dock.Left);DockIn(content,Glyph("\uE70D",10),Dock.Right);
        content.Children.Add(Text(L("调色盘","Palette"),13));
        var choose=ButtonFor(content,()=>PickColor(label,get,set),L("选择","Choose ")+label);
        choose.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        Outline(choose);choose.Height=33;choose.Padding=new Thickness(6,3,7,3);
        row.Children.Add(choose);
        string shown="";
        sync.Add(()=>{
            string value=get();
            if(shown!=value){swatch.Background=Brush(value);shown=value;}
            if(!hex.IsKeyboardFocused&&hex.Text!=value)hex.Text=value;
        });
        Add(row);
    }
    private void PickColor(string label,Func<string> get,Action<string> set)
    {
        EndEdit();
        var original=get();
        var (h,s,v)=Spectrum.Hsv(C(original));
        var body=new StackPanel();
        var title=PanelTitle(label+L(" · 调色盘"," · Palette"));
        body.Children.Add(title);
        var area=new Grid{Cursor=Cursors.Cross,Focusable=true};
        AutomationProperties.SetName(area,L("饱和度与明度，方向键微调","Saturation and value. Adjust with arrow keys."));
        var plane=new Border{CornerRadius=new CornerRadius(10)};
        area.Children.Add(plane);
        area.Children.Add(new Border{CornerRadius=plane.CornerRadius,Background=new LinearGradientBrush(Colors.White,Color.FromArgb(0,255,255,255),0)});
        area.Children.Add(new Border{CornerRadius=plane.CornerRadius,Background=new LinearGradientBrush(Color.FromArgb(0,0,0,0),Colors.Black,90)});
        var hue=new Grid{Height=30,Margin=new Thickness(10,0,10,0),Cursor=Cursors.Hand,Focusable=true,Background=Brush("#00000000")};
        AutomationProperties.SetName(hue,L("色相，左右键微调","Hue. Use left and right arrows."));
        hue.Children.Add(new Border{Height=13,CornerRadius=new CornerRadius(7),Background=Spectrum.HueBar()});
        Ellipse Marker(Grid parent){
            var marker=new Ellipse{Width=17,Height=17,Stroke=Brushes.White,StrokeThickness=2.5,IsHitTestVisible=false,
                HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,
                Effect=new DropShadowEffect{BlurRadius=5,ShadowDepth=1,Opacity=.68}};
            parent.Children.Add(marker);return marker;
        }
        var cursor=Marker(area);var position=Marker(hue);
        body.Children.Add(area);body.Children.Add(hue);
        var fields=new Grid{Margin=new Thickness(0,4,0,0)};
        var values=new TextBox[4];
        for(int i=0;i<4;i++){
            fields.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(i==0?1.6:1,GridUnitType.Star)});
            var stack=new StackPanel{Margin=new Thickness(i==0?0:8,0,0,0)};
            var caption=new[]{"HEX","R","G","B"}[i];
            stack.Children.Add(Text(caption,11.5,true,B("muted")));
            var box=new TextBox{Height=31,MaxLength=i==0?7:3,Margin=new Thickness(0,4,0,0),TextAlignment=TextAlignment.Center};
            AutomationProperties.SetName(box,caption);values[i]=box;
            stack.Children.Add(box);Grid.SetColumn(stack,i);fields.Children.Add(stack);
        }
        body.Children.Add(fields);
        var quick=new UniformGrid{Columns=9,Margin=new Thickness(0,8,0,0)};
        var quickTitle=Text(L("最近与常用","Recent & suggested"),13,true,B("muted"));quickTitle.Margin=new Thickness(0,14,0,0);
        body.Children.Add(quickTitle);body.Children.Add(quick);
        var actions=new DockPanel();
        var current=new Border{Width=32,Height=28,CornerRadius=new CornerRadius(0,6,6,0)};
        var prior=new Border{Width=32,Height=28,CornerRadius=new CornerRadius(6,0,0,6),Background=Brush(original)};
        var pair=new Border{Child=Row(prior,current),BorderBrush=B("edge"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(7)};
        var restore=Text(L("还原","Reset"),13,false,B("muted"));restore.Margin=new Thickness(7,0,0,0);restore.TextTrimming=TextTrimming.None;restore.MinWidth=english?44:34;
        var revert=ButtonFor(Row(pair,restore),null,L("左侧为原色，点击恢复","Original on the left. Click to restore."));
        revert.Padding=Zero;DockIn(actions,revert,Dock.Left);
        var done=ButtonFor(L("确定","Done"),()=>CloseFlyout(true));Primary(done);done.Height=36;done.MinWidth=86;DockIn(actions,done,Dock.Right);
        var cancel=ButtonFor(L("取消","Cancel"),()=>CloseFlyout(false),L("取消选色","Cancel color"));cancel.Margin=new Thickness(0,0,10,0);
        DockIn(actions,cancel,Dock.Right);
        actions.Children.Add(new Border());body.Children.Add(actions);

        bool writing=false;
        void Position(){
            cursor.RenderTransform=new TranslateTransform(s*area.ActualWidth-8.5,(1-v)*area.ActualHeight-8.5);
            position.RenderTransform=new TranslateTransform(h/360*hue.ActualWidth-8.5,hue.ActualHeight/2-8.5);
        }
        void Update(TextBox? editing=null)
        {
            var value=Spectrum.Rgb(h,s,v);
            var code=Spectrum.Hex(value);
            if(get()!=code){set(code);SyncValues();}
            var color=new SolidColorBrush(value);
            current.Background=cursor.Fill=color;
            plane.Background=position.Fill=new SolidColorBrush(Spectrum.Rgb(h,1,1));
            writing=true;
            try{
                string[] text=[code,value.R.ToString(),value.G.ToString(),value.B.ToString()];
                for(int i=0;i<4;i++){
                    if(values[i]!=editing)values[i].Text=text[i];
                    values[i].Foreground=B("ink");
                }
            }finally{writing=false;}
            done.IsEnabled=true;Position();
            if(status!=null){status.Text=L("正在试色","Previewing color");status.Foreground=B("brand");}
            AutomationProperties.SetHelpText(area,$"{s*100:0}%, {v*100:0}%");
            AutomationProperties.SetHelpText(hue,$"{h:0}°");
        }
        void Use(Color c,TextBox? from=null){(h,s,v)=Spectrum.Hsv(c,h);Update(from);}
        revert.Click+=(_,_)=>Use(C(original));
        string[] colors=["#FAFAFF","#B2D8FF","#16CDFF","#72F0C3","#A285FF","#FF82B9","#FFAD84","#FFD370","#132342"];
        foreach(var color in recentColors.Concat(colors).Distinct().Take(9)){
            var b=ButtonFor(new Ellipse{Fill=Brush(color),Stroke=B("edge"),StrokeThickness=.8,Width=27,Height=27},()=>Use(C(color)),color);
            b.Padding=Zero;quick.Children.Add(b);
        }
        foreach(var box in values){
            box.GotKeyboardFocus+=(_,_)=>box.SelectAll();
            box.TextChanged+=(_,_)=>{
                if(writing)return;
                string? code=Spectrum.Parse(values[0].Text);
                if(box==values[0]&&code!=null){Use(C(code),box);return;}
                if(box!=values[0]&&byte.TryParse(values[1].Text,out byte r)&&byte.TryParse(values[2].Text,out byte g)&&byte.TryParse(values[3].Text,out byte b)){
                    Use(Color.FromRgb(r,g,b),box);return;
                }
                box.Foreground=B("danger");done.IsEnabled=false;
            };
            box.LostKeyboardFocus+=(_,_)=>{if(done.IsEnabled)Update();};
            box.KeyDown+=(_,e)=>{if(e.Key==Key.Enter&&done.IsEnabled){CloseFlyout(true);e.Handled=true;}};
        }
        void Bind(Grid grid,bool strip){
            void Move(Point p){
                double u=Math.Clamp(p.X/grid.ActualWidth,0,1);
                if(strip)h=u*360;else{s=u;v=1-Math.Clamp(p.Y/grid.ActualHeight,0,1);}
                Update();
            }
            grid.SizeChanged+=(_,_)=>Position();
            grid.MouseLeftButtonDown+=(_,e)=>{grid.Focus();grid.CaptureMouse();Move(e.GetPosition(grid));e.Handled=true;};
            grid.MouseMove+=(_,e)=>{if(grid.IsMouseCaptured)Move(e.GetPosition(grid));};
            grid.MouseLeftButtonUp+=(_,e)=>{if(grid.IsMouseCaptured)grid.ReleaseMouseCapture();e.Handled=true;};
            grid.KeyDown+=(_,e)=>{
                double step=Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)?10:1;
                if(e.Key==Key.Enter){if(done.IsEnabled)CloseFlyout(true);e.Handled=true;return;}
                if(e.Key!=Key.Right&&e.Key!=Key.Left&&e.Key!=Key.Up&&e.Key!=Key.Down)return;
                if(e.Key is Key.Left or Key.Down)step=-step;
                if(strip)h=(h+360+step)%360;
                else if(e.Key is Key.Right or Key.Left)s=Math.Clamp(s+step*.01,0,1);
                else v=Math.Clamp(v+step*.01,0,1);
                Update();e.Handled=true;
            };
        }
        Bind(area,false);Bind(hue,true);
        void Resize(object? sender,SizeChangedEventArgs? e){
            quickTitle.Visibility=narrow?Visibility.Collapsed:Visibility.Visible;
            quick.Visibility=narrow&&ActualHeight<=655?Visibility.Collapsed:Visibility.Visible;
            actions.Margin=new Thickness(0,narrow?6:16,0,0);
            area.Height=narrow?Math.Clamp(ActualHeight*.27-96,80,153):Math.Clamp(ActualHeight-346,94,182);
            area.Margin=new Thickness(10,narrow?5:13,10,6);
        }
        Resize(null,null);SizeChanged+=Resize;
        ShowPanel(body,ok=>{
            SizeChanged-=Resize;
            if(!ok){set(original);SyncValues();}
            else if(get()!=original)KeepColor(get());
            EndEdit();
        },true);
        BeginEdit();Update();area.Focus();
    }
}
