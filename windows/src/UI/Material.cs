using System;using System.Windows.Input;using System.Linq;using System.Collections.Generic;using System.Windows;using System.Windows.Controls;using System.Windows.Media;using System.Windows.Shapes;using System.Windows.Media.Animation;
namespace Miu {
 static class Material {
  internal static void InstallMotion(){
    EventManager.RegisterClassHandler(typeof(TextBox),FrameworkElement.LoadedEvent,new RoutedEventHandler(EditMenu));
    EventManager.RegisterClassHandler(typeof(PasswordBox),FrameworkElement.LoadedEvent,new RoutedEventHandler(EditMenu));
    EventManager.RegisterClassHandler(typeof(CheckBox),System.Windows.Controls.Primitives.ButtonBase.ClickEvent,new RoutedEventHandler((sender,_)=>{
      var toggle=(CheckBox)sender;
      if(!BubbleMotion.Animate||toggle.Template?.FindName("cap",toggle) is not Ellipse thumb)return;
      var slide=new TranslateTransform();thumb.RenderTransform=slide;
      slide.BeginAnimation(TranslateTransform.XProperty,Move(toggle.IsChecked==true?-13:13,0,165));
    }),true);
    EventManager.RegisterClassHandler(typeof(Button),UIElement.MouseEnterEvent,new System.Windows.Input.MouseEventHandler((s,_)=>Hover((Button)s,true)),true);
    EventManager.RegisterClassHandler(typeof(Button),UIElement.MouseLeaveEvent,new System.Windows.Input.MouseEventHandler((s,_)=>Hover((Button)s,false)),true);
  }
  internal static ContextMenu Flyout(Window owner,double width=202){
    var menu=new ContextMenu{MinWidth=width,SnapsToDevicePixels=true};
    if(owner!=null){menu.Resources=owner.Resources;menu.FontFamily=owner.FontFamily;}
    menu.Opened+=(_,_)=>{
        if(!BubbleMotion.Enabled)return;
        var offset=new TranslateTransform();menu.RenderTransform=offset;
        offset.BeginAnimation(TranslateTransform.YProperty,Move(4,0,155));
        menu.BeginAnimation(UIElement.OpacityProperty,Move(.55,1,120));
    };
    return menu;
  }
  internal static MenuItem MenuAction(string name,string icon,string shortcut="",bool danger=false){
    var item=new MenuItem{Header=Words.T(name),Icon=WorkView.Icon(icon,14,danger?"danger":"secondary"),InputGestureText=shortcut};
    if(danger)item.SetResourceReference(Control.ForegroundProperty,"danger");
    System.Windows.Automation.AutomationProperties.SetName(item,Words.T(name));
    return item;
  }
  static void EditMenu(object sender,RoutedEventArgs args){
    var box=(Control)sender;
    if(box.ContextMenu!=null||box.ReadLocalValue(FrameworkElement.ContextMenuProperty)!=DependencyProperty.UnsetValue||
       Window.GetWindow(box) is not Window window||window.TryFindResource("flyoutSurface")==null)return;
    var menu=Flyout(window,210);
    void Add(string name,string icon,string shortcut,System.Windows.Input.RoutedCommand command){
        var item=MenuAction(name,icon,shortcut);
        item.CommandTarget=box;
        // A closed menu must not query the system clipboard during layout or keyboard focus changes.
        if(command==ApplicationCommands.Paste){
            menu.Opened+=(_,_)=>item.IsEnabled=command.CanExecute(null,box);
            item.Click+=(_,_)=>command.Execute(null,box);
        }else item.Command=command;
        menu.Items.Add(item);
    }
    if(box is TextBox text){
        if(!text.IsReadOnly){
            Add("撤销","\uE7A7","Ctrl+Z",ApplicationCommands.Undo);
            Add("重做","\uE7A6","Ctrl+Y",ApplicationCommands.Redo);
            menu.Items.Add(new Separator());
            Add("剪切","\uE8C6","Ctrl+X",ApplicationCommands.Cut);
        }
        Add("复制","\uE8C8","Ctrl+C",ApplicationCommands.Copy);
    }
    if(box is not TextBox {IsReadOnly:true})Add("粘贴","\uE77F","Ctrl+V",ApplicationCommands.Paste);
    menu.Items.Add(new Separator());
    Add("全选","\uE8B3","Ctrl+A",ApplicationCommands.SelectAll);
    menu.Opened+=(_,_)=>CommandManager.InvalidateRequerySuggested();
    box.ContextMenu=menu;
  }
  static DoubleAnimation Move(double start,double end,int ms)=>new(start,end,TimeSpan.FromMilliseconds(ms)){
    EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop
  };
  internal static void Glide<T>(T view,DependencyProperty property,double end,int ms) where T:DependencyObject,IAnimatable {
    double start=(double)view.GetValue(property);
    view.SetValue(property,end);
    view.BeginAnimation(property,ms>0&&BubbleMotion.Enabled&&Math.Abs(start-end)>.0001?Move(start,end,ms):null);
  }
  static void Hover(Button button,bool over){
    if(button.Template==null)return;
    int ms=over?140:185;
    if(button.Template.FindName("veil",button) is Border veil)
        Glide(veil,UIElement.OpacityProperty,over?1:0,ms);
    if(button.Template.FindName("face",button) is Border face){
        if(button.Content is not DockPanel)return;
        if(face.RenderTransform is not TranslateTransform move||move.IsFrozen)face.RenderTransform=move=new TranslateTransform();
        Glide(move,TranslateTransform.XProperty,over?2:0,ms);
        return;
    }
    if(button.Template.FindName("b",button) is not FrameworkElement border)return;
    if(border.RenderTransform is not ScaleTransform scale||scale.IsFrozen)border.RenderTransform=scale=new ScaleTransform();
    double end=over?1+Math.Min(.018,1.6/Math.Max(1,button.ActualWidth)):1;
    Glide(scale,ScaleTransform.ScaleXProperty,end,ms);Glide(scale,ScaleTransform.ScaleYProperty,end,ms);
  }
  internal static void SelectionColors(ResourceDictionary r,bool dark){
    r["dewOut"]=SystemParameters.HighContrast?SystemColors.WindowBrush:
        Grad(26,(C(dark?"#DE29588A":"#D0B4D9FF"),0),(C(dark?"#D924507B":"#CEC3E2FF"),.57),(C(dark?"#E0204470":"#CCC4D6FF"),1));
    r["dewIn"]=SystemParameters.HighContrast?SystemColors.WindowBrush:
        Grad(34,(C(dark?"#DF354A65":"#D9FFFFFF"),0),(C(dark?"#D520344F":"#CFF0F8FF"),1));
    r["dewEdge"]=Grad(85,(C(dark?"#9ECFE8FF":"#EFFFFFFF"),0),(C(dark?"#456C98C2":"#57B4D6F7"),.55),
        (C(dark?"#5E72BCFF":"#79A9CEFB"),1));
    bool contrast=SystemParameters.HighContrast;
    if(contrast)r["onBrand"]=SystemColors.HighlightTextBrush;
    r["primaryGlass"]=contrast?SystemColors.HighlightBrush:Grad(90,
        (C(dark?"#F4DAF3FF":"#F1669BFC"),0),(C(dark?"#F0B3D7FF":"#F63372EB"),.11),
        (C(dark?"#ED97C6FF":"#F5205BD6"),.36),
        (C(dark?"#EF83B4FF":"#F9194FCF"),.74),(C(dark?"#F3AEDFFF":"#F13482F0"),1));
    var light=new RadialGradientBrush(C(dark?"#9CE3FDFF":"#8166D0FF"),C("#006DCBFF")){
        Center=new Point(.20,-.22),GradientOrigin=new Point(.20,-.22),RadiusX=.58,RadiusY=.58};
    light.Freeze();
    r["primaryLight"]=contrast?Brushes.Transparent:light;
    r["primaryHover"]=contrast?Brushes.Transparent:Grad(90,(C(dark?"#50E8FCFF":"#2C85D6FF"),0),(C("#006CD9FF"),.55),(C("#376CDFFF"),1));
    r["primaryPress"]=contrast?Brushes.Transparent:B(dark?"#240F4FA3":"#29082377");
    if(!contrast&&RenderCapability.Tier>0){
        var shadow=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=7,ShadowDepth=1.5,Direction=270,
            Color=C(dark?"#0A111F":"#1A58C7"),Opacity=dark?.32:.18};
        shadow.Freeze();r["primaryShadow"]=shadow;
    }else r.Remove("primaryShadow");
    r["floatingRail"]=SystemParameters.HighContrast?SystemColors.WindowBrush:Grad(82,
        (C(dark?"#E22B3051":"#C9DFDCFF"),0),(C(dark?"#C5232C43":"#ACECF1FF"),.49),(C(dark?"#DF1C2F49":"#C8D9EDFF"),1));
    r["navInk"]=SystemParameters.HighContrast?SystemColors.HighlightTextBrush:B(dark?"#BEDAFF":"#174DBA");
    r["navHighlight"]=SystemParameters.HighContrast?SystemColors.HighlightBrush:B(dark?"#554C85DC":"#AAC4DBFF");
    var glass=Grad(85,(C(dark?"#ED3D5376":"#FAFFFFFF"),0),(C(dark?"#EA2A4066":"#D4E6F1FF"),1));
    var edge=Grad(90,(C(dark?"#568EB8F6":"#FCFFFFFF"),0),(C(dark?"#123A6294":"#5BB6D6FF"),1));
    var halo=new RadialGradientBrush();
    halo.GradientStops.Add(new GradientStop(C(dark?"#513581FF":"#337AB2FF"),0));
    halo.GradientStops.Add(new GradientStop(C(dark?"#484A91ED":"#3B86C0FF"),.64));
    halo.GradientStops.Add(new GradientStop(C(dark?"#2C76B3FF":"#2C64ABFF"),.96));
    halo.GradientStops.Add(new GradientStop(C(dark?"#758DCEFF":"#66A6CEFF"),1));halo.Freeze();
    r["thoughtSurface"]=SystemParameters.HighContrast?SystemColors.WindowBrush:Grad(15,
        (C(dark?"#F22D405E":"#F0E2F1FF"),0),(C(dark?"#F024344F":"#F4EDF5FF"),.6),(C(dark?"#F02C3453":"#F2E9EDFF"),1));
    r["thoughtEdge"]=SystemParameters.HighContrast?SystemColors.WindowTextBrush:B(dark?"#607294C6":"#5098BDEA");
    r["choiceGlass"]=SystemParameters.HighContrast?SystemColors.WindowBrush:glass;
    r["choiceEdge"]=SystemParameters.HighContrast?SystemColors.HighlightBrush:edge;
    r["homeGlass"]=contrast?SystemColors.WindowBrush:Grad(92,
        (C(dark?"#F22C374E":"#F8FFFFFF"),0),(C(dark?"#E5202B40":"#DDF4F9FF"),1));
    r["homeEdge"]=contrast?SystemColors.HighlightBrush:Grad(12,
        (C(dark?"#9092B8FF":"#8B85A7E9"),0),(C(dark?"#A286D6F7":"#9A71C3EC"),1));
    r["flyoutSurface"]=contrast?SystemColors.WindowBrush:Grad(75,
        (C(dark?"#F3273149":"#F4F6FAFF"),0),(C(dark?"#ED25344B":"#E6EBF6FF"),1));
    r["moodHalo"]=SystemParameters.HighContrast?SystemColors.HighlightBrush:halo;
  }
  public static Color C(string hex)=>(Color)ColorConverter.ConvertFromString(hex);public static SolidColorBrush B(string h){var b=new SolidColorBrush(C(h));b.Freeze();return b;}
  static Color Alpha(string x,double a){var c=C(x);c.A=(byte)Math.Clamp(a,0,255);return c;}
  static Brush Grad(double angle,params (Color c,double p)[] stops){var b=new LinearGradientBrush(stops[0].c,stops[^1].c,angle);b.GradientStops.Clear();foreach(var s in stops)b.GradientStops.Add(new GradientStop(s.c,s.p));b.Freeze();return b;}
  public static void Apply(ResourceDictionary r,bool d,double glass){string ink=d?"#EDF4FC":"#172A40",muted=d?"#9AAFC3":"#50667D",accent=d?"#A0DFFA":"#12648A";r["ink"]=B(ink);r["secondary"]=B(d?"#CBD7E4":"#324B65");r["muted"]=B(muted);r["accent"]=B(accent);r["thumb"]=B(d?"#687C8E":"#92A8BA");r["backdrop"]=Grad(25,(C(d?"#080D17":"#E5EDF4"),0),(C(d?"#111E32":"#D3E2EF"),.55),(C(d?"#152337":"#C8DCE8"),1));double a=1-glass;
  Brush glassBrush(string first,string second,double op1,double op2)=>Grad(76,(Alpha(first,op1+(255-op1)*a),0),(Alpha(second,op2+(255-op2)*a),1));r["rail"]=glassBrush(d?"#28384B":"#FCFEFF",d?"#14232F":"#EAF5FB",149,194);r["panel"]=r["rail"];r["feed"]=glassBrush(d?"#152331":"#FFFFFF",d?"#101A26":"#F1F7FC",229,239);r["overview"]=Grad(8,(Alpha(d?"#34475D":"#FFFFFF",193+55*a),0),(Alpha(d?"#24384C":"#EDF8FF",169+72*a),.53),(Alpha(d?"#39566D":"#F0FBFF",125+100*a),1));r["rim"]=Grad(63,(C(d?"#87D6E9FD":"#FAFFFFFF"),0),(C(d?"#304D657D":"#6F9CB9CC"),.42),(C(d?"#1D92AECC":"#6FB7CDD9"),.75),(C(d?"#567F9AAA":"#D9FFFFFF"),1));r["edge"]=B(d?"#42647B91":"#6086A5B7");r["button"]=glassBrush(d?"#354658":"#FFFFFF",d?"#253140":"#E3EFF7",185,165);r["well"]=B(d?"#AA111D29":"#B5F5FAFD");r["hot"]=B(d?"#506579":"#CEE7F9");r["hover"]=B(d?"#4A40596F":"#66D4E6F4");r["tint"]=B(d?"#78324960":"#B5DBECF7");r["select"]=Grad(10,(C(d?"#C03F5F77":"#E1C9E3F7"),0),(C(d?"#9C304354":"#A2ECF6FD"),1));}
  public static FrameworkElement Art(bool dark)=>new GlassLight(dark);
  public static void Fade(UIElement el,int ms=180,double start=.64){if(!BubbleMotion.Animate)return;el.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(start,1,TimeSpan.FromMilliseconds(ms)){FillBehavior=FillBehavior.Stop});}
  public static readonly Dictionary<string,string> Icons=new(){["SYSTEM"]="M2,3 L14,3 14,12 2,12 Z M5,15 L11,15",["INFO"]="M8,7 L8,13 M8,3 L8,4",["EXEC"]="M2,3 L7,8 2,13 M8,13 L15,13",["READ"]="M1,3 Q5,2 8,5 Q11,2 15,3 L15,13 Q11,12 8,15 Q5,12 1,13 Z M8,5 L8,15",["WRITE"]="M2,12 L11,3 14,6 5,15 2,15 Z M10,4 L13,7",["PATCH"]="M2,5 L11,5 M6.5,1 L6.5,9 M6,13 L15,13",["MCP"]="M2,7 L6,3 9,6 M7,10 L10,13 15,8 M5,11 L11,5",["BUILD"]="M2,5 L8,2 14,5 14,12 8,15 2,12 Z M2,5 L8,8 14,5 M8,8 L8,15",["TEST"]="M5,2 L11,2 M6,2 L6,7 2,13 Q1,15 4,15 L12,15 Q15,15 14,13 L10,7 10,2 M4,11 L12,11",["SUCCESS"]="M2,8 L6,12 14,3",["WARNING"]="M8,1 L15,14 1,14 Z M8,5 L8,9 M8,11 L8,12",["ERROR"]="M3,3 L13,13 M13,3 L3,13"};
  static string[] darks={"#BBCAE3","#B7CBDF","#A2D9FC","#8FDADE","#CBBFFF","#C4B9F8","#91D9F5","#D4BFE6","#E5C5A0","#9ADED0","#F3CD94","#FCAEB6"},lights={"#536887","#46617C","#155F91","#126D70","#624B87","#69478F","#0E6380","#735381","#85591F","#16684F","#875B0E","#A1374A"};public static bool Dark=true;public static string Tone(string k){int i=Array.IndexOf(Icons.Keys.ToArray(),k);return (Dark?darks:lights)[Math.Max(0,i)];}
 }
}

