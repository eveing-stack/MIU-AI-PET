using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using MiuStudio;
using static Miu.WorkView;

namespace Miu;

sealed partial class Desk
{
    Studio studio;
    internal void OpenStudio(int section=-1)
    {
        Select("外观工作室");
        if(page=="外观工作室"&&section>=0)studio.Mode(true,section);
    }

    void StudioPage()
    {
        s.UpdatePlan();
        var book=s.Appearance;
        if(studio==null||!studio.Uses(book))studio=new Studio(book,Words.English,dark,!BubbleMotion.Animate);
        else studio.Resume(Words.English,dark,!BubbleMotion.Animate);
        scroll.Content=studio;
    }

    void StickerHistory()
    {
        RuleR(canvas);
        var panel=new DockPanel{Margin=new Thickness(0,6,0,8)};
        canvas.Children.Add(panel);
        var book=s.Appearance;
        var mode=new ComboBox{ItemsSource=new[]{L("跟随当前外观","Use current look"),L("保留发送时外观","As sent")},
            SelectedIndex=book.KeepHistory?1:0,Height=36,Width=243,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Left};
        AutomationProperties.SetName(mode,L("历史表情外观","Sticker history appearance"));
        mode.SelectionChanged+=(_,_)=>{
            if(mode.SelectedIndex<0||book.KeepHistory==(mode.SelectedIndex==1))return;
            try{book.Save(book.Applied,book.Looks,book.Selected,book.Pro,mode.SelectedIndex==1);}
            catch(Exception ex)when(LookBook.IsInputError(ex)){mode.SelectedIndex=book.KeepHistory?1:0;Error(ex);}
        };
        DockPanel.SetDock(mode,Dock.Right);panel.Children.Add(mode);
        var info=new StackPanel{Margin=new Thickness(0,0,16,0)};
        info.Children.Add(Ink(L("历史表情","Sticker history"),16,"ink",true));
        var hint=WorkView.Text(L("选择发送时外观时，没有记录的旧消息将使用珍珠白。","With As sent, messages without a saved look use Porcelain."),13,"muted",true);
        hint.Margin=new Thickness(0,5,0,0);info.Children.Add(hint);panel.Children.Add(info);
    }

    void RenderPage()
    {
        s.UpdatePlan();
        var book=s.Appearance;
        var adapter=VideoAdapter.Current;
        string[] levels=Words.English?["Eco","Standard","High","Ultra","Cinema"]:["节能","标准","高清","极致","影院级"];
        string[] details=Words.English?["Off","Standard","High"]:["关闭","标准","精细"];
        var left=new StackPanel();var right=new StackPanel();
        var title=Ink(L("实时预览","Live preview"),17,"ink",true);title.Margin=new Thickness(0,7,0,12);left.Children.Add(title);
        var view=new MiuStudio.Preview{Book=book,Look=book.Applied,Dark=dark,Tool=2,Height=248};
        var scene=new Grid{ClipToBounds=true};
        scene.Children.Add(view);
        scene.SizeChanged+=(_,a)=>scene.Clip=new RectangleGeometry(new Rect(a.NewSize),14,14);
        left.Children.Add(scene);
        var summary=Ink("",13,"secondary");summary.Margin=new Thickness(0,10,0,2);left.Children.Add(summary);
        var jumps=new WrapPanel();left.Children.Add(jumps);
        jumps.Children.Add(LinkR(L("编辑材质","Materials"),()=>OpenStudio(0)));
        jumps.Children.Add(LinkR(L("调整光影","Lighting"),()=>OpenStudio(1)));
        jumps.Children.Add(LinkR(L("复位视角","Reset view"),view.ResetCamera));
        var reason=Ink("",12,"muted");
        var more=new StackPanel();
        void Explain(){
            var plan=book.Plan;
            view.Samples=plan.Samples;view.Reduced=plan.Reduce;view.Look=book.Applied;
            string aa=plan.Temporal?"TAA":plan.Samples+"×";
            summary.Text=!plan.Enabled?L("实时渲染已关闭，显示静态图。","Real-time 3D is off. Showing a still."):
                view.Fallback?L("暂时无法连接显卡，正在重试。","The GPU is unavailable. Retrying."):
                L($"{levels[plan.Quality]}   ·   {aa} 抗锯齿   ·   {plan.Scale:P0} 分辨率",$"{levels[plan.Quality]}   ·   {aa} AA   ·   {plan.Scale:P0} scale");
            reason.Text=L($"阴影 {details[plan.Shadows]}   ·   反射 {details[plan.Reflections]}   ·   折射 {details[plan.Refraction]}",
                $"Shadow {details[plan.Shadows]}   ·   Reflection {details[plan.Reflections]}   ·   Glass {details[plan.Refraction]}");
        }
        view.StateChanged+=Explain;
        void SavePlan(){
            try{s.UpdatePlan();s.Save();Explain();}
            catch(Exception ex){Error(ex);}
        }
        ComboBox Options(Panel host,string caption,string[] choices,int selected,Action<int> change){
            var group=new Grid{Margin=new Thickness(0,4,0,6)};
            group.ColumnDefinitions.Add(new(){Width=new GridLength(Words.English?132:104)});
            group.ColumnDefinitions.Add(new());
            var name=Ink(caption,13,"secondary");name.VerticalAlignment=VerticalAlignment.Center;group.Children.Add(name);
            var combo=new ComboBox{ItemsSource=choices,SelectedIndex=selected,MinHeight=36};
            AutomationProperties.SetName(combo,caption);
            Grid.SetColumn(combo,1);group.Children.Add(combo);host.Children.Add(group);
            combo.SelectionChanged+=(_,_)=>{if(combo.SelectedIndex>=0){change(combo.SelectedIndex);SavePlan();}};
            return combo;
        }
        void Toggle(Panel host,string key,string caption,Action apply=null){
            var parent=body;
            try{body=(StackPanel)host;Check(key,caption,()=>{apply?.Invoke();s.UpdatePlan();Explain();});}
            finally{body=parent;}
        }
        void Advanced(){
            more.Children.Clear();
            var a=new StackPanel();var b=new StackPanel();
            var p=book.Plan;
            var samples=new[]{1,2,4,8,16,0};
            Options(a,L("抗锯齿","Anti-aliasing"),[L("单采样","Single sample"),"2×","4×","8×","16×","TAA + 4×"],
                Array.IndexOf(samples,p.Temporal?0:p.Samples),i=>s.S["renderAA"]=samples[i]);
            int scale=(int)Math.Round(p.Scale*100);
            int[] scales=new[]{50,75,90,100,125,150,200,scale}.Distinct().Order().ToArray();
            Options(a,L("渲染分辨率","Render scale"),Array.ConvertAll(scales,n=>n+"%"),Array.IndexOf(scales,scale),i=>s.S["renderScale"]=scales[i]);
            void Quality(Panel panel,string key,string name,int value)=>Options(panel,name,details,value,i=>s.S[key]=i);
            Quality(a,"renderShadow",L("阴影","Shadows"),p.Shadows);
            Quality(a,"renderReflect",L("反射","Reflections"),p.Reflections);
            Quality(a,"renderRefract",L("玻璃折射","Refraction"),p.Refraction);
            Quality(b,"renderGlow",L("辉光","Glow"),p.Glow);
            Quality(b,"renderEffects",L("粒子","Particles"),p.Particles);
            var physics=new[]{0,25,50,75,100,125,150};
            Options(b,L("物理强度","Physics"),Array.ConvertAll(physics,n=>n+"%"),Array.IndexOf(physics,(int)Math.Round(p.Physics*100)),i=>s.S["renderPhysics"]=physics[i]);
            Toggle(b,"reduceMotion",L("减少动效","Reduce motion"),()=>BubbleMotion.Reduced=s.Bool("reduceMotion"));
            Toggle(b,"game",L("全屏应用运行时隐藏宠物","Hide during full-screen apps"));
            more.Children.Add(SliceSplit(a,b,1,650));
            more.Children.Add(Ink(L("切换档位会重置画质细项，工作室里的材质和灯光会保留。","Changing presets resets quality overrides and keeps your materials and lighting."),12,"muted"));
        }
        var basic=SegmentR(right,L("渲染与画质","Rendering quality"));
        Toggle(basic,"realtime3d",L("实时 3D 渲染","Real-time 3D"),()=>{e.Pet.RendererPreference();Portraits.Release();});
        var recommended=L("自动 · ","Auto · ")+levels[adapter.Recommended];
        Options(basic,L("画质档位","Quality"),new[]{recommended}.Concat(levels).ToArray(),Math.Clamp(s.Int("renderQuality",-1),-1,4)+1,
            i=>{s.ChooseQuality(i-1);Advanced();});
        int target=Math.Clamp(s.Int("fps",0),0,240);
        int[] rates=new[]{0,30,60,90,120,144,165,180,240,target}.Distinct().Order().ToArray();
        Options(basic,L("目标帧率","Frame limit"),Array.ConvertAll(rates,x=>x==0?L("跟随显示器","Follow display"):x+" FPS"),
            Array.IndexOf(rates,target),i=>s.S["fps"]=rates[i]);
        basic.Children.Add(reason);
        RuleR(right);
        var idle=SegmentR(right,L("后台与负载","Power & load"));
        Toggle(idle,"renderPower",L("待机时降低帧率","Lower FPS when idle"));
        Toggle(idle,"renderLoad",L("Blender 繁忙或显存紧张时限帧","Limit FPS under Blender or VRAM pressure"));
        Toggle(idle,"renderVariable",L("允许限帧时临时降低分辨率","Allow temporary scaling under load"));
        canvas.Children.Add(SliceSplit(left,right,1.04,678));
        RuleR(canvas);
        void Disclosure(string caption,StackPanel content,Action<bool> toggle=null){
            content.Visibility=Visibility.Collapsed;
            var b=Btn("",()=>{});
            var head=new DockPanel{LastChildFill=true};
            var chevron=Glyph("E70D",12);DockPanel.SetDock(chevron,Dock.Right);head.Children.Add(chevron);
            head.Children.Add(Ink(caption,15,"ink",true));
            b.Content=head;b.Style=(Style)FindResource("auxBtn");b.MinHeight=41;b.Padding=new Thickness(1,4,12,4);
            b.Margin=new Thickness(0,1,0,2);b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.HorizontalAlignment=HorizontalAlignment.Stretch;
            AutomationProperties.SetName(b,caption);
            b.Click+=(_,_)=>{
                bool show=content.Visibility!=Visibility.Visible;
                content.Visibility=show?Visibility.Visible:Visibility.Collapsed;
                chevron.Text=show?"\uE70E":"\uE70D";toggle?.Invoke(show);
            };
            canvas.Children.Add(b);canvas.Children.Add(content);
        }
        Advanced();Disclosure(L("高级画质","Advanced quality"),more);
        var report=new StackPanel();
        var metrics=Ink("",13,"secondary");metrics.LineHeight=24;report.Children.Add(metrics);
        var timer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromSeconds(1)};
        void Measure(){
            var pet=e.Pet;
            string cap=pet.Budget.Reason switch{
                "reduce"=>L("减少动效","Reduced motion"),"rest"=>L("休眠节能","Rest"),"load"=>L("渲染负载","Render load"),
                "vram"=>L("显存压力","VRAM pressure"),"idle"=>L("待机节能","Idle"),_=>L("正常","Normal")};
            string gpu=adapter.Name+(adapter.DedicatedMB>0?$"   ·   {adapter.DedicatedMB:N0} MB":"");
            string vram=pet.LocalMemory<0?"—":$"{pet.LocalMemory:N0} MB";
            string hz=pet.DisplayHz>1?pet.DisplayHz+" Hz":"—";
            using var proc=Process.GetCurrentProcess();
            string memory=$"{proc.WorkingSet64/1048576d:N0} MB";
            string actual=pet.IsVisible&&pet.Accelerated&&!DisplayPower.Paused?
                L($"桌面提交 {pet.PoseFPS:0.0} fps   ·   最近间隔 {pet.LastFrameMs:0.0} ms   ·   {pet.Resolution} px   ·   {cap} · {pet.Budget.Rate} fps",
                  $"Desktop submit {pet.PoseFPS:0.0} fps   ·   Last interval {pet.LastFrameMs:0.0} ms   ·   {pet.Resolution} px   ·   {cap} · {pet.Budget.Rate} fps"):
                L("桌面未在渲染","Desktop inactive");
            metrics.Text=$"{gpu}   ·   {pet.Mode}   ·   {levels[book.Plan.Quality]}   ·   {hz}\n{actual}\n"+
                L($"系统 CPU {Health.SystemCpu}   ·   GPU {Health.SystemGpu}   ·   MIU 工作集 {memory}   ·   本地显存 {vram}",
                  $"System CPU {Health.SystemCpu}   ·   GPU {Health.SystemGpu}   ·   MIU RAM {memory}   ·   Local VRAM {vram}");
        }
        report.Children.Add(Ink(L("提交帧率统计桌面绘制成功次数。最终显示帧率不可用。","Submissions count successful desktop draws. Displayed FPS unavailable."),12,"muted"));
        timer.Tick+=(_,_)=>Measure();report.Unloaded+=(_,_)=>timer.Stop();
        Disclosure(L("性能信息","Performance"),report,show=>{if(show){Measure();timer.Start();}else timer.Stop();});
        RuleR(canvas);
        var reset=LinkR(L("恢复渲染默认值","Restore rendering defaults"),()=>{
            s.ChooseQuality(-1);s.S["fps"]=0;s.S["renderPhysics"]=100;s.S["renderPower"]=true;s.S["renderLoad"]=true;
            s.S["renderVariable"]=false;s.S["realtime3d"]=true;
            s.UpdatePlan();s.Save();if(!e.Pet.Accelerated)e.Pet.RendererPreference();
            FreshR("渲染与画质");
        });
        canvas.Children.Add(reset);
        Explain();
    }
}
