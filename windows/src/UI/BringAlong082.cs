using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using static Miu.WorkView;

namespace Miu;

static class PackageRoute082
{
    internal const int Limit=32774;
    internal static string Encode(string path){
        if(!Valid(path))throw new IOException(L("请选择本机的 .miu 文件。","Choose a local .miu file."));
        return "file:"+path;
    }
    internal static bool Valid(string path)=>path is { Length:>4 and <=32767 }&&!path.Any(char.IsControl)
        &&Path.IsPathFullyQualified(path)&&Path.GetPathRoot(path)?.Length==3
        &&path.EndsWith(".miu",StringComparison.OrdinalIgnoreCase)&&path.AsSpan(3).IndexOf(':')<0;
    internal static string Decode(string route)=>route.StartsWith("file:",StringComparison.Ordinal)&&
        Valid(route[5..])?route[5..]:null;
    internal static void Dispatch(Engine e,string route){
        if(Decode(route) is {} file)e.Desk.OpenPackage082(file);
        else e.Dispatch(route);
    }
}

sealed partial class Desk
{
    string welcomePackage082;
    internal void BindDrop082(){
        AllowDrop=true;
        void Route(DragEventArgs args,bool dropped){
            if(!args.Data.GetDataPresent(DataFormats.FileDrop)||args.Data.GetData(DataFormats.FileDrop) is not string[] files
                ||!files.Any(x=>x.EndsWith(".miu",StringComparison.OrdinalIgnoreCase)))return;
            args.Handled=true;
            bool ok=files.Length==1&&!TransferActive082&&PackageRoute082.Valid(files[0]);
            args.Effects=ok?DragDropEffects.Copy:DragDropEffects.None;
            if(!dropped)return;
            if(!ok){Notice082(L("请一次拖入一个本机的 .miu 文件。","Drop one local .miu file at a time."));return;}
            OpenPackage082(files[0]);
        }
        PreviewDragOver+=(_,k)=>Route(k,false);
        PreviewDrop+=(_,k)=>Route(k,true);
    }

    internal void OpenPackage082(string path){
        Show();if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;Activate();
        if(!TransferReady082())return;
        if(welcome!=null||WelcomeStart.Pending){
            welcomePackage082=path;
            if(welcome==null)e.Open("首页");
            if(welcome!=null)return;
            welcomePackage082=null;
        }
        if(!File.Exists(path)){Notice082(L("找不到该换机包，请检查文件位置。","Could not find that transfer file."));return;}
        Select("迁移");
        if(page=="迁移")Run(()=>PreviewBackup082(path));
    }

    internal void FirstSteps082(){
        if(!IsVisible)return;
        if(welcomePackage082 is {} file){welcomePackage082=null;OpenPackage082(file);return;}
        var content=new StackPanel();
        var hero=new StackPanel{Orientation=Orientation.Horizontal};
        var portrait=SlicePortrait(64);portrait.Margin=new Thickness(0,0,15,0);hero.Children.Add(portrait);
        var title=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        title.Children.Add(Text(L("让 MIU 认识你","Make MIU yours"),21));
        title.Children.Add(Hint082(L("现在就可以开始，以后也能随时导入。","Start fresh or bring your preferences over later.")));
        hero.Children.Add(title);content.Children.Add(hero);
        void Option(string caption,string hint,string icon,Action go){
            var row=new DockPanel{Margin=new Thickness(14,13,14,13)};
            var symbol=Icon(icon,21,"brand");symbol.Margin=new Thickness(0,0,14,0);
            DockPanel.SetDock(symbol,Dock.Left);row.Children.Add(symbol);Right082(row,Icon("\uE76C",13));
            var words=new StackPanel{Margin=new Thickness(0,0,8,0)};
            words.Children.Add(Text(caption,15));words.Children.Add(Hint082(hint,2));row.Children.Add(words);
            var button=new Button{Content=Pane(row,0,"surface2",15),Margin=new Thickness(0,12,0,0)};
            button.SetResourceReference(StyleProperty,"transferTile082");AutomationProperties.SetName(button,caption);
            button.Click+=(_,_)=>{dismissOverlay?.Invoke();go();};
            content.Children.Add(button);
        }
        Option(L("从其他 AI 导入记忆","Bring memories from another AI"),
            L("复制模板给豆包、ChatGPT、Gemini 或 DeepSeek，选好内容再导入。",
                "Give the template to Doubao, ChatGPT, Gemini or DeepSeek. Review the profile and memories before saving."),"\uE8BD",
            ()=>{Select("记忆");ImportAiPage082(()=>Select("记忆"));});
        Option(L("从旧电脑带回 MIU","Bring MIU from another PC"),
            L("先预览 .miu 换机包或旧版 ZIP 备份，再决定导入哪些资料。",
                "Preview a .miu transfer or earlier ZIP backup and choose what to import."),"\uE770",
            ()=>{Select("迁移");ChooseBackup082();});
        var go=Command(L("直接开始","Start fresh"),"\uE72A",()=>dismissOverlay?.Invoke(),"primaryBtn");
        Actions082(content).Children.Add(go);Dialog082(content,go,548);
    }
}
