using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Miu;

sealed partial class Desk
{
    internal void RoleR(string sub)
    {
        switch (sub)
        {
            case "人设": SlicePersona(); break;
            case "记忆": MemoryPage082(); break;
            case "动画": Animation326(); break;
            case "声音":
                var sound = SliceSections("本地声音与设备", Sound);
                canvas.Children.Add(SliceSplit(sound[0],sound[1]));
                break;
            case "主动互动": CarePage328();break;case "人格调节":Personality328Page();break;case "表情包":StickerManagement328();break;
            default: throw new ArgumentOutOfRangeException(nameof(sub),sub,"未知的角色页");
        }
    }

    Image SlicePortrait(double height)
    {
        var image = new Image { Source = Mascot(), Height = height, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Left };
        AutomationProperties.SetName(image,"MIU 角色原画");
        RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
        return image;
    }

    void SlicePersona()
    {
        var parts = SliceSections("角色档案",Persona);
        var form = (Panel)parts[0];
        // Pair the original captions and inputs, retaining every original textbox and binding.
        var rows = SliceChildren<ComboBox>(form).FirstOrDefault()?.Parent as StackPanel;
        if (rows != null)
        {
            var fields = rows.Children.Cast<UIElement>().ToArray();
            for (int i=0; i+1<fields.Length; i++)
            {
                if (fields[i] is not TextBlock label || fields[i+1] is not FrameworkElement control || control is not (Grid or ComboBox)) continue;
                var pair = new Grid { Margin=new Thickness(0,1,0,2) };
                label.VerticalAlignment=VerticalAlignment.Center;
                if(control is Grid container && container.Children[0] is TextBox field)field.TextWrapping=TextWrapping.NoWrap;
                pair.ColumnDefinitions.Add(new(){Width=new GridLength(Words.English?108:87)}); pair.ColumnDefinitions.Add(new());
                int index=rows.Children.IndexOf(label); pair.Children.Add(SliceMove(label));
                pair.Children.Add(SliceMove(control)); Grid.SetColumn(control,1);
                AutomationProperties.SetName(control is Grid g && g.Children[0] is TextBox text ? (UIElement)text : control,label.Text);
                rows.Children.Insert(index,pair); i++;
            }
        }
        var profile = new StackPanel();var heading=new DockPanel();
        var portrait=SlicePortrait(67); portrait.Margin=new Thickness(0,0,12,0);heading.Children.Add(portrait);
        var name=Ink(U.S(s.P,"name","MIU"),20,"ink",true);name.VerticalAlignment=VerticalAlignment.Center;
        name.TextWrapping=TextWrapping.NoWrap;name.TextTrimming=TextTrimming.CharacterEllipsis;
        heading.Children.Add(name);profile.Children.Add(heading);
        var nameField = SliceChildren<TextBox>(form).FirstOrDefault();
        if (nameField != null) name.SetBinding(TextBlock.TextProperty,new Binding("Text"){Source=nameField});
        profile.Children.Add(parts[1]);
        canvas.Children.Add(SliceSplit(form,profile,1.04));
    }

    void SliceAnimation()
    {
        var parts = SliceSections("桌面显示", Animation);
        var motion = new StackPanel(); var strip = SegmentR(motion,"动作样张","点击样张可让桌面伙伴预演这个动作。");
        BitmapSource atlas = null;
        try
        {
            using var file=File.OpenRead(e.Vault.Asset("assets/character/atlas.png"));
            var im = BitmapFrame.Create(file,BitmapCreateOptions.None,BitmapCacheOption.OnLoad); im.Freeze(); atlas=im;
        }
        catch(Exception ex) when(ex is IOException or NotSupportedException or UnauthorizedAccessException) { }
        var samples=new WrapPanel(); strip.Children.Add(samples);
        if (atlas?.PixelWidth>=192 && atlas.PixelHeight>=1872)
        {
            foreach(var (row,state,caption) in new[]{(0,"Idle","待机"),(3,"Greeting","招呼"),(7,"Working","工作")})
            {
                var frame=new CroppedBitmap(atlas,new Int32Rect(0,row*208,192,208)); frame.Freeze();
                var art=new Image{Source=frame,Width=70,Height=72,Stretch=Stretch.Uniform};
                RenderOptions.SetBitmapScalingMode(art,BitmapScalingMode.HighQuality);
                var stack=new StackPanel(); stack.Children.Add(art); var text=Ink(caption,12,"secondary");
                text.HorizontalAlignment=HorizontalAlignment.Center; stack.Children.Add(text);
                var b=Btn("",()=>e.Pet.Set("preview",state,12,3)); b.Style=(Style)FindResource("auxBtn"); b.Padding=new Thickness(4);
                b.Content=stack; b.ToolTip="预演"+caption; AutomationProperties.SetName(b,"预演"+caption);samples.Children.Add(b);
            }
        }
        else strip.Children.Add(Ink("原生图集不可用，仍可在下方预演桌面动作。",12,"muted"));
        motion.Children.Add(parts[1]);
        canvas.Children.Add(SliceSplit(motion,parts[0],1.4));
    }

    void SliceReminders()
    {
        var prior=body; var prefs=new StackPanel(); var schedule=new StackPanel();
        try
        {
            body=SegmentR(prefs,"工作提醒","决定 MIU 何时可以通过系统通知打扰你。");
            Check("proactive","允许 MIU 主动提醒");
            var freq=Field("工作提醒间隔（分钟）",s.Get("remindMinutes"));
            var limit=Field("每日提醒上限",s.Get("dailyReminders"));
            Buttons(("保存提醒偏好",()=>
            {
                if (!int.TryParse(freq.Text,out int minutes)||minutes<5||minutes>1440) throw new ArgumentException("提醒间隔请输入 5 到 1440 分钟。");
                if (!int.TryParse(limit.Text,out int count)||count<0||count>100) throw new ArgumentException("每日上限请输入 0 到 100 次。");
                s.S["remindMinutes"]=minutes; s.S["dailyReminders"]=count; s.Save(); Note("提醒偏好已保存");
            }));
            var info=SegmentR(schedule,"安静时段"); info.Children.Add(Ink("22:00  —  08:00",22,"ink"));
            info.Children.Add(Ink("按电脑本地时间。休息提醒与 Codex 任务结束提醒共用每日上限；设为 0 当天不再提醒。",13,"secondary"));
        }
        finally {body=prior;}
        canvas.Children.Add(SliceSplit(prefs,schedule));
    }
}
