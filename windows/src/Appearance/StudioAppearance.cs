#nullable enable
using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MiuStudio;

public partial class Studio
{
    private string[] Materials=>english?
        ["Pearl porcelain","Ice crystal","Soft porcelain","Liquid metal","Frosted glass","Titanium","Obsidian","Rose gold","Aurora","Jade"]:
        ["珍珠白陶瓷","冰晶玻璃","柔光陶瓷","液态金属","磨砂玻璃","钛金属","黑曜石","玫瑰金","极光虹彩","半透明玉石"];
    private string[] Glass=>english?["Optical glass","Ice crystal","Soft glass"]:["深蓝光学玻璃","冰晶玻璃","柔光玻璃"];
    private string[] Environments=>english?["Morning","Crystal","Film studio","Cloudy","Sunset","Moonlight","Aurora","Adaptive"]:["清晨","水晶","电影棚","阴天","日落","月光","极光","智能跟随"];
    private int MaterialId=>part==0?Draft.Shell:part==1?Draft.Visor:part==2?Draft.Ears:0;
    private string PartColor {
        get=>part switch{0=>Draft.BodyColor,1=>Draft.GlassColor,2=>Draft.EarColor,3=>Draft.EyeColor,_=>Draft.RingColor};
        set{switch(part){case 0:Draft.BodyColor=value;break;case 1:Draft.GlassColor=value;break;case 2:Draft.EarColor=value;break;case 3:Draft.EyeColor=value;break;case 4:Draft.RingColor=value;break;}}
    }
    private void Simple()
    {
        if(!narrow&&!low)Label(L("材质与颜色","Material & color"),major:true,space:4);
        var parts=Segment(Parts,part,i=>{part=i;RefreshPanel(true);});
        foreach(Button b in ((UniformGrid)parts.Child).Children){b.Padding=Zero;b.FontSize=english?12:13.5;b.Height=30;}
        Add(parts,7);
        if(part<3)Picker(false);
        if(low&&part<5)ColorInput(L("颜色","Color"),()=>PartColor,x=>PartColor=x);
        else if(part<5)Swatches();
        else PartParams(part);
        Line();
        if(!low)Label(L("光影","Lighting"),major:true,space:12);
        Picker(true);
        var direction=new DockPanel{LastChildFill=false};
        DockIn(direction,Text(L("主光方向","Key light direction"),15),Dock.Left);
        LampSwitch(direction);
        if(!low)Add(direction,shortWindow?5:11);
        Direction(low?direction:null);
        Parameter(L("亮度","Brightness"),()=>Light.Power,x=>Light.Power=x,80,0,200,enabled:()=>Light.Enabled);
    }
    private void Swatches()
    {
        string[] palette=part switch{
            1=>["#09152E","#123362","#211F52","#33182C","#0D393B"],
            3 or 4=>["#16CDFF","#628AFF","#A17BFF","#FF84BE","#30E6B4"],
            _=>["#FAFAFF","#B5DBFF","#DCC7FF","#FFD0DA","#67758B"]
        };
        var swatches=new UniformGrid{Columns=6};
        for(int i=0;i<=palette.Length;i++){
            int index=i;
            var disc=new Ellipse{Height=shortWindow?30:35,Width=shortWindow?30:35,Fill=i<palette.Length?Pearl(palette[i]):Spectrum.HueBar()};
            var rim=new Border{Child=disc,CornerRadius=new CornerRadius(26),BorderThickness=new Thickness(2),Padding=new Thickness(2)};
            var swatch=ButtonFor(rim,()=>{
                if(index==palette.Length)PickColor(Parts[part]+L("颜色"," color"),()=>PartColor,x=>PartColor=x);
                else Adjust(_=>PartColor=palette[index]);
            },i<palette.Length?palette[i]:L("自定义颜色","Custom color"));
            swatch.Padding=Zero;
            sync.Add(()=>rim.BorderBrush=(index<palette.Length?PartColor==palette[index]:!palette.Contains(PartColor))?B("brand"):null);
            swatches.Children.Add(swatch);
        }
        Add(swatches,shortWindow?8:12);
        ColorInput(L("颜色","Color"),()=>PartColor,x=>PartColor=x);
    }
    private void Picker(bool lights)
    {
        var content=new DockPanel();
        DockIn(content,Glyph("\uE70D",12),Dock.Right);
        var icon=new Border{Width=lights?48:29,Height=29,CornerRadius=new CornerRadius(lights?6:16),Margin=new Thickness(2,0,12,0)};
        DockIn(content,icon,Dock.Left);
        var title=Text("",15.5);content.Children.Add(title);
        var choose=ButtonFor(content,()=>Choices(lights),lights?L("选择光影","Choose lighting"):L("选择材质","Choose material"));
        Outline(choose);choose.HorizontalContentAlignment=HorizontalAlignment.Stretch;choose.Height=shortWindow?40:45;
        string? shown=null;
        sync.Add(()=>{
            if(lights){
                var index=Draft.LightingIndex();
                var name=index<0?(Draft.Map!=""?L("自定义环境","Local environment"):L("自定义光影","Custom lighting")):Environments[index];
                if(name==shown)return;
                shown=name;title.Text=low&&!pro?L("光影 · ","Lighting · ")+name:name;
                icon.Background=index switch{
                    1=>Gradient("#3BAAEE","#E0FAFF","#98BCF2",72),
                    2=>Gradient("#FFAF6A","#595A8B","#3077CF",12),
                    3=>Gradient("#8C95AD","#E4EFFF","#ABBACC",90),
                    4=>Gradient("#F8BB62","#FF8E6D","#8B6695",45),
                    5=>Gradient("#494979","#2A4274","#8CC9FF",35),
                    6=>Gradient("#A185F2","#6CE1DC","#486BA7",60),
                    7=>Gradient("#5E72AE","#FFF6D8","#F5AD7A",45),
                    _=>Gradient("#719EFF","#FCEAD7","#93B7EF",90)
                };
            }else if(PartColor!=shown){
                title.Text=(part==1?Glass:Materials)[MaterialId];
                icon.Background=Pearl(PartColor);shown=PartColor;
            }
        });
        Add(choose,shortWindow?7:10);
    }
    private void Choices(bool lights)
    {
        var box=new StackPanel();
        box.Children.Add(PanelTitle(lights?L("选择光影","Choose lighting"):Parts[part]+L("材质"," material")));
        var grid=new UniformGrid{Columns=3,Margin=new Thickness(-4,11,-4,8)};
        var labels=lights?Environments:part==1?Glass:Materials;
        int[] ids=lights?[0,3,4,5,6,2,1,7]:part==1?[0,1,2]:Look.Materials;
        foreach(int id in ids){
            var look=Draft.Copy();
            if(lights)look.UseLighting(id);else look.UsePart(part,id);
            var selected=id==(lights?Draft.LightingIndex():MaterialId);
            var content=new StackPanel();
            var image=new Image{Height=77,Stretch=Stretch.Uniform};
            Thumbnail(image,look,false);content.Children.Add(image);
            var caption=Text(labels[id],english?12.5:14,selected,B(selected?"brand":"ink"));
            caption.HorizontalAlignment=HorizontalAlignment.Center;
            content.Children.Add(caption);
            var b=ButtonFor(content,()=>{
                CloseFlyout(false);ReplaceLook(look);
            },labels[id]);
            Outline(b);b.Padding=new Thickness(1,3,1,7);b.Margin=new Thickness(4);
            if(selected){b.BorderBrush=B("brand");b.Background=B("selected");}
            grid.Children.Add(b);
        }
        box.Children.Add(grid);
        var edit=ButtonFor(lights?L("自定义光影","Edit lighting"):L("自定义材质","Edit material"),()=>{CloseFlyout(false);Mode(true,lights?1:0);});
        Outline(edit);edit.Height=38;box.Children.Add(edit);
        ShowPanel(box,_=>{},true,395);
    }
    private void Material()
    {
        if(narrow){
            var selector=Segment(Parts,part,SelectPart);
            foreach(Button item in ((UniformGrid)selector.Child).Children)item.Padding=Zero;
            Add(selector,6);
        }else PartIcons();
        if(part<3)Picker(false);
        if(!narrow){
            Line();
            Label(Parts[part]+L("参数"," settings"),()=>{
                Adjust(l=>l.UsePart(part,MaterialId));RefreshPanel(true);
            });
        }
        PartParams(part);
    }
    private void PartIcons()
    {
        Label(L("编辑部位","Edit part"),space:10);
        var parts=new UniformGrid {Columns=6,Margin=new Thickness(-3,8,-3,0)};
        string[] forms=[
            "M 1,22 C 1,-5 45,-5 45,22 Q 45,27 23,27 Q 1,27 1,22 Z",
            "M 1,17 C 1,0 20,-2 32,3 C 49,10 51,28 23,28 C 10,28 1,25 1,17 Z",
            "M 1,25 Q -1,-1 5,1 Q 15,5 18,15 Q 7,19 1,25 Z M 45,25 Q 47,-1 41,1 Q 31,5 28,15 Q 39,19 45,25 Z",
            "M 10,4 A 5,8 0 1 1 9.99,4 Z M 35,4 A 5,8 0 1 1 34.99,4 Z",
            "M 1,22 C 7,-5 39,-5 45,22 L 43,22 C 35,-2 9,-2 3,22 Z",
            "M 0,22 A 23,6 0 1 0 46,22 A 23,6 0 1 0 0,22 Z"
        ];
        string[] hues=["#E9EAF5","#1F2D48","#ECEEF9","#8EACD3","#7DDEFF","#7086A7"];
        for(int i=0;i<Parts.Length;i++)
        {
            int index=i;
            var surface=new Path { Data=Geometry.Parse(forms[i]), Width=36, Height=i==3?17:24, Stretch=Stretch.Uniform, Fill=Pearl(hues[i]),
                Stroke=Brush(i==4?"#51BDFF":"#859ABF"),StrokeThickness=.65 };
            var box=new Border { Child=surface,Height=49,CornerRadius=new CornerRadius(8),Background=B(i==part?"selected":"field"),
                BorderBrush=B(i==part?"brand":"edge"),BorderThickness=new Thickness(.8) };
            var caption=Text(Parts[i],english?11.8:13.5,i==part);caption.HorizontalAlignment=HorizontalAlignment.Center;caption.Margin=new Thickness(0,3,0,0);
            var column=new StackPanel();column.Children.Add(box);column.Children.Add(caption);
            var b=ButtonFor(column,()=>Part(index),Parts[i]); b.Padding=Zero;b.Margin=new Thickness(3,0,3,0);
            b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            parts.Children.Add(b);
        }
        Fields.Children.Add(parts);
    }
    private void PartParams(int index)
    {
        var l=index<3?Look.Material(MaterialId):bases[0];
        switch(index){
            case 0:
                ColorInput(L("基础色","Base color"),()=>Draft.BodyColor,x=>Draft.BodyColor=x);
                Parameter(L("金属度","Metallic"),()=>Draft.Metal,x=>Draft.Metal=x,l.Metal);
                Parameter(L("粗糙度","Roughness"),()=>Draft.Roughness,x=>Draft.Roughness=x,l.Roughness);
                Parameter(L("透明度","Transparency"),()=>Draft.Transparency,x=>Draft.Transparency=x,l.Transparency);
                Parameter(L("珠光","Pearlescence"),()=>Draft.Pearl,x=>Draft.Pearl=x,l.Pearl);
                Parameter(L("清漆强度","Clearcoat"),()=>Draft.Coat,x=>Draft.Coat=x,l.Coat);
                if(Look.IsGlass(Draft.Shell)){
                    Parameter(L("壳体厚度","Thickness"),()=>Draft.ShellDepth,x=>Draft.ShellDepth=x,l.ShellDepth,.5,8," mm",.1);
                    Parameter(L("折射率","Refraction"),()=>Draft.ShellIor,x=>Draft.ShellIor=x,l.ShellIor,1,2.4,"",.01);
                    Parameter(L("色散","Dispersion"),()=>Draft.ShellDispersion,x=>Draft.ShellDispersion=x,l.ShellDispersion);
                    Parameter(L("透光度","Transmission"),()=>Draft.ShellTransmission,x=>Draft.ShellTransmission=x,l.ShellTransmission);
                }
                break;
            case 1:
                ColorInput(L("玻璃色调","Tint"),()=>Draft.GlassColor,x=>Draft.GlassColor=x);
                Parameter(L("厚度","Thickness"),()=>Draft.Thickness,x=>Draft.Thickness=x,l.Thickness,.5,6," mm",.1);
                Parameter(L("折射率","Refraction"),()=>Draft.Ior,x=>Draft.Ior=x,l.Ior,1,2.4,"",.01);
                Parameter(L("粗糙度","Roughness"),()=>Draft.Frost,x=>Draft.Frost=x,l.Frost);
                Parameter(L("反射强度","Reflection"),()=>Draft.Reflection,x=>Draft.Reflection=x,l.Reflection);
                Parameter(L("色散","Dispersion"),()=>Draft.Dispersion,x=>Draft.Dispersion=x,l.Dispersion);
                Parameter(L("透光度","Transmission"),()=>Draft.Clarity,x=>Draft.Clarity=x,l.Clarity);
                break;
            case 2:
                ColorInput(L("外层颜色","Outer color"),()=>Draft.EarColor,x=>Draft.EarColor=x);
                ColorInput(L("内部发光","Inner color"),()=>Draft.EarLightColor,x=>Draft.EarLightColor=x);
                Parameter(L("发光亮度","Inner glow"),()=>Draft.EarGlow,x=>Draft.EarGlow=x,l.EarGlow,0,200);
                Parameter(L("透光度","Transmission"),()=>Draft.Transmission,x=>Draft.Transmission=x,l.Transmission);
                Parameter(L("粗糙度","Roughness"),()=>Draft.EarRoughness,x=>Draft.EarRoughness=x,l.EarRoughness);
                if(Look.IsGlass(Draft.Ears)){
                    Parameter(L("猫耳厚度","Thickness"),()=>Draft.EarDepth,x=>Draft.EarDepth=x,l.EarDepth,.5,5," mm",.1);
                    Parameter(L("折射率","Refraction"),()=>Draft.EarIor,x=>Draft.EarIor=x,l.EarIor,1,2.4,"",.01);
                    Parameter(L("色散","Dispersion"),()=>Draft.EarDispersion,x=>Draft.EarDispersion=x,l.EarDispersion);
                }
                break;
            case 3:
                ColorInput(L("主色","Color"),()=>Draft.EyeColor,x=>Draft.EyeColor=x);
                ColorInput(L("渐变色","Gradient"),()=>Draft.EyeGradient,x=>Draft.EyeGradient=x);
                Parameter(L("亮度","Brightness"),()=>Draft.EyePower,x=>Draft.EyePower=x,l.EyePower,0,200);
                Parameter(L("辉光强度","Glow"),()=>Draft.EyeGlow,x=>Draft.EyeGlow=x,l.EyeGlow,0,200);
                Parameter(L("辉光范围","Radius"),()=>Draft.HaloRadius,x=>Draft.HaloRadius=x,l.HaloRadius,20,200);
                break;
            case 4:
                ColorInput(L("颜色","Color"),()=>Draft.RingColor,x=>Draft.RingColor=x);
                Parameter(L("亮度","Brightness"),()=>Draft.RingPower,x=>Draft.RingPower=x,l.RingPower,0,200);
                Parameter(L("呼吸强度","Pulse depth"),()=>Draft.RingPulse,x=>Draft.RingPulse=x,l.RingPulse);
                Parameter(L("呼吸速度","Pulse speed"),()=>Draft.RingSpeed,x=>Draft.RingSpeed=x,l.RingSpeed);
                break;
            case 5:
                Parameter(L("浓度","Density"),()=>Draft.ShadePower,x=>Draft.ShadePower=x,l.ShadePower);
                Parameter(L("柔和度","Softness"),()=>Draft.ShadeSoft,x=>Draft.ShadeSoft=x,l.ShadeSoft);
                Parameter(L("大小","Size"),()=>Draft.ShadeSize,x=>Draft.ShadeSize=x,l.ShadeSize,20,200);
                break;
        }
    }
    private CheckBox Switch(string name,Func<bool> get,Action<bool> set)
    {
        var control=new CheckBox { Style=(Style)Resources["toggle"], ToolTip=name };
        AutomationProperties.SetName(control,name);
        sync.Add(()=>control.IsChecked=get());
        control.Click+=(_,_)=>Adjust(_=>set(control.IsChecked==true));
        return control;
    }
    private void LampSwitch(DockPanel heading)
    {
        var button=Switch(L("开关当前光源","Toggle this light"),()=>Light.Enabled,x=>Light.Enabled=x);
        var off=Text(L("已关闭","Off"),13,false,B("muted"));
        sync.Add(()=>off.Visibility=Light.Enabled?Visibility.Collapsed:Visibility.Visible);
        button.Margin=new Thickness(6,0,0,0);
        DockIn(heading,button,Dock.Left);
        DockIn(heading,off,Dock.Left);
    }
    private void Lighting()
    {
        Picker(true);
        Add(Segment(english?["Key","Fill","Rim"]:["主光","补光","轮廓光"],View.LightIndex,i=>{
            View.LightIndex=i;if(View.Solo>=0)View.Solo=i;RefreshPanel(true);
        }),12);
        Label(L("光照方向","Light direction"),ResetDirection);
        Direction();
        Line();
        var heading=new DockPanel {LastChildFill=false};
        string lamp=View.LightIndex switch{0=>L("主光参数","Key light"),1=>L("补光参数","Fill light"),_=>L("轮廓光参数","Rim light")};
        DockIn(heading,Text(lamp,17,true),Dock.Left);
        LampSwitch(heading);
        var solo=ButtonFor("",()=>{View.Solo=View.Solo<0?View.LightIndex:-1;SyncValues();},L("只在预览中单独显示这盏灯","Preview only this lamp"));
        Outline(solo);solo.FontSize=13;
        sync.Add(()=>{
            solo.Content=View.Solo<0?L("单独预览","Solo"):L("显示全部","All lights");
            solo.Foreground=B(View.Solo<0?"muted":"brand");
            solo.Tag=View.Solo<0?null:"active";
        });
        DockIn(heading,solo,Dock.Right);Add(heading,9);
        var basis=bases[0].Lights[View.LightIndex];
        Parameter(L("强度","Intensity"),()=>Light.Power,x=>Light.Power=x,basis.Power,0,200,enabled:()=>Light.Enabled);
        Add(Segment(english?["Temperature","Color"]:["色温","自定颜色"],Light.UseTint?1:0,i=>{
            Adjust(_=>Light.UseTint=i==1);RefreshPanel(true);
        }),5);
        if(Light.UseTint)ColorInput(L("灯光颜色","Light tint"),()=>Light.Tint,x=>Light.Tint=x);
        else Parameter(L("色温","Temperature"),()=>Light.Kelvin,x=>Light.Kelvin=x,basis.Kelvin,2000,12000," K",50);
        Parameter(L("柔和度","Softness"),()=>Light.Soft,x=>Light.Soft=x,basis.Soft);
        Line();
        Label(L("反射与辉光","Reflections & bloom"),()=>{Adjust(l=>{l.UseReflection=l.UseBloom=true;l.Shine=l.Bloom=100;});RefreshPanel(true);});
        void Toggle(string name,Func<bool> get,Action<bool> set){
            var row=new DockPanel();
            DockIn(row,Switch(name,get,set),Dock.Right);
            row.Children.Add(Text(name));Add(row,5);
        }
        Toggle(L("环境反射","Reflection"),()=>Draft.UseReflection,x=>Draft.UseReflection=x);
        Parameter(L("反射强度","Reflection"),()=>Draft.Shine,x=>Draft.Shine=x,100,0,200,enabled:()=>Draft.UseReflection);
        Toggle(L("全局辉光","Bloom"),()=>Draft.UseBloom,x=>Draft.UseBloom=x);
        Parameter(L("辉光强度","Bloom level"),()=>Draft.Bloom,x=>Draft.Bloom=x,100,0,200,enabled:()=>Draft.UseBloom);
        Line();
        Label(L("环境照明","Environment"),()=>{Adjust(l=>{l.Map="";l.Smart=l.Aurora=false;l.Ambient=40;l.Environment=100;l.Rotation=0;});RefreshPanel(true);});
        Parameter(L("环境光","Ambient"),()=>Draft.Ambient,x=>Draft.Ambient=x,40,0,200);
        Parameter(L("环境亮度","Brightness"),()=>Draft.Environment,x=>Draft.Environment=x,100,0,200);
        Parameter(L("环境旋转","Rotation"),()=>Draft.Rotation,x=>Draft.Rotation=x,0,0,360,"°",1);
        EnvironmentControls();
    }
    private void ResetDirection()
    {
        var basis=bases[0].Lights[View.LightIndex];
        SetLight(basis.Az,basis.El);
    }
    private void Direction(DockPanel? heading=null)
    {
        var row=new DockPanel();
        var orb=Orb();
        if(heading!=null)orb.LayoutTransform=new ScaleTransform(.63,.63);
        else if(shortWindow&&!narrow)orb.LayoutTransform=new ScaleTransform(.79,.79);
        else if(!pro&&!narrow)orb.Margin=new Thickness(8,7,9,8);
        DockIn(row,orb,Dock.Left);
        var entries=new StackPanel { VerticalAlignment=VerticalAlignment.Center, Margin=new Thickness(12,0,3,0) };
        row.Children.Add(entries);
        if(pro)
        {
            void Angle(string label,Func<double> get,Action<double> set,int min,int max)
            {
                var line=new DockPanel { Margin=new Thickness(0,5,0,0) };
                var value=Number(label,get,set,min,max,"°",1);value.Width=78;
                DockIn(line,value,Dock.Right); line.Children.Add(Text(label,14.5));entries.Children.Add(line);
                var slider=ScaleControl(label,get,set,min,max,1);
                slider.Height=27;entries.Children.Add(slider);
            }
            Angle(L("水平角","Azimuth"),()=>Light.Az,x=>Light.Az=x,0,360);
            Angle(L("仰角","Elevation"),()=>Light.El,x=>Light.El=x,-90,90);
            var side=Text("",12.5,false,B("muted"));
            side.ToolTip=L("正面为 0°，右 90°，背面 180°，左 270°。Shift + 单击球面定位背光。",
                "Front 0°, right 90°, back 180°, left 270°. Shift-click the sphere to aim from behind.");
            string[] names=english?["Front","Front right","Right","Back right","Back","Back left","Left","Front left"]:
                    ["正前方","右前方","右侧","右后方","正后方","左后方","左侧","左前方"];
            sync.Add(()=>{
                double a=(Light.Az+22.5)%360;
                string direction=Math.Abs(Light.El)>89.5?(Light.El>0?L("正上方","Above"):L("正下方","Below")):names[(int)(a/45)];
                side.Text=direction+L("  ·  正面为 0°","  ·  Front at 0°");
            });
            entries.Children.Add(side);
        }
        else
        {
            if(heading!=null){heading.Margin=new Thickness(0,0,0,6);entries.Children.Add(heading);}
            var shortcut=new DockPanel();
            DockIn(shortcut,Tiny("\uE72C",L("复位光照","Reset light"),ResetDirection),Dock.Right);
            var b=ButtonFor("");Outline(b);b.FontSize=14;
            shortcut.Children.Add(b);
            string[] labels=english?["Front","Upper left","Upper right","Back","Custom"]:["正面","左上方","右上方","逆光","自定义"];
            (double az,double el)[] directions=[(0,0),(315,35),(45,35),(180,22)];
            int position=-1;
            var degrees=Text("",13,false,B("muted"));degrees.Margin=new Thickness(4,10,0,0);
            sync.Add(()=>
            {
                int next=Array.FindIndex(directions,p=>p.az==Light.Az&&p.el==Light.El);
                if(position!=next||b.Content is string) b.Content=Row(Text(labels[next<0?4:next]+"  ",14),Glyph("\uE70D",11));
                position=next;
                degrees.Text=$"{Light.Az:0}°   /   {Light.El:0}°";
            });
            b.Click+=(_,_)=>MenuFor(b,labels[..4],position,i=>SetLight(directions[i].az,directions[i].el));
            entries.Children.Add(shortcut);entries.Children.Add(degrees);
        }
        Add(row,4);
    }
}
