using System;using System.IO;using System.Linq;using System.Windows;using System.Windows.Controls;using System.Windows.Media;using System.Collections.Generic;using Microsoft.Win32;

namespace Miu {sealed partial class Desk {

 void PetSoundOption(){Check("petSounds","宠物点击与表情音效",()=>{
    if(!s.Bool("petSounds"))e.Pet.Sounds.Stop();
 });
    var row=new DockPanel{Margin=new Thickness(0,4,0,4)};
    var level=new Slider{Minimum=0,Maximum=100,TickFrequency=1,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true,
        Style=(Style)FindResource("personaSlider"),Value=Math.Clamp(s.Int("petVolume",85),0,100)};
    string name=WorkView.L("互动音量","Interaction volume");
    System.Windows.Automation.AutomationProperties.SetName(level,name);
    var value=Ink(level.Value+"%",13,"secondary");value.Width=46;value.TextAlignment=TextAlignment.Right;value.VerticalAlignment=VerticalAlignment.Center;
    DockPanel.SetDock(value,Dock.Right);row.Children.Add(value);row.Children.Add(level);
    level.ValueChanged+=(_,_)=>{s.S["petVolume"]=(int)level.Value;value.Text=level.Value+"%";if(level.Value==0)e.Pet.Sounds.Stop();};
    void Save(){try{s.Save();}catch(Exception ex){Error(ex);}}
    level.PreviewMouseLeftButtonUp+=(_,_)=>Save();level.LostKeyboardFocus+=(_,_)=>Save();level.PreviewKeyUp+=(_,_)=>Save();
    SettingRowR(name,row);
 }
 Action RandomStickerOptions(){
    RuleR(canvas);
    body=SegmentR(canvas,WorkView.L("桌宠随机表情","Random desktop stickers"));
    Check("tapStickers",WorkView.L("点击随机表情","Random sticker on click"),()=>e.Pet.ResetReactions());
    ComboBox interval=null;
    var note=Ink("",12,"muted");
    note.TextWrapping=TextWrapping.Wrap;
    void Explain(){
        bool active=s.Bool("idleStickers");
        int start=15<<Math.Clamp(s.Int("idleStickerRange",1),0,3);
        int minutes=Math.Clamp(s.Int("sleep",10),1,240);
        note.Text=active&&!BubbleMotion.Animate?
            WorkView.L("待机表情已暂停。请关闭「减少动效」并开启 Windows 动画效果。","Idle stickers are paused. Turn off Reduce motion and enable Windows animations."):
            active&&start>=minutes*60?
            WorkView.L($"桌宠会在 {minutes} 分钟后先休眠。请缩短待机间隔，或在「角色 → 形态与动画」延长休眠时间。",
                $"Your pet sleeps after {minutes} min, before a sticker can play. Shorten the interval or increase the sleep timer under Character → Animation."):
            active&&start*2>=minutes*60?
            WorkView.L($"桌宠会在 {minutes} 分钟后休眠。剩余时间不够播完时会跳过本次表情。",
                $"Your pet sleeps after {minutes} min. Stickers that cannot finish before then are skipped."):
            WorkView.L("只在空闲时播放，不打断工作或休眠。音量跟随互动音量。",
                "Idle stickers pause during work and sleep. Sound uses interaction volume.");
    }
    Check("idleStickers",WorkView.L("待机随机表情","Random sticker while idle"),()=>{
        interval.IsEnabled=s.Bool("idleStickers");e.Pet.ResetReactions();Explain();
    });
    var choices=new[]{15,30,60,120}.Select(x=>x+"–"+(2*x)+WorkView.L(" 秒"," sec")).ToArray();
    string label=WorkView.L("待机间隔","Idle interval");
    interval=Choice(label,choices,choices[Math.Clamp(s.Int("idleStickerRange",1),0,3)]);
    System.Windows.Automation.AutomationProperties.SetName(interval,label);
    interval.IsEnabled=s.Bool("idleStickers");
    interval.SelectionChanged+=(_,_)=>{
        if(interval.SelectedIndex<0)return;
        s.S["idleStickerRange"]=interval.SelectedIndex;s.Save();e.Pet.ResetReactions();Explain();
    };
    Check("idleStickerSounds",WorkView.L("待机表情也播放音效","Play sounds for idle stickers"),()=>{
        if(!s.Bool("idleStickerSounds"))e.Pet.Sounds.StopIdle();
    });
    body.Children.Add(note);Explain();
    return Explain;
 }
 void SettingsR(string n,bool reactions){bool grouped=n is "设置" or "模型" or "快捷键" or "高级" or "关于";settingsRows=grouped;try{if(n=="渲染与画质"){RenderPage();return;}if(n=="模型"){ModelsPage();return;}if(n=="反推指令"){InstructionPage();return;}if(n=="用量与预算"){UsagePage();return;}if(n=="迁移"){Backup();return;}if(n=="设置"){Appearance();RuleR(canvas);body=SegmentR(canvas,"桌面与窗口");Check("top","宠物保持置顶",()=>e.Pet.Topmost=s.Bool("top"));Check("snap","拖动时吸附屏幕边缘");PetSoundOption();Action explainIdle=null;Check("reduceMotion",WorkView.L("减少动效","Reduce motion"),()=>{BubbleMotion.Reduced=s.Bool("reduceMotion");s.UpdatePlan();explainIdle?.Invoke();});Check("game","全屏应用运行时隐藏宠物");Buttons(("切换鼠标穿透",()=>{e.Pet.Through(!e.Pet.Pass);Note(e.Pet.Pass?"已启用穿透；可从托盘恢复":"已恢复鼠标交互");}),("锁定或解锁位置",()=>{e.Pet.Fixed=!e.Pet.Fixed;Note(e.Pet.Fixed?"位置已锁定":"位置已解锁");}));explainIdle=RandomStickerOptions();
 if(reactions){
     var section=(FrameworkElement)body.Parent;
     section.Loaded+=(_,_)=>section.BringIntoView();
 }
 RuleR(canvas);body=SegmentR(canvas,"其他偏好");var links=new WrapPanel();body.Children.Add(links);foreach(var (t,id) in new[]{("声音与试听","声音"),("形态与动画","动画"),("通知与主动互动","主动互动")})links.Children.Add(LinkR(t,()=>Select(id)));return;}if(n=="快捷键"){Shortcuts326();return;}if(n=="存储"){Storage326();return;}if(n=="高级"){body=SegmentR(canvas,"启动行为");StartupSwitch();RuleR(canvas);
    body=SegmentR(canvas,WorkView.L("本机操作范围","Local actions"),WorkView.L("可限制 MIU 能执行的操作。文件和窗口仍以你选择的目标为准。","Limit what MIU can do. File and window actions still use the selected target."));
    string[] ids={"只读","普通操作","电脑控制","高级 Agent"};
    var limits=new System.Windows.Controls.ComboBox{ItemsSource=Words.English?new[]{"Read only","Read and open","Control selected apps and files","Include independent development tasks"}:new[]{"仅查看","查看和打开","操作所选应用与文件","包括启动独立开发任务"},SelectedIndex=System.Array.IndexOf(ids,s.Get("grantLevel")),MinHeight=36};
    System.Windows.Automation.AutomationProperties.SetName(limits,WorkView.L("本机操作范围","Local actions"));
    limits.SelectionChanged+=(_,_)=>{if(limits.SelectedIndex>=0){s.S["grantLevel"]=ids[limits.SelectedIndex];s.Save();}};
    body.Children.Add(limits);
    RuleR(canvas);body=SegmentR(canvas,"数据与恢复");Buttons(("查看配置位置",()=>ShowText("本机配置目录",s.Config)),("备份与换机",()=>Select("迁移")),("重置宠物位置…",()=>e.Dispatch("reset")));return;}AboutPage();}finally{settingsRows=false;}}

 // Read the Windows entry on display and after every click. No shadow preference is used.
 void StartupSwitch(){
  var toggle=new CheckBox{Content=Words.T("登录 Windows 时启动 MIU"),Margin=new Thickness(0,4,0,5)};
  System.Windows.Automation.AutomationProperties.SetName(toggle,toggle.Content.ToString());
  body.Children.Add(toggle);
  var info=Ink("",12,"muted");body.Children.Add(info);
  var fix=LinkR("打开 Windows 启动应用",()=>System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:startupapps"){UseShellExecute=true}));
  body.Children.Add(fix);
  void Refresh(){
   try{
    bool blocked=LoginStart.Blocked(),registered=LoginStart.Enabled();
    toggle.IsChecked=registered;
    info.Text=Words.T(blocked?"Windows 已禁用此启动项，请在系统设置中启用。":registered?"已注册，登录后自动显示桌面宠物。":"登录后不会自动启动。");
    fix.Visibility=blocked?Visibility.Visible:Visibility.Collapsed;
   }catch(Exception x){toggle.IsEnabled=false;info.Text=x.Message;}
  }
  void Activated(object o,EventArgs a)=>Refresh();
  toggle.Loaded+=(o,a)=>{Refresh();this.Activated+=Activated;};
  toggle.Unloaded+=(o,a)=>this.Activated-=Activated;
  toggle.Click+=(o,a)=>{try{LoginStart.Set(toggle.IsChecked==true);}catch(Exception x){Note(x.Message);}finally{Refresh();}};
  Refresh();
 }
 bool settingsRows;void StaticSettingR(string name,string val){var t=Ink(val,13,"secondary");SettingRowR(name,t);}void SettingRowR(string title,FrameworkElement c){var row=new Grid{Margin=new Thickness(0,3,0,5),HorizontalAlignment=HorizontalAlignment.Stretch};row.ColumnDefinitions.Add(new(){Width=new GridLength(192)});row.ColumnDefinitions.Add(new(){Width=new GridLength(1.65,GridUnitType.Star)});var lab=Ink(title,13);lab.Margin=new Thickness(0,2,15,2);row.Children.Add(lab);c.Width=double.NaN;c.MaxWidth=410;c.HorizontalAlignment=HorizontalAlignment.Stretch;var fieldHost=new Grid{MaxWidth=410,HorizontalAlignment=HorizontalAlignment.Left,Width=double.NaN};fieldHost.Children.Add(c);row.SizeChanged+=(o,k)=>fieldHost.Width=Math.Max(80,Math.Min(410,row.ActualWidth-198));Grid.SetColumn(fieldHost,1);row.Children.Add(fieldHost);body.Children.Add(row);}

}}

