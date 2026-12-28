using System;
using System.Windows;
using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using PathShape=System.Windows.Shapes.Path;

namespace Miu;

sealed partial class Desk {
    const string StudioEmail="0399199@gmail.com";
    internal Func<Task<GitHubRelease>> QueryRelease=GitHubRelease.Fetch;
    GitHubRelease available;
    bool checking,remindLater;
    string checkMessage="";
    DateTime? checkedAt;
    Button updateBadge;
    Action refreshRelease;
    bool CheckOnStart=>!string.Equals(s.Get("checkForUpdates"),"false",StringComparison.OrdinalIgnoreCase);

    void AddUpdateBadge(DockPanel rail){
        updateBadge=Btn("",()=>Select("关于"));
        updateBadge.SetResourceReference(StyleProperty,"auxBtn");
        updateBadge.SetResourceReference(Control.ForegroundProperty,"brand");
        updateBadge.Visibility=Visibility.Collapsed;
        DockPanel.SetDock(updateBadge,Dock.Bottom);rail.Children.Add(updateBadge);
        RefreshBadge();
    }

    void RefreshBadge(){
        if(updateBadge==null)return;
        updateBadge.Visibility=available!=null&&!remindLater?Visibility.Visible:Visibility.Collapsed;
        if(available==null)return;
        var label=WorkView.L($"更新至 V{available.Version}",$"Update to V{available.Version}");
        updateBadge.Content=label;AutomationProperties.SetName(updateBadge,label);
    }

    internal async void CheckAfterStartup(){
        if(!CheckOnStart)return;
        await Task.Delay(8000);
        if(!e.Shutting&&CheckOnStart&&!checking&&checkMessage.Length==0)await CheckRelease(true);
    }
    async Task CheckRelease(bool background=false){
        if(checking)return;
        checking=true;
        refreshRelease?.Invoke();
        try{
            var release=await QueryRelease();
            if(e.Shutting||background&&!CheckOnStart)return;
            checkedAt=DateTime.Now;
            available=release?.IsNewer==true?release:null;
            remindLater=false;
            checkMessage=available!=null?"发现新版本":release==null?"暂未发布 Windows 正式版。":"当前已是最新版本。";
        }catch(Exception ex)when(ex is HttpRequestException or OperationCanceledException or JsonException){
            if(background&&(refreshRelease==null||!CheckOnStart))return;
            available=null;checkedAt=null;remindLater=false;
            checkMessage=ex is JsonException?"更新信息格式异常，请查看 GitHub 发布页。":"暂时无法连接 GitHub，请稍后重试。";
        }finally{
            checking=false;
            if(!e.Shutting){RefreshBadge();refreshRelease?.Invoke();}
        }
    }
    void ReleaseControls(StackPanel content,Button check,Action<string> open){
        var toggle=new CheckBox{Content=WorkView.L("启动时检查更新","Check for updates on startup"),IsChecked=CheckOnStart,
            Margin=new Thickness(0,0,0,10),ToolTip=WorkView.L("仅向 GitHub 查询 Windows 正式版，不会自动安装。","Checks GitHub for stable Windows releases. Nothing is installed automatically.")};
        toggle.Click+=(_,_)=>{
            bool prior=CheckOnStart;
            try{s.S["checkForUpdates"]=toggle.IsChecked==true;s.Save();}
            catch(Exception ex){s.S["checkForUpdates"]=prior;toggle.IsChecked=prior;Error(ex);}
        };
        content.Children.Add(toggle);
        var panel=new StackPanel();
        var status=new DockPanel();panel.Children.Add(status);
        var icon=WorkView.Icon("",16,"brand");icon.Margin=new Thickness(0,0,9,0);status.Children.Add(icon);
        var time=Ink("",12,"secondary");time.VerticalAlignment=VerticalAlignment.Center;
        time.Margin=new Thickness(10,0,0,0);DockPanel.SetDock(time,Dock.Right);status.Children.Add(time);
        var title=Ink("",14,"ink",true);title.TextWrapping=TextWrapping.Wrap;
        AutomationProperties.SetLiveSetting(title,AutomationLiveSetting.Polite);status.Children.Add(title);
        var notes=Ink("",13,"secondary");notes.TextWrapping=TextWrapping.Wrap;
        notes.Margin=new Thickness(0,6,0,8);panel.Children.Add(notes);
        var actions=new WrapPanel();panel.Children.Add(actions);
        var download=WorkView.Command(s.Portable?WorkView.L("下载便携包","Download ZIP"):WorkView.L("下载更新","Download update"),
            "\uE896",()=>open(available.DownloadUrl(s.Portable)),"primaryBtn");
        actions.Children.Add(download);
        actions.Children.Add(WorkView.Command(WorkView.L("查看更新说明","Release notes"),"\uE8A5",()=>open(available.NotesUrl)));
        actions.Children.Add(WorkView.Command(WorkView.L("稍后提醒","Remind me later"),null,()=>{remindLater=true;RefreshBadge();refreshRelease?.Invoke();}));
        var box=WorkView.Pane(panel,14);box.Margin=new Thickness(0,0,0,14);content.Children.Add(box);
        void Refresh(){
            check.IsEnabled=!checking;
            bool show=!checking&&available!=null&&!remindLater;
            box.Visibility=checking||checkMessage.Length!=0?Visibility.Visible:Visibility.Collapsed;
            notes.Visibility=actions.Visibility=show?Visibility.Visible:Visibility.Collapsed;
            title.Text=checking?Words.T("正在检查更新…"):remindLater&&available!=null?Words.T("下次启动时再提醒。"):Words.T(checkMessage);
            icon.Text=checking?"\uE72C":show?"\uE895":checkMessage=="当前已是最新版本。"?"\uE73E":"\uE946";
            time.Visibility=!checking&&checkedAt.HasValue?Visibility.Visible:Visibility.Collapsed;
            time.Text=checkedAt is DateTime at?WorkView.L($"检查于 {at:MM-dd HH:mm}",$"Checked {at:MM-dd HH:mm}"):"";
            check.SetResourceReference(StyleProperty,show?"auxBtn":"primaryBtn");
            if(!checking&&box.IsVisible)Enter(box);
            if(!show)return;
            title.Text+="   V"+available.Version;
            notes.Text=Words.English?available.English:available.Chinese;
            if(notes.Text.Length==0)notes.Visibility=Visibility.Collapsed;
        }
        refreshRelease=Refresh;Refresh();
        content.Unloaded+=(_,_)=>{if(refreshRelease==Refresh)refreshRelease=null;};
    }

    internal static FrameworkElement EveingMark(Brush color=null){
        var canvas=new Canvas{Width=326,Height=52};
        var lettering=new PathShape{
            Data=Geometry.Parse(
                "M49,5 H5 V47 H49 M5,25 H43 "+
                "M60,4 L82,47 H86 L108,4 "+
                "M169,5 H125 V47 H169 M125,25 H163 "+
                "M187,2 V50 M211,50 V5 H213 L253,47 H255 V2 "+
                "M322,5 H299 C282,5 277,13 277,26 C277,40 284,47 299,47 H320 V27 H298"),
            StrokeThickness=6,StrokeLineJoin=PenLineJoin.Miter,SnapsToDevicePixels=false
        };
        if(color==null)lettering.SetResourceReference(PathShape.StrokeProperty,"ink");else lettering.Stroke=color;
        canvas.Children.Add(lettering);
        var mark=new Viewbox{Child=canvas,Width=204,Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Left};
        AutomationProperties.SetName(mark,"EVEING");
        return mark;
    }

    void AboutPage(){
        var content=SegmentR(canvas,"");
        var intro=new DockPanel{Margin=new Thickness(0,4,0,18)};
        content.Children.Add(intro);
        var feedback=Ink("",12,"secondary");feedback.Visibility=Visibility.Collapsed;
        void Notice(string value){feedback.Text=Words.T(value);feedback.Visibility=Visibility.Visible;}
        void Open(string url){
            try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
            catch(Exception){Notice(WorkView.L("无法打开浏览器。请复制 GitHub 地址后再试。","Could not open a browser. Copy the GitHub address and try again."));}
        }
        var check=Btn("检查更新",()=>_=CheckRelease());
        check.VerticalAlignment=VerticalAlignment.Center;
        AutomationProperties.SetName(check,Words.T("检查更新"));
        var actions=new WrapPanel{VerticalAlignment=VerticalAlignment.Center};
        var replay=Btn("",PlayWelcome);
        var play=new StackPanel{Orientation=Orientation.Horizontal};
        var triangle=Glyph("E768",13);triangle.Margin=new Thickness(0,0,7,0);
        var label=Ink("重播欢迎动画",13);label.Margin=new Thickness(0,0,0,2);
        play.Children.Add(triangle);play.Children.Add(label);replay.Content=play;
        AutomationProperties.SetName(replay,Words.T("重播欢迎动画"));
        actions.Children.Add(replay);actions.Children.Add(check);
        DockPanel.SetDock(actions,Dock.Right);intro.Children.Add(actions);
        var product=new StackPanel();
        product.Children.Add(Ink("MIU AI PET",22,"ink",true));
        product.Children.Add(Ink("V"+Program.Version+"   ·   Windows 11 x64   ·   "+Words.T(s.Portable?"便携模式":"当前用户安装"),13,"secondary"));
        intro.Children.Add(product);
        ReleaseControls(content,check,Open);
        feedback.Margin=new Thickness(0,0,0,13);content.Children.Add(feedback);

        var studio=new StackPanel();
        var card=new Border{CornerRadius=new CornerRadius(19),Padding=new Thickness(24,18,24,15),
            BorderThickness=new Thickness(1),Child=studio};
        card.SetResourceReference(Border.BackgroundProperty,"field");
        card.SetResourceReference(Border.BorderBrushProperty,"hair");
        AutomationProperties.SetName(card,Words.English?"EVEING copyright":"EVEING 版权信息");
        content.Children.Add(card);
        var hero=new DockPanel();studio.Children.Add(hero);
        var face=welcomePortrait=new Image{Width=132,Height=132,Margin=new Thickness(8,0,0,0)};
        e.Visibility.Mirror(face);
        RenderOptions.SetBitmapScalingMode(face,BitmapScalingMode.HighQuality);
        DockPanel.SetDock(face,Dock.Right);hero.Children.Add(face);
        var signature=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        signature.Children.Add(EveingMark());
        var credit=Ink("© 2026 EVEING",13,"secondary");
        credit.Margin=new Thickness(1,13,0,0);
        signature.Children.Add(credit);hero.Children.Add(signature);
        RuleR(studio);
        void Contact(string icon,string title,string value,FrameworkElement action=null){
            var row=new DockPanel{Margin=new Thickness(1,5,0,5),MinHeight=31};
            var symbol=Glyph(icon,15);symbol.Margin=new Thickness(0,0,11,0);
            row.Children.Add(symbol);
            var label=Ink(title,13,"secondary");label.Width=104;row.Children.Add(label);
            if(action!=null){DockPanel.SetDock(action,Dock.Right);row.Children.Add(action);}
            var info=Ink(value,13,action==null?"muted":"ink");
            info.TextWrapping=TextWrapping.Wrap;
            row.Children.Add(info);studio.Children.Add(row);
        }
        Contact("E715","联系邮箱",StudioEmail.Length==0?"待公布":StudioEmail,
            StudioEmail.Length==0?null:ChatCopy.Icon("复制邮箱",()=>ChatCopy.Text(StudioEmail,Notice)));
        var github=new DockPanel{Margin=new Thickness(1,5,0,5),MinHeight=31};
        var symbol=Glyph("E71B",15);symbol.Margin=new Thickness(0,0,11,0);github.Children.Add(symbol);
        var gh=Ink("GitHub",13,"secondary");gh.Width=104;github.Children.Add(gh);
        var copy=ChatCopy.Icon("复制仓库地址",()=>ChatCopy.Text(GitHubRelease.Home,Notice));
        DockPanel.SetDock(copy,Dock.Right);github.Children.Add(copy);
        var repo=LinkR("github.com/"+GitHubRelease.Repo,()=>Open(GitHubRelease.Home));
        repo.ToolTip=GitHubRelease.Home;github.Children.Add(repo);studio.Children.Add(github);
        var links=new WrapPanel{Margin=new Thickness(0,4,0,0)};
        links.Children.Add(WorkView.Command(WorkView.L("更新日志","Release history"),"\uE81C",()=>Open(GitHubRelease.Home+"/releases")));
        links.Children.Add(WorkView.Command(WorkView.L("问题反馈","Report an issue"),"\uE939",()=>Open(GitHubRelease.Home+"/issues/new")));
        studio.Children.Add(links);
        var runtime=Ink(Words.T("当前运行时")+"   ·   "+System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription,
            12,"muted");runtime.Margin=new Thickness(2,15,0,1);content.Children.Add(runtime);
    }
}
