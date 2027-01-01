#nullable enable
using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MiuStudio;

public partial class Studio
{
    private static Color C(string value) => (Color)ColorConverter.ConvertFromString(value);
    private static SolidColorBrush Brush(string hex) => new(C(hex));
    private Brush B(string name) => (Brush)Resources[name];
    private static LinearGradientBrush Gradient(string start,string mid,string end,double angle) =>
        new(new GradientStopCollection { new(C(start),0), new(C(mid),.52), new(C(end),1) }, angle);
    private static readonly Thickness Zero = new(0);
    private static TextBlock Text(string value, double size=15, bool bold=false, Brush? ink=null)
    {
        var text = new TextBlock { Text=value, FontSize=size, FontWeight=bold ? FontWeights.SemiBold : FontWeights.Normal,
            VerticalAlignment=VerticalAlignment.Center, TextTrimming=TextTrimming.CharacterEllipsis };
        if (ink != null) text.Foreground=ink;
        return text;
    }
    private static TextBlock Glyph(string glyph,double size=16)
    {
        var text = Text(glyph,size);
        text.FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        text.HorizontalAlignment = HorizontalAlignment.Center;
        return text;
    }
    private static StackPanel Row(params UIElement[] items)
    {
        var row=new StackPanel { Orientation=Orientation.Horizontal, VerticalAlignment=VerticalAlignment.Center };
        foreach(var item in items) row.Children.Add(item);
        return row;
    }
    private static void DockIn(DockPanel panel, UIElement item, Dock side)
    {
        DockPanel.SetDock(item,side); panel.Children.Add(item);
    }
    private static Button ButtonFor(object content, Action? action=null, string? hint=null)
    {
        var b=new Button { Content=content, VerticalAlignment=VerticalAlignment.Center, HorizontalContentAlignment=HorizontalAlignment.Center };
        if(action != null) b.Click += (_,_) => action();
        if(hint != null) { b.ToolTip=hint; AutomationProperties.SetName(b,hint); }
        return b;
    }
    private static Button Tiny(string glyph,string hint,Action action,double width=36)
    {
        var b=ButtonFor(Glyph(glyph),action,hint); b.Width=width; b.Height=34; return b;
    }
    private void Outline(Button b)
    {
        b.BorderBrush=B("edge"); b.Background=B("field"); b.Padding=new Thickness(9,4,9,4);
    }
    private void Primary(Button b)
    {
        b.Background=B("brand"); b.Foreground=B("onBrand");
        b.FontWeight=FontWeights.SemiBold; b.Height=42; b.MinWidth=98;
    }
    private Border Segment(string[] labels,int selected,Action<int> choose)
    {
        var group=new UniformGrid { Columns=labels.Length };
        for(int i=0;i<labels.Length;i++)
        {
            int index=i;
            var b=ButtonFor(labels[i],()=>choose(index));
            b.Height=33; b.FontSize=14.5;
            if(labels.Length==3&&compact){b.FontSize=13;b.Padding=new Thickness(3,4,3,4);}
            if(i==selected)
            {
                b.Background=B("active"); b.Foreground=B("brand"); b.Tag="active";
                b.FontWeight=FontWeights.SemiBold;
            }
            group.Children.Add(b);
        }
        return new Border { Background=B("segment"), CornerRadius=new CornerRadius(11), Child=group, Padding=new Thickness(3), VerticalAlignment=VerticalAlignment.Center };
    }
    private void PopupFor(FrameworkElement anchor, FrameworkElement child, Action<Popup>? init=null)
    {
        var popup=new Popup { PlacementTarget=anchor, Placement=PlacementMode.Bottom, AllowsTransparency=true, StaysOpen=false, VerticalOffset=3,
            Child=new Border { Child=child, Padding=new Thickness(6), Background=B("menu"), BorderBrush=B("edge"), BorderThickness=new Thickness(1),
                CornerRadius=new CornerRadius(12) } };
        var frame=(Border)popup.Child;
        TextElement.SetForeground(frame,B("ink"));
        TextElement.SetFontFamily(frame,FontFamily);
        TextElement.SetFontSize(frame,14);
        frame.PreviewKeyDown += (_,e) => { if(e.Key==Key.Escape){ popup.IsOpen=false; e.Handled=true; } };
        KeyboardNavigation.SetTabNavigation(frame,KeyboardNavigationMode.Cycle);
        popup.Closed += (_,_) => anchor.Focus();
        frame.Resources.MergedDictionaries.Add(Resources);
        anchor.Unloaded += Remove;
        popup.Closed += (_,_)=>anchor.Unloaded-=Remove;
        void Remove(object sender,RoutedEventArgs e)=>popup.IsOpen=false;
        init?.Invoke(popup);
        popup.IsOpen=true;
        child.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
    }
    private void MenuFor(FrameworkElement anchor,string[] values,int selected,Action<int> choose)
    {
        var menu=new StackPanel { MinWidth=Math.Max(155,anchor.ActualWidth-14) };
        PopupFor(anchor,menu,popup =>
        {
            for(int i=0;i<values.Length;i++)
            {
                int index=i;
                var b=ButtonFor(values[i],()=>{ popup.IsOpen=false; choose(index); });
                b.HorizontalContentAlignment=HorizontalAlignment.Left;
                b.Padding=new Thickness(12,6,12,6); b.Height=36;
                if(i==selected) { b.Background=B("selected"); b.Foreground=B("brand"); }
                menu.Children.Add(b);
            }
        });
    }
    private void BuildHeader()
    {
        Header.Children.Clear();
        var modes=Segment(english?["Simple","Pro"]:["简易模式","专业模式"],pro?1:0,i=>Mode(i==1,tab));
        modes.Width=narrow?172:compact?198:216;
        modes.HorizontalAlignment=HorizontalAlignment.Left;
        Header.Children.Add(modes);
        var more=Tiny("\uE712",L("更多选项","More options"),()=>{});
        more.Click+=(_,_)=>MenuFor(more,[
            View.Reduced?L("开启动效","Enable motion"):L("减少动效","Reduce motion"),
            L("放大预览   F11","Expand preview   F11"),L("复位视角   Ctrl+0","Reset camera   Ctrl+0"),
            ..(narrow?new[]{L("导入外观…","Import look…"),L("导出外观…","Export look…")}:Array.Empty<string>())
        ],-1,i=>{
            if(i==0)ToggleMotion();
            else if(i==1)OpenStage();
            else if(i==2)View.ResetCamera();
            else if(i==3)ImportSkin();
            else ExportSkin(Draft,null);
        });
        var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
        AddActions(actions);
        actions.Children.Add(VerticalRule());
        actions.Children.Add(more);Header.Children.Add(actions);
    }
    private void AddActions(StackPanel actions)
    {
        undoButton=Tiny("\uE7A7",L("撤销  Ctrl+Z","Undo  Ctrl+Z"),Undo,34);
        redoButton=Tiny("\uE7A6",L("重做  Ctrl+Y","Redo  Ctrl+Y"),Redo,34);
        actions.Children.Add(undoButton);actions.Children.Add(redoButton);
        actions.Children.Add(VerticalRule());
        var reset=narrow?Tiny("\uE777",L("恢复默认外观","Reset look"),()=>Choose(0),32)
            :ButtonFor(L("恢复默认","Reset"),()=>Choose(0),L("将草稿恢复为珍珠白，保留个人方案","Reset the draft to Porcelain and keep saved looks"));
        actions.Children.Add(reset);
        var save=ButtonFor(L("另存为","Save as"));save.Click+=(_,_)=>SaveAs();
        save.Margin=new Thickness(5,0,0,0);Outline(save);
        actions.Children.Add(save);
    }
    private Border VerticalRule()=>new(){Background=B("edge"),Width=1,Height=18,Margin=new Thickness(6,0,6,0)};
    private void ToggleMotion()
    {
        View.Reduced=!View.Reduced;
        if(pro&&tab==3)RefreshPanel();
    }
    private void SetTool(int index)
    {
        View.Tool=index;View.Motion.Cursor=default;
        if(index==1&&pro&&tab!=1)Mode(true,1);
        else BuildOverlay();
    }
    private void BuildOverlay()
    {
        Overlay.Children.Clear();Tools.Children.Clear();
        if(View.Fallback){
            zoomText=null;View.Compare=false;View.ToolTip=null;
            string notice=book.Plan.Enabled?L("显卡暂不可用 · 静态预览，正在重试","GPU unavailable · Still image, retrying"):
                L("静态预览 · 开启 3D 查看完整混搭","Still preview · Enable 3D for the full look");
            Tools.Children.Add(Text(notice,13,false,B("muted")));
            return;
        }
        var tools=Segment(english?["Edit","Light","Interact"]:[compact?"选取":"选取与旋转","调灯光","互动"],View.Tool,SetTool);
        tools.HorizontalAlignment=HorizontalAlignment.Left;
        tools.Width=compact||narrow?222:286;
        tools.ToolTip=L("点选角色部位，拖动旋转。调灯光和互动各有独立手势。","Click a part to edit. Drag to rotate, move a light or interact in the selected mode.");
        Tools.Children.Add(tools);
        var compare=ButtonFor(compact?Glyph("\uE8A1",16):Row(Glyph("\uE8A1",14),Text(L("  按住对比","  Compare"),13)),null,L("按住查看已应用外观","Hold to compare the applied look"));
        compare.AddHandler(Mouse.PreviewMouseDownEvent,new MouseButtonEventHandler((_,e)=>{if(e.ChangedButton==MouseButton.Left)View.Compare=true;}),true);
        compare.AddHandler(Mouse.PreviewMouseUpEvent,new MouseButtonEventHandler((_,_)=>View.Compare=false),true);
        compare.LostMouseCapture+=(_,_)=>View.Compare=false;
        compare.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Space)View.Compare=true;};
        compare.PreviewKeyUp+=(_,_)=>View.Compare=false;
        compare.LostKeyboardFocus+=(_,_)=>View.Compare=false;
        var expand=Tiny("\uE740",L("放大预览  F11","Expand preview  F11"),OpenStage,34);
        var side=Row(compare,VerticalRule(),expand);side.HorizontalAlignment=HorizontalAlignment.Right;Tools.Children.Add(side);
        zoomText=Text("",13);zoomText.Width=52;zoomText.TextAlignment=TextAlignment.Center;ShowZoom();
        var zoomOut=Tiny("\uE738",L("缩小","Zoom out"),()=>Zoom(-1),32);
        var zoomIn=Tiny("\uE710",L("放大","Zoom in"),()=>Zoom(1),32);
        var reset=Tiny("\uE72C",L("复位视角","Reset view"),()=>View.ResetCamera(),32);
        var row=Row(zoomOut,zoomText,zoomIn,VerticalRule(),reset);
        Overlay.Children.Add(new Border{Child=row,Background=B("float"),BorderBrush=B("rim"),BorderThickness=new Thickness(1),
            CornerRadius=new CornerRadius(19),Padding=new Thickness(5,0,5,0),Margin=new Thickness(0,0,narrow?8:0,low?5:12),
            HorizontalAlignment=narrow?HorizontalAlignment.Right:HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom});
        var action=View.Tool switch{
            0=>L("点击选取部位 · 拖动旋转","Click a part · Drag to turn"),
            1=>L("拖动调整灯光","Drag to move the light"),
            _=>View.Reduced||book.Plan.Reduce?L("点击互动 · 拖动试穿","Click or drag MIU"):
                L("点击互动 · 拖动后松手看回弹","Click to play · Drag and release")
        };
        if(book.Plan.Quality<4)action+=L(" · 预览沿用当前画质"," · Current quality");
        if(low){View.ToolTip=action;return;}
        View.ToolTip=null;
        var hint=Text(action,12,false,B("muted"));hint.Margin=new Thickness(10,5,10,5);
        Overlay.Children.Add(new Border{Background=B("float"),Child=hint,CornerRadius=new CornerRadius(8),
            HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(11,10,0,0),IsHitTestVisible=false});
    }
    Stage? stage;
    private void OpenStage()
    {
        if(stage!=null||View.Fallback||!book.Plan.Enabled)return;
        var panel=new DockPanel();
        var bar=new DockPanel{Margin=new Thickness(0,2,0,9)};
        var back=ButtonFor(L("返回编辑","Back to editing"),CloseStage);
        Outline(back);
        DockIn(bar,back,Dock.Right);
        bar.Children.Add(Text(L("0  当前草稿     1–4  切换预设     D  明暗     R  复位视角     Esc  返回",
            "0  Draft     1–4  Presets     D  Light / dark     R  Reset view     Esc  Back"),13,false,B("muted")));
        DockIn(panel,bar,Dock.Top);
        stage=new Stage(View,CloseStage);
        panel.Children.Add(stage);
        MainArea.Visibility=Visibility.Collapsed;
        Root.Children.Add(panel);
        stage.Focus();
    }
    internal void CloseStage()
    {
        if(stage==null)return;
        var current=stage;stage=null;
        Root.Children.Remove((UIElement)current.Parent);
        current.Dispose();
        MainArea.Visibility=Visibility.Visible;
        if(IsVisible)View.Focus();
    }
    private void ShowZoom(){if(zoomText!=null)zoomText.Text=$"{View.Zoom*100:0}%";}
    private void Zoom(int sign)=>View.Zoom=Math.Clamp(Math.Round(View.Zoom*10+sign*(View.Zoom>=2&&sign>0||View.Zoom>2&&sign<0?5:1))/10,.4,5);
    private void BuildGallery()
    {
        GalleryHead.Children.Clear(); Presets.Children.Clear();
        int selected=shownPreset;
        var title=Text(L("整套外观","Full looks"),16,true);
        DockIn(GalleryHead,title,Dock.Left);
        if(selected<0)
        {
            var custom=Text(L("已自定义","Custom"),13,false,B("muted"));custom.Margin=new Thickness(12,3,0,0);
            DockIn(GalleryHead,custom,Dock.Left);
        }
        if(!pro){
            var mine=ButtonFor(Row(Text(L("我的方案  ","My looks  "),14),Glyph("\uE76C",11)),()=>Mode(true,4));
            mine.Foreground=B("brand");DockIn(GalleryHead,mine,Dock.Right);
        }
        for(int i=0;i<4;i++)
        {
            int index=i;
            var body=new Grid();
            var picture=new Image { Stretch=Stretch.Uniform, Margin=narrow ? new Thickness(1) : new Thickness(0,3,0,23) };
            Thumbnail(picture,bases[i],false);
            var caption=Text(narrow||i==3 ? Names[i] : $"{Names[i]}",narrow?12:14,i==selected);
            if(narrow)
            {
                picture.Width=29; picture.Height=29;
                var line=Row(picture,caption);line.HorizontalAlignment=HorizontalAlignment.Center;
                body.Children.Add(line);
            }
            else
            {
                body.Children.Add(picture);
                caption.HorizontalAlignment=HorizontalAlignment.Center;
                caption.VerticalAlignment=VerticalAlignment.Bottom;
                caption.Margin=new Thickness(0,0,0,5);
                body.Children.Add(caption);
            }
            if(i==selected&&!narrow)
            {
                var check=Glyph("\uE73E",11);check.Foreground=B("onBrand");
                body.Children.Add(new Border { Background=B("brand"), CornerRadius=new CornerRadius(10), Width=20, Height=20, Child=check,
                    HorizontalAlignment=HorizontalAlignment.Right, VerticalAlignment=VerticalAlignment.Top, Margin=new Thickness(0,5,6,0) });
            }
            var preset=ButtonFor(body,()=>Choose(index),i==3?L("陶瓷外壳、冰晶猫耳与面罩、电影棚布光","Porcelain shell, crystal ears and visor, studio lighting"):$"{(char)('A'+i)} · {Names[i]}  ({i+1})");
            preset.VerticalAlignment=VerticalAlignment.Stretch;
            preset.VerticalContentAlignment=VerticalAlignment.Stretch;
            preset.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            preset.Padding=Zero; preset.Margin=new Thickness(narrow?3:5,0,narrow?3:5,0);
            preset.Background=dark ? Gradient("#304663","#273B56","#1F2C40",55) : Gradient("#E4ECFE","#CCDFF8","#F2F7FF",65);
            preset.BorderBrush=B(i==selected?"brand":"rim");preset.BorderThickness=new Thickness(i==selected?1.8:1);
            Presets.Children.Add(preset);
        }
    }
    private void BuildFooter()
    {
        Footer.Children.Clear();
        status=Text("",13);
        if(!narrow){
            var import=ButtonFor(Row(Glyph("\uE8B5",14),Text(L("  导入外观","  Import look"),14)),ImportSkin,L("导入 .miuskin 外观","Import .miuskin"));
            var export=ButtonFor(Row(Glyph("\uEDE1",14),Text(L("  导出外观","  Export look"),14)),()=>ExportSkin(Draft,null),L("导出 .miuskin 外观","Export .miuskin"));
            var row=Row(import,VerticalRule(),export);
            DockIn(Footer,row,Dock.Left);
        }
        applyButton=ButtonFor(L("应用外观","Apply look"),Apply,L("应用到 MIU  Ctrl+S","Apply to MIU  Ctrl+S"));
        Primary(applyButton);applyButton.Height=shortWindow?37:40;applyButton.MinWidth=narrow?90:116;
        DockIn(Footer,applyButton,Dock.Right);
        cancelButton=ButtonFor(L("撤回修改","Revert"),()=>ReplaceLook(View.Applied),
            L("放弃未应用的修改，恢复已应用外观","Discard edits and return to your applied look"));
        cancelButton.Margin=new Thickness(8,0,12,0);
        DockIn(Footer,cancelButton,Dock.Right);
        status.Margin=new Thickness(12,0,6,0);DockIn(Footer,status,Dock.Right);
    }
}
