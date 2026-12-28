using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Miu;

static partial class Release082Checks
{
    static async Task CheckFeed082(Engine e,string dir){
        var d=e.Desk;
        GitHubRelease actual=null;
        d.QueryRelease=async()=>actual=await GitHubRelease.Fetch();
        d.Select("关于");await Task.Delay(300);
        var update=Find<Button>(d,Words.T("检查更新"));Press(update);
        await Until(()=>update.IsEnabled,"Manual update check returned",20);
        await Capture(d,dir,"github");
        Check(actual!=null&&actual.NotesUrl.StartsWith(GitHubRelease.Home+"/releases/tag/windows-v"),"Fetched the Windows update feed from GitHub");
        File.WriteAllText(Path.Combine(dir,"remote.txt"),actual.Version+" isNewer="+actual.IsNewer);
        Check(actual.IsNewer||Nodes<TextBlock>(d).Any(x=>x.Text=="当前已是最新版本。"),"Local preview is not offered a downgrade");
        d.QueryRelease=()=>Task.FromResult(actual);Words.English=true;d.ApplyThemeTest();
        await Task.Delay(190);update=Find<Button>(d,Words.T("检查更新"));Press(update);
        await Capture(d,dir,"github-en");
        Check(actual.IsNewer||Nodes<TextBlock>(d).Any(x=>x.Text==Words.T("当前已是最新版本。")),"English update result");
        Words.English=false;d.ApplyThemeTest();
    }
    static async Task ModelUi(Engine e,string dir){
        var s=e.S;var d=e.Desk;
        s.S["base"]="https://models.invalid/v1";s.S["chat"]="Text";s.S["vision"]="Image";
        string[] ids={"Text","Image","Imagine","Writer","Editor","Audio"};
        var test=ProviderCheck.Target(s,"图像");
        e.AI.History.Catalog(ProviderCheck.Target(s,"目录"),s.Get("api"),ids);
        e.AI.History.Success(test,s.Get("api"),"Responses",true,true,336,true);
        d.Select("模型");await Capture(d,dir,"connection");
        Check(Nodes<TextBlock>(d).Any(x=>x.Text.Contains("336 ms")),"Latest model latency");
        Check(Find<Button>(d,"测试图片理解").IsEnabled,"Vision probe available");
        Exception error=null;
        d.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(async()=>{
            var w=d.OwnedWindows.Cast<Window>().LastOrDefault(x=>x.IsVisible);
            try{
                if(w==null)throw new Exception("Picker missing");
                var q=Find<TextBox>(w,"搜索模型");
                q.Text="ima";var list=Nodes<ListBox>(w).Single();
                Check(list.Items.Count==2,"Filter partial model name");
                list.SelectedIndex=1;Press(Find<Button>(w,"收藏模型"));
                q.Text="";Check(list.Items[0].ToString()=="Imagine","Favorites sort first");
                var check=Nodes<CheckBox>(w).First();
                check.IsChecked=true;check.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent,check));
                Check(list.Items.Count==1,"Only favorites");
                check.IsChecked=false;check.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent,check));
                q.Text="not found";Check(!Find<Button>(w,"用于日常聊天").IsEnabled,"Disable empty choice");
                q.Text="";list.SelectedIndex=0;await Task.Delay(230);
                Check(q.Template.FindName("hint",q) is TextBlock hint&&hint.IsVisible,"Model search remains labelled while focused");
                var icon=(TextBlock)q.Template.FindName("searchIcon",q);
                Check(Math.Abs(icon.TranslatePoint(new Point(0,icon.ActualHeight*.5),q).Y-q.ActualHeight*.5)<2,"Centered search glyph");
                Frame((FrameworkElement)w.Content,Path.Combine(dir,"favorites.png"));
                Press(Find<Button>(w,"用于日常聊天"));
            }catch(Exception ex){error=ex;}finally{if(w?.IsVisible==true)w.Close();}
        }));
        string name=d.ChooseModel(ids,"Text");
        if(error!=null)throw error;
        s.Reload();Check(name=="Imagine"&&d.Favorites082().Contains(name),"Model selection and persistent favorite");
        s.S["base"]="https://another.invalid/v1";Check(d.Favorites082().Count==0,"Different providers keep separate favorites");
        s.S["base"]="https://models.invalid/v1";
        Words.English=true;s.S["language"]="en-US";s.S["theme"]="深色";
        d.Width=982;d.Height=662;
        var reason=Engine.Friendly082(new IOException("HTTP 429 PRIVATE-MESSAGE"));
        Check(!reason.Contains("PRIVATE")&&reason.Contains("quota"),"Readable English error");
        e.AI.History.Status(test,s.Get("api"),false,reason);
        d.ApplyThemeTest();await Capture(d,dir,"connection-dark");
        Check(Nodes<TextBlock>(d).Any(x=>x.Text.Contains("Last request failed")),"Latest failure wins");
        Words.English=false;s.S["language"]="zh-CN";s.S["theme"]="跟随系统";d.Width=1280;d.Height=840;d.ApplyThemeTest();
    }
}
