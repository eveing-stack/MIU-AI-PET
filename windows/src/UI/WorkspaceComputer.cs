using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using static Miu.WorkView;

namespace Miu;

sealed partial class Desk {
    void ComputerPage(){
        var left=new StackPanel{Margin=new Thickness(0,6,0,0)};
        var right=new StackPanel{Margin=new Thickness(0,6,0,0)};
        var box=new StackPanel();
        left.Children.Add(Pane(box,18));
        box.Children.Add(Text(L("想做什么？","What would you like to do?"),19));
        var groups=new StackPanel{Orientation=Orientation.Horizontal};
        var track=new ChoiceTrack(groups){Margin=new Thickness(-3,8,0,8),HorizontalAlignment=HorizontalAlignment.Left};
        box.Children.Add(track);
        var tools=new ComboBox{MinHeight=38};
        AutomationProperties.SetName(tools,L("选择操作","Choose an action"));box.Children.Add(tools);
        var hint=Text("",13,"secondary",true);hint.Margin=new Thickness(1,10,1,12);box.Children.Add(hint);
        var fields=new StackPanel();box.Children.Add(fields);
        var bottom=new DockPanel{Margin=new Thickness(0,5,0,0)};box.Children.Add(bottom);
        var run=Command(L("执行","Run"),"\uE768",null,"primaryBtn");
        DockPanel.SetDock(run,Dock.Right);bottom.Children.Add(run);
        var stop=Command(L("停止","Stop"),"\uE71A",e.PC.Stop,"uiButton");stop.Visibility=Visibility.Collapsed;
        DockPanel.SetDock(stop,Dock.Right);bottom.Children.Add(stop);bottom.LastChildFill=false;
        var results=new DockPanel{Margin=new Thickness(1,18,0,5)};left.Children.Add(results);
        var activity=LinkR(L("查看活动  ›","View activity  ›"),()=>Select("活动"));
        DockPanel.SetDock(activity,Dock.Right);results.Children.Add(activity);
        results.Children.Add(Text(L("执行结果","Results"),16));
        var result=Input(L("执行结果","Results"),L("操作完成后，结果会显示在这里。","Results will appear here."));
        result.IsReadOnly=true;result.AcceptsReturn=true;result.TextWrapping=TextWrapping.Wrap;
        result.VerticalContentAlignment=VerticalAlignment.Top;result.MinHeight=104;result.MaxHeight=244;result.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
        AutomationProperties.SetLiveSetting(result,AutomationLiveSetting.Polite);left.Children.Add(result);
        var scope=SegmentR(right,L("操作范围","Scope"));
        var selected=Text("",13,"secondary",true);scope.Children.Add(selected);
        var windowsPanel=new StackPanel();var filePanel=new StackPanel();
        scope.Children.Add(windowsPanel);scope.Children.Add(filePanel);
        var targets=new ComboBox{Margin=new Thickness(0,9,0,6)};
        AutomationProperties.SetName(targets,L("选择目标窗口","Select a window"));windowsPanel.Children.Add(targets);
        var windows=new List<(IntPtr h,string label)>();
        void RefreshWindows(){
            windows=Win.Windows().Where(x=>!Win.Proc(x.h).Equals("MIU-AI-PET",StringComparison.OrdinalIgnoreCase)).ToList();
            int index=windows.FindIndex(x=>x.h==e.PC.Target);
            targets.ItemsSource=windows.Select(x=>x.label).Prepend(L("选择要操作的窗口","Choose a window")).ToArray();
            targets.SelectedIndex=index+1;
            selected.Text=index<0?L("尚未绑定窗口","No linked window"):L("已绑定  ","Linked  ")+windows[index].label;
        }
        var binding=new WrapPanel();
        var link=Command(L("绑定窗口","Link window"),"\uE71B",()=>{
            if(targets.SelectedIndex<=0)return;
            var w=windows[targets.SelectedIndex-1];
            if(!Win.IsWindow(w.h)){RefreshWindows();return;}
            e.PC.Target=w.h;RefreshWindows();
        },"uiButton");
        targets.SelectionChanged+=(_,_)=>link.IsEnabled=targets.SelectedIndex>0;
        binding.Children.Add(link);
        binding.Children.Add(Command(L("刷新","Refresh"),"\uE72C",RefreshWindows));
        windowsPanel.Children.Add(binding);
        void UpdateRoot(){
            selected.Text=string.IsNullOrEmpty(e.PC.Root)?L("请先选择一个文件夹。","Choose a folder to get started."):e.PC.Root;
        }
        var folder=Command(L("选择文件夹","Choose folder"),"\uE8B7",()=>{try{PickRoot();UpdateRoot();}catch(Exception ex){Error(ex);}},"uiButton");
        folder.HorizontalAlignment=HorizontalAlignment.Left;folder.Margin=new Thickness(0,9,0,0);filePanel.Children.Add(folder);
        RuleR(right);
        var programs=SegmentR(right,L("应用与网页","Apps and websites"));
        var apps=new ComboBox{Margin=new Thickness(0,1,0,7)};programs.Children.Add(apps);
        AutomationProperties.SetName(apps,L("选择应用","Choose an app"));
        string[] appIds=Array.Empty<string>();
        void UpdateApps(string name=null){
            appIds=e.PC.Apps.Keys.ToArray();
            apps.ItemsSource=appIds.Select(x=>x=="记事本"?L("记事本","Notepad"):x=="剪映"?L("剪映","Jianying"):x).Prepend(L("选择应用","Choose an app")).ToArray();
            apps.SelectedIndex=Array.IndexOf(appIds,name)+1;
        }
        UpdateApps();
        var appRow=new WrapPanel();programs.Children.Add(appRow);
        var launch=Command(L("打开应用","Open app"),"\uE8A7",null,"uiButton");
        launch.IsEnabled=false;apps.SelectionChanged+=(_,_)=>launch.IsEnabled=apps.SelectedIndex>0;
        appRow.Children.Add(launch);
        appRow.Children.Add(Command(L("添加程序","Add app"),"\uE710",()=>{
            string path=OpenFile(L("应用程序|*.exe","Applications|*.exe"));
            if(path==null)return;
            string name=Path.GetFileNameWithoutExtension(path);e.PC.Apps[name]=path;UpdateApps(name);
        }));
        var web=Command(L("打开独立浏览器","Open browser"),"\uE774",()=>new Browser(e).Show());
        web.Margin=new Thickness(0,10,0,0);web.HorizontalAlignment=HorizontalAlignment.Left;programs.Children.Add(web);
        canvas.Children.Add(SliceSplit(left,right,1.6,755));

        RefreshWindows();bool showingFiles=false;
        var editors=new Dictionary<string,Control>();
        ToolMenu[] choices=Array.Empty<ToolMenu>();ToolMenu item=null;
        tools.SelectionChanged+=(_,_)=>{
            if(tools.SelectedIndex<0)return;
            item=choices[tools.SelectedIndex];hint.Text=item.Hint;
            windowsPanel.Visibility=item.Group==3?Visibility.Collapsed:Visibility.Visible;
            filePanel.Visibility=item.Group==3?Visibility.Visible:Visibility.Collapsed;
            if(item.Group==3)UpdateRoot();else if(showingFiles)RefreshWindows();
            showingFiles=item.Group==3;
            fields.Children.Clear();editors.Clear();
            var names=item.Fields.Where(x=>x!="app").ToArray();
            var grid=new System.Windows.Controls.Primitives.UniformGrid{Columns=names.Length>1?2:1,Margin=new Thickness(0,0,-10,0)};
            fields.Children.Add(grid);
            foreach(var key in names){
                var label=ToolMenu.FieldName(key);var cell=new StackPanel{Margin=new Thickness(0,0,10,9)};grid.Children.Add(cell);
                cell.Children.Add(Text(label,12,"secondary"));
                Control control;
                if(key=="keys")control=new ComboBox{ItemsSource=new[]{"Ctrl+F","Ctrl+A","Ctrl+S","Escape","Tab"},SelectedIndex=0};
                else{
                    var input=Input(label,key switch{
                        "path"=>@"media\sample.txt","to"=>@"media\copy.txt","minBytes"=>L("例如 1024","e.g. 1024"),
                        "url"=>"https://","extensions"=>"png, jpg, pdf","name"=>L("可选","Optional"),
                        "createdSince" or "modifiedSince"=>"YYYY-MM-DD","id"=>"Button1",
                        "text"=>L("输入要发送的文字","Enter the text here"),_=>""},
                        key switch{"width"=>"800","height"=>"600","delta"=>"120",_=>""});
                    if(key=="text"){input.AcceptsReturn=true;input.TextWrapping=TextWrapping.Wrap;input.MinHeight=80;input.MaxHeight=152;
                        input.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;input.VerticalContentAlignment=VerticalAlignment.Top;if(item.Id=="type")input.MaxLength=4000;}
                    control=input;
                }
                if(control is TextBox single&&!single.AcceptsReturn)single.Height=38;
                control.Margin=new Thickness(0,4,0,0);AutomationProperties.SetName(control,label);editors[key]=control;cell.Children.Add(control);
            }
            result.Clear();
        };
        var categories=new[]{L("常用","General"),L("窗口","Windows"),L("鼠标与键盘","Mouse & keys"),L("文件","File actions")};
        void Group(int group){
            track.Select((Button)groups.Children[group]);
            choices=ToolMenu.All.Where(t=>t.Group==group).ToArray();
            tools.ItemsSource=choices.Select(t=>t.Name).ToArray();tools.SelectedIndex=0;
        }
        for(int i=0;i<categories.Length;i++){
            int g=i;var button=Btn(categories[g],()=>Group(g));button.Style=(Style)FindResource("sectionTab");
            button.Padding=new Thickness(9,0,9,1);button.MinWidth=0;
            AutomationProperties.SetName(button,categories[g]);groups.Children.Add(button);
        }
        run.Click+=(_,_)=>Run(Execute);
        launch.Click+=(_,_)=>Run(()=>Perform("launch",new JsonObject{["app"]=appIds[apps.SelectedIndex-1]}));
        Group(0);

        async Task Execute(){
            if(item==null)return;
            if(item.NeedsWindow&&(targets.SelectedIndex<=0||windows[targets.SelectedIndex-1].h!=e.PC.Target||!Win.IsWindow(e.PC.Target))){
                result.Text=L("先选择窗口并点「绑定窗口」，然后再执行。","Choose a window and click Link window first.");return;
            }
            if(item.Group==3&&string.IsNullOrEmpty(e.PC.Root)){result.Text=L("请先选择文件夹。","Choose a folder first.");return;}
            if(item.Id=="launch"&&apps.SelectedIndex<=0){result.Text=L("请在「应用与网页」中选择应用。","Choose an app under Apps and websites.");return;}
            var args=new JsonObject();
            if(item.Id=="launch")args["app"]=appIds[apps.SelectedIndex-1];
            foreach(var (key,control) in editors){
                string raw=control is ComboBox combo?combo.SelectedItem.ToString():((TextBox)control).Text;
                if(key!="text")raw=raw.Trim();
                if(raw==""&&item.Id is "file_search" or "file_size")continue;
                bool valid=raw!="";
                if(key is "x" or "y" or "width" or "height" or "toX" or "toY" or "delta"){
                    valid=int.TryParse(raw,out int n)&&key switch{
                        "width"=>n>=100&&n<=8000,"height"=>n>=80&&n<=8000,"delta"=>n!=0&&Math.Abs((long)n)<=1200,_=>true};
                    args[key]=n;
                }else{
                    if(key is "createdSince" or "modifiedSince")valid=DateTime.TryParseExact(raw,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out _);
                    if(key=="minBytes")valid=long.TryParse(raw,out long bytes)&&bytes>=0;
                    if(key=="url"){
                        try{raw=Browser.Resolve(raw,allowSearch:false).AbsoluteUri;}
                        catch(IOException){valid=false;}
                    }
                    args[key]=raw;
                }
                if(!valid){
                    result.Text=L("请检查输入  ·  ","Check the value for  ·  ")+ToolMenu.FieldName(key);
                    control.Focus();return;
                }
            }
            await Perform(item.Id,args);
        }
        async Task Perform(string id,JsonObject args){
            if(!run.IsEnabled)return;
            groups.IsEnabled=tools.IsEnabled=fields.IsEnabled=right.IsEnabled=run.IsEnabled=false;
            stop.Visibility=Visibility.Visible;result.Text=L("正在执行…","Working…");
            try{
                string output=await e.PC.Run(id,args);
                result.Text=string.IsNullOrWhiteSpace(output)?L("操作已完成，暂无可显示的内容。","Done. Nothing to show."):output;
                if(id=="launch"&&!showingFiles)RefreshWindows();
            }catch(OperationCanceledException){result.Text=L("操作已取消。","Action cancelled.");}
            catch(Exception ex){result.Text=U.Safe(WorkError(ex));}
            finally{
                stop.Visibility=Visibility.Collapsed;
                groups.IsEnabled=tools.IsEnabled=fields.IsEnabled=right.IsEnabled=run.IsEnabled=true;
                result.ScrollToHome();
            }
        }
    }
    static string WorkError(Exception ex){
        if(!Words.English||!ex.Message.Any(c=>c>=0x4e00&&c<=0x9fff))return ex.Message;
        return ex switch{
            UnauthorizedAccessException=>"This action is unavailable. Check Local actions in Settings › Advanced.",
            ArgumentException=>"Check the settings, folder and file names.",
            InvalidOperationException=>"Choose a valid window in another application.",
            _=>"The action could not be completed. Check the target, permissions and input."
        };
    }
}
