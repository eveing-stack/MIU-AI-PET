#nullable enable
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;

namespace MiuStudio;

public partial class Studio
{
    Grid Root=null!, MainArea=null!, Header=null!, Editor=null!, Overlay=null!, Viewport=null!, Gallery=null!, Tools=null!, Flyout=null!;
    Border Inspector=null!;
    DockPanel GalleryHead=null!, Footer=null!;
    UniformGrid Presets=null!,Tabs=null!;
    StackPanel Fields=null!;
    ScrollViewer Scroller=null!;
    RowDefinition GalleryHeight=null!;
    readonly Preview Renderer=new();

    // The offline Roslyn toolchain embeds the same trusted XAML as the SDK project.
    void InitializeComponent()
    {
        HorizontalContentAlignment=HorizontalAlignment.Stretch;
        VerticalContentAlignment=VerticalAlignment.Stretch;
        Focusable=false;
        FontFamily=new FontFamily("Segoe UI Variable Text, Microsoft YaHei UI, Segoe UI");
        FontSize=14;UseLayoutRounding=true;
        TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
        using var file=typeof(Studio).Assembly.GetManifestResourceStream("Studio.xaml")!;
        Root=(Grid)XamlReader.Load(file);
        var styles=Root.Resources;Root.Resources=new ResourceDictionary();Resources=styles;
        SetResourceReference(ForegroundProperty,"ink");
        T Element<T>(string name)=>(T)Root.FindName(name);
        MainArea=Element<Grid>(nameof(MainArea)); Header=Element<Grid>(nameof(Header));
        Editor=Element<Grid>(nameof(Editor)); Overlay=Element<Grid>(nameof(Overlay)); Viewport=Element<Grid>(nameof(Viewport));
        Tools=Element<Grid>(nameof(Tools)); Flyout=Element<Grid>(nameof(Flyout)); Gallery=Element<Grid>(nameof(Gallery));
        Inspector=Element<Border>(nameof(Inspector)); GalleryHead=Element<DockPanel>(nameof(GalleryHead)); Footer=Element<DockPanel>(nameof(Footer));
        Presets=Element<UniformGrid>(nameof(Presets)); Tabs=Element<UniformGrid>(nameof(Tabs));
        Fields=Element<StackPanel>(nameof(Fields)); Scroller=Element<ScrollViewer>(nameof(Scroller));
        GalleryHeight=Element<RowDefinition>(nameof(GalleryHeight));
        Viewport.Children.Insert(0,Renderer);
        Viewport.SizeChanged+=ClipView;
        Content=Root;
    }
}
