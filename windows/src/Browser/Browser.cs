using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Microsoft.Win32;
using static Miu.WorkView;

namespace Miu;

sealed class Browser:Window {
    sealed class Page {
        internal readonly TextBlock Title=Text(L("新标签页","New tab"));
        internal Border Tab;
        internal WebView2 View;
        internal Uri Url;
        internal string Error="",Draft="";
        internal bool Loading;
        internal int Generation;
        internal ulong NavigationId;
        internal bool Ready=>View?.CoreWebView2!=null&&!Loading&&Error=="";
    }
    readonly Engine e;
    readonly List<Page> pages=new();
    readonly StackPanel tabs=new(){Orientation=Orientation.Horizontal};
    readonly Grid viewport=new(){ClipToBounds=true};
    readonly DockPanel bar=new(){Margin=new Thickness(12,2,12,10)};
    readonly TextBox address=Input(L("网址或搜索词","Address or search"),L("输入网址或搜索内容","Search or enter an address"));
    readonly TextBox selector=Input(L("页面元素","Page element"),L("例如 #search","e.g. #search"));
    readonly TextBox value=Input(L("要填写的内容","Text to enter"));
    readonly TextBox output=Input(L("页面内容","Page text"));
    readonly TextBlock note=Text("",12,"secondary",true);
    readonly TextBlock headline=Text("",25),description=Text("",13,"secondary",true);
    readonly StackPanel home=new(){MaxWidth=566,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(26,0,26,40)};
    readonly Button back,forward,reload,tools,read,capture,go;
    readonly Border panel,omnibox;
    readonly List<Button> pageCommands=new();
    Page active;
    bool closed;
    Task<CoreWebView2Environment> environment;

    internal Browser(Engine owner,string initial=null) {
        e=owner;Resources=e.Desk.Resources;FontFamily=e.Desk.FontFamily;FontSize=14;
        Title=L("独立浏览器","Browser")+"  ·  MIU";Width=1100;Height=740;MinWidth=755;MinHeight=495;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        var layout=new DockPanel();Desk.StickerWindow(this,layout);
        var strip=new DockPanel{Margin=new Thickness(16,2,14,8)};
        DockPanel.SetDock(strip,Dock.Top);layout.Children.Add(strip);
        var add=Command(L("新标签页","New tab")+"  Ctrl+T","\uE710",New,"auxBtn",true);
        tabs.Children.Add(add);
        var scroller=new ScrollViewer{Content=tabs,HorizontalScrollBarVisibility=ScrollBarVisibility.Hidden,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled};
        scroller.PreviewMouseWheel+=(_,k)=>{scroller.ScrollToHorizontalOffset(scroller.HorizontalOffset-k.Delta);k.Handled=true;};
        strip.Children.Add(scroller);
        DockPanel.SetDock(bar,Dock.Top);layout.Children.Add(bar);
        Button Nav(string title,string glyph,Action click,Dock dock=Dock.Left){
            var b=Command(title,glyph,click,"auxBtn",true);DockPanel.SetDock(b,dock);bar.Children.Add(b);return b;
        }
        back=Nav(L("后退","Back") +"  Alt+←","\uE72B",()=>History(false));
        forward=Nav(L("前进","Forward")+"  Alt+→","\uE72A",()=>History(true));
        reload=Nav(L("刷新","Reload")+"  F5","\uE72C",RefreshPage);
        tools=Nav(L("页面工具","Page tools"),"\uE90F",TogglePanel,Dock.Right);
        capture=Nav(L("保存网页截图","Save screenshot"),"\uE722",()=>_=Guard(SaveImage),Dock.Right);
        read=Nav(L("读取正文","Read page text"),"\uE8A5",()=>_=Guard(Read),Dock.Right);
        go=Command(L("前往","Go"),"\uE72A",Submit,"primaryBtn",true);
        var field=new DockPanel();
        DockPanel.SetDock(go,Dock.Right);field.Children.Add(go);
        var picture=WorkView.Icon("\uE721",16,"muted");picture.Margin=new Thickness(10,0,6,0);field.Children.Add(picture);
        address.SetResourceReference(StyleProperty,"homeEditor");address.MinHeight=0;address.Padding=new Thickness(0);address.FontSize=15;
        address.VerticalAlignment=VerticalAlignment.Center;address.HorizontalScrollBarVisibility=ScrollBarVisibility.Hidden;
        omnibox=Pane(field,5,"homeGlass",17);
        address.IsKeyboardFocusedChanged+=(_,_)=>omnibox.SetResourceReference(Border.BorderBrushProperty,address.IsKeyboardFocused?"thoughtEdge":"homeEdge");
        address.Margin=new Thickness(6,0,6,0);address.KeyDown+=(_,k)=>{if(k.Key==Key.Enter){k.Handled=true;Submit();}};
        field.Children.Add(address);bar.Children.Add(omnibox);
        note.Margin=new Thickness(20,0,20,9);note.Visibility=Visibility.Collapsed;
        AutomationProperties.SetLiveSetting(note,AutomationLiveSetting.Polite);DockPanel.SetDock(note,Dock.Top);layout.Children.Add(note);
        toChat=Command(L("加入对话草稿","Add to chat draft"),"\uE8BD",StageText,"primaryBtn");
        panel=BuildPanel();DockPanel.SetDock(panel,Dock.Right);layout.Children.Add(panel);
        layout.Children.Add(viewport);viewport.Children.Add(home);
        var face=new Image{Source=Desk.Mascot(),Height=114,Width=128,Stretch=Stretch.Uniform,Margin=new Thickness(0,0,0,12)};
        home.Children.Add(face);
        headline.HorizontalAlignment=HorizontalAlignment.Center;home.Children.Add(headline);
        description.Margin=new Thickness(0,16,0,0);
        description.TextAlignment=TextAlignment.Center;description.MaxWidth=440;home.Children.Add(description);
        PreviewKeyDown+=KeyPress;
        Loaded+=(_,_)=>{New();if(!string.IsNullOrWhiteSpace(initial)){address.Text=initial;Submit();}};
        Closed+=(_,_)=>{closed=true;foreach(var p in pages)DisposeView(p);pages.Clear();};
    }
    readonly StackPanel advanced=new(){Visibility=Visibility.Collapsed};
    readonly TextBlock panelTitle=Text("",17),scope=Text("",12,"secondary",true);
    readonly Button toChat;
    void ShowPanel(bool controls){
        panelTitle.Text=controls?L("页面工具","Page tools"):L("网页正文","Page text");
        advanced.Visibility=controls?Visibility.Visible:Visibility.Collapsed;
        toChat.Visibility=scope.Visibility=controls?Visibility.Collapsed:Visibility.Visible;
        output.Tag=controls?L("定位结果","Selected element"):L("这页暂时没有可读文字","No text found on this page");
        panel.Visibility=Visibility.Visible;
    }
    Border BuildPanel(){
        var content=new DockPanel();
        var header=new DockPanel();DockPanel.SetDock(header,Dock.Top);content.Children.Add(header);
        var close=Command(L("收起","Hide tools"),"\uE8BB",()=>panel.Visibility=Visibility.Collapsed,"auxBtn",true);
        DockPanel.SetDock(close,Dock.Right);header.Children.Add(close);header.Children.Add(panelTitle);
        DockPanel.SetDock(advanced,Dock.Top);content.Children.Add(advanced);
        var tips=Text(L("用 CSS 选择器定位按钮或输入框，例如 #search。填写前请核对网页地址。","Find a button or field using a CSS selector such as #search. Check the address first."),12,"secondary",true);
        tips.Margin=new Thickness(0,8,0,10);advanced.Children.Add(tips);
        foreach(var box in new[]{selector,value}){
            advanced.Children.Add(Text(AutomationProperties.GetName(box),12,"muted"));
            box.Margin=new Thickness(0,4,0,9);advanced.Children.Add(box);
        }
        var row=new WrapPanel();advanced.Children.Add(row);
        void Add(string title,Func<Task> fn){
            var b=Command(title,"",()=>_=Guard(fn),"uiButton");row.Children.Add(b);pageCommands.Add(b);
        }
        Add(L("定位","Find"),async()=>output.Text=(await Inspect()).info);
        Add(L("点击","Click"),()=>Operate(false));
        Add(L("填写","Fill"),()=>Operate(true));
        var bottom=new StackPanel();DockPanel.SetDock(bottom,Dock.Bottom);content.Children.Add(bottom);
        scope.Margin=new Thickness(2,10,2,10);bottom.Children.Add(scope);bottom.Children.Add(toChat);
        output.IsReadOnly=true;output.VerticalContentAlignment=VerticalAlignment.Top;output.AcceptsReturn=true;
        output.TextWrapping=TextWrapping.Wrap;output.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
        output.Margin=new Thickness(0,10,0,0);content.Children.Add(output);
        void Selection(){
            int count=output.SelectionLength>0?output.SelectionLength:output.Text.Length;
            toChat.IsEnabled=count is >0 and <=6000;
            scope.Text=count>6000?L("请在上方选取不超过 6,000 字符的段落。","Select up to 6,000 characters above."):
                L((output.SelectionLength>0?"已选 ":"正文 ")+count+" 字符。加入草稿后可预览，发送前仅保存在本机。",
                  count+(output.SelectionLength>0?" characters selected.":" characters.")+" Preview in chat before sending.");
        }
        output.SelectionChanged+=(_,_)=>Selection();output.TextChanged+=(_,_)=>Selection();Selection();
        var side=Pane(content,14,"homeGlass",14);side.Width=300;side.Margin=new Thickness(8,0,12,10);side.Visibility=Visibility.Collapsed;return side;
    }
    void StageText(){
        if(active?.Ready!=true||advanced.IsVisible)return;
        string text=(output.SelectionLength>0?output.SelectedText:output.Text).Trim();
        if(text.Length is 0 or >6000)return;
        if(e.Desk.StageBrowserText(active.Url.Host,text))Notice(L("网页节选已放入草稿，尚未发送。","Excerpt added to the draft. Nothing sent."));
        else Notice(L("请先处理聊天中已有的附件或正在进行的回复。","Finish the current reply or remove the attachment already in chat."));
    }
    void TogglePanel(){
        if(panel.IsVisible&&advanced.IsVisible)panel.Visibility=Visibility.Collapsed;
        else{output.Clear();ShowPanel(true);}
    }
    void FocusBar(){address.Focus();address.SelectAll();}
    void KeyPress(object sender,KeyEventArgs k){
        if(Keyboard.Modifiers==ModifierKeys.Control){
            switch(k.Key){
                case Key.T:New();break;
                case Key.W:Remove(active);break;
                case Key.L:FocusBar();break;
                case Key.R:RefreshPage();break;
                case Key.Tab:SelectPage(pages[(pages.IndexOf(active)+1)%pages.Count]);break;
                default:return;
            }
        }else if(k.Key==Key.F5)RefreshPage();
        else if(k.Key==Key.System&&Keyboard.Modifiers==ModifierKeys.Alt&&k.SystemKey is Key.Left or Key.Right)History(k.SystemKey==Key.Right);
        else if(k.Key==Key.Escape&&panel.IsVisible)panel.Visibility=Visibility.Collapsed;
        else return;
        k.Handled=true;
    }
    void New(){
        var p=new Page();pages.Add(p);
        var tab=new DockPanel();
        var remove=Command(L("关闭标签","Close tab"),"\uE8BB",()=>Remove(p),"auxBtn",true);
        remove.Width=29;DockPanel.SetDock(remove,Dock.Right);tab.Children.Add(remove);
        var open=Command(p.Title.Text,"",()=>SelectPage(p));
        var title=new DockPanel();var globe=WorkView.Icon("\uE774",14);globe.Margin=new Thickness(0,0,8,0);
        title.Children.Add(globe);title.Children.Add(p.Title);open.Content=title;open.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        p.Title.TextTrimming=TextTrimming.CharacterEllipsis;tab.Children.Add(open);
        p.Tab=Pane(tab,0,"choiceGlass",11);p.Tab.Width=190;p.Tab.Margin=new Thickness(0,0,4,0);
        p.Tab.MouseDown+=(_,k)=>{if(k.ChangedButton==MouseButton.Middle)Remove(p);};
        tabs.Children.Insert(tabs.Children.Count-1,p.Tab);SelectPage(p);FocusBar();
    }
    void SelectPage(Page p){
        if(active!=null)active.Draft=address.Text;
        active=p;address.Text=p.Draft;ClearPanel();Notice("");
        foreach(var page in pages){
            bool selected=page==active;
            if(selected)page.Tab.SetResourceReference(Border.BackgroundProperty,"choiceGlass");
            else page.Tab.Background=Brushes.Transparent;
            page.Tab.BorderThickness=new Thickness(selected?1:0);
            page.Title.SetResourceReference(TextBlock.ForegroundProperty,selected?"navInk":"secondary");
            if(page.View!=null)page.View.Visibility=selected&&page.Error==""?Visibility.Visible:Visibility.Hidden;
        }
        p.Tab.Dispatcher.BeginInvoke(new Action(()=>p.Tab.BringIntoView()));Sync();
    }
    void DisposeView(Page p){
        p.Generation++;var old=p.View;p.View=null;
        if(old!=null){viewport.Children.Remove(old);old.Dispose();}
    }
    void Remove(Page p){
        int index=pages.IndexOf(p);if(index<0)return;
        pages.Remove(p);tabs.Children.Remove(p.Tab);DisposeView(p);
        if(p!=active)return;
        active=null;if(pages.Count==0)New();else SelectPage(pages[Math.Min(index,pages.Count-1)]);
    }
    void ClearPanel(){output.Clear();value.Clear();selector.Clear();panel.Visibility=Visibility.Collapsed;}
    void Notice(string message){
        note.Text=message;note.Visibility=string.IsNullOrEmpty(message)?Visibility.Collapsed:Visibility.Visible;
    }
    void Sync(){
        if(closed||active==null)return;
        var p=active;bool bad=p.Error!="";
        bool landing=p.Url==null;
        if(landing!=(omnibox.Parent==home)){
            ((Panel)omnibox.Parent).Children.Remove(omnibox);
            if(landing)home.Children.Insert(2,omnibox);else bar.Children.Add(omnibox);
            omnibox.Margin=landing?new Thickness(3,22,3,0):new Thickness(5,0,6,0);
            omnibox.Padding=new Thickness(landing?8:4);
        }
        bar.Visibility=landing?Visibility.Collapsed:Visibility.Visible;
        if(landing)panel.Visibility=Visibility.Collapsed;
        home.Visibility=landing||bad||p.View==null?Visibility.Visible:Visibility.Collapsed;
        if(p.View!=null)p.View.Visibility=bad?Visibility.Hidden:Visibility.Visible;
        headline.Text=bad?L("这个页面暂时打不开","This page could not load"):p.Loading?L("正在打开网页…","Opening page…"):L("想去哪里看看？","Where would you like to go?");
        description.Text=bad?p.Error:p.Loading?"":L("MIU 使用独立的浏览资料，不会读取你常用浏览器的登录信息。","MIU uses a separate browser profile. Your usual browser’s sign-ins stay separate.");
        back.IsEnabled=p.View?.CoreWebView2?.CanGoBack==true;forward.IsEnabled=p.View?.CoreWebView2?.CanGoForward==true;
        reload.IsEnabled=p.Url!=null;
        reload.ToolTip=p.Loading?L("停止加载","Stop loading"):L("刷新","Reload")+"  F5";
        AutomationProperties.SetName(reload,(string)reload.ToolTip);
        ((TextBlock)((StackPanel)reload.Content).Children[0]).Text=p.Loading?"\uE711":"\uE72C";
        read.IsEnabled=capture.IsEnabled=p.Ready;
        foreach(var b in pageCommands)b.IsEnabled=p.Ready;
    }

    internal static Uri Resolve(string input,bool allowSearch=true){
        string text=input.Trim();
        if(text.Length==0)throw new IOException(L("请先输入网址或搜索词。","Enter an address or search term."));
        if(text.Length>8192||text.Any(char.IsControl))throw new IOException(L("请缩短内容并移除换行。","Shorten the entry and remove line breaks."));
        bool explicitScheme=Regex.IsMatch(text,@"^https?://",RegexOptions.IgnoreCase);
        string host=text.Split('/','?','#')[0];
        if(!explicitScheme){
            if(Regex.IsMatch(text,@"^[A-Za-z][a-zA-Z0-9+.-]*:")&&!Regex.IsMatch(host,@"^[\w.-]+:\d+$")||text.Contains('\\')||text.StartsWith("//"))
                throw new IOException(L("只支持 HTTP 和 HTTPS 网页。","Only HTTP and HTTPS pages are supported."));
            if(host.Any(char.IsWhiteSpace)||!host.Contains('.')&&!host.StartsWith('[')&&!Regex.IsMatch(host,@"^localhost(:\d+)?$",RegexOptions.IgnoreCase)){
                if(!allowSearch)throw new IOException(L("请输入完整网址。","Enter a complete address."));
                return new Uri("https://www.bing.com/search?q="+Uri.EscapeDataString(text));
            }
            text="https://"+text;
        }
        if(!Uri.TryCreate(text,UriKind.Absolute,out var u)||!Allowed(u))
            throw new IOException(L("请检查网址。链接中不能包含用户名或密码。","Check the address and remove any embedded credentials."));
        return u;
    }
    internal static bool Allowed(Uri u)=>u.Scheme is "http" or "https" &&u.Host!=""&&u.UserInfo=="";
    void Submit(){
        try{_ = Open(active,Resolve(address.Text));}
        catch(IOException ex){Notice(ex.Message);FocusBar();}
    }
    void RefreshPage(){
        if(active?.Url==null)return;
        if(active.Loading){
            if(active.View?.CoreWebView2!=null)active.View.CoreWebView2.Stop();
            else{DisposeView(active);active.Loading=false;active.Error=L("已停止加载，按 F5 重试。","Loading stopped. Press F5 to retry.");Sync();}
        }else _=Open(active,active.Url);
    }
    void History(bool next){
        var core=active?.View?.CoreWebView2;
        if(next&&core?.CanGoForward==true)core.GoForward();
        else if(!next&&core?.CanGoBack==true)core.GoBack();
    }
    void Fail(Page p,string message){
        p.Loading=false;p.Error=message;p.Title.Text=L("无法打开","Could not open");
        if(active==p)Sync();e.Event(message);
    }
    // A typed address or a submitted search is a direct user action. Scripted clicks,
    // form entry and downloads keep their separate, per-action confirmation.
    async Task Open(Page p,Uri uri){
        if(p.Loading&&p.View?.CoreWebView2==null){Notice(L("浏览器正在启动，请稍候。","The browser is starting. Please wait."));return;}
        int generation=p.Generation;
        bool Live()=>!closed&&generation==p.Generation;
        p.Url=uri;p.Error="";p.Loading=true;p.Draft=uri.AbsoluteUri;
        if(active==p){Notice("");ClearPanel();address.Text=p.Draft;Sync();}
        try{
            if(p.View==null){
                var pending=environment??=CoreWebView2Environment.CreateAsync(null,e.S.BrowserProfile);
                var env=await pending;
                if(!Live())return;
                var view=new WebView2{Visibility=active==p?Visibility.Visible:Visibility.Hidden};
                p.View=view;viewport.Children.Add(view);
                await view.EnsureCoreWebView2Async(env);
                if(!Live())return;
                Configure(p,view);
            }
            var core=p.View.CoreWebView2;
            if(core.Source==uri.AbsoluteUri)core.Reload();else core.Navigate(uri.AbsoluteUri);
            e.S.Audit("browser_open",uri.Host,L("已请求导航","Navigation requested"));
        }catch(Exception ex){
            if(!Live())return;
            if(environment?.IsFaulted==true)environment=null;
            DisposeView(p);
            Fail(p,ex is WebView2RuntimeNotFoundException
                ?L("未检测到 Microsoft Edge WebView2 运行时。请安装后按 F5 重试。","Install Microsoft Edge WebView2 Runtime, then press F5.")
                :L("浏览器启动失败，请按 F5 重试。","Browser startup failed. Press F5 to retry.")+$"  (0x{ex.HResult:X8})");
        }
    }
    void Configure(Page p,WebView2 view){
        var core=view.CoreWebView2;var options=core.Settings;
        options.IsGeneralAutofillEnabled=false;options.IsPasswordAutosaveEnabled=false;options.AreDevToolsEnabled=false;
        options.AreHostObjectsAllowed=false;options.IsWebMessageEnabled=false;
        core.PermissionRequested+=(_,k)=>k.State=CoreWebView2PermissionState.Deny;
        core.NewWindowRequested+=(_,k)=>{
            k.Handled=true;
            if(p!=active)return;
            if(k.IsUserInitiated&&Uri.TryCreate(k.Uri,UriKind.Absolute,out var url)&&Allowed(url)){New();_=Open(active,url);}
            else Notice(L("已阻止网页自动打开新窗口。","An automatic pop-up was blocked."));
        };
        core.NavigationStarting+=(_,k)=>{
            if(!Uri.TryCreate(k.Uri,UriKind.Absolute,out var u)||!Allowed(u)){k.Cancel=true;return;}
            p.NavigationId=k.NavigationId;p.Loading=true;p.Error="";p.Url=u;p.Draft=k.Uri;
            if(p==active){address.Text=p.Draft;ClearPanel();Sync();}
        };
        core.DocumentTitleChanged+=(_,_)=>{
            if(p.View!=view)return;
            string caption=string.IsNullOrWhiteSpace(core.DocumentTitle)?p.Url?.Host:core.DocumentTitle;
            p.Title.Text=Data.Short(caption??"",64);p.Tab.ToolTip=p.Title.Text;
            AutomationProperties.SetName(p.Tab,p.Title.Text);AutomationProperties.SetName(((DockPanel)p.Tab.Child).Children[1],p.Title.Text);
        };
        core.SourceChanged+=(_,_)=>{
            if(p.View!=view||!Uri.TryCreate(core.Source,UriKind.Absolute,out var u)||!Allowed(u))return;
            p.Url=u;p.Draft=u.AbsoluteUri;if(p==active)address.Text=p.Draft;
        };
        core.HistoryChanged+=(_,_)=>{if(p==active&&p.View==view)Sync();};
        core.NavigationCompleted+=(_,k)=>{
            if(p.View!=view||k.NavigationId!=p.NavigationId)return;
            if(!k.IsSuccess&&k.WebErrorStatus==CoreWebView2WebErrorStatus.OperationCanceled&&string.IsNullOrEmpty(core.DocumentTitle)){
                Fail(p,L("已停止加载，按 F5 重试。","Loading stopped. Press F5 to retry."));return;
            }
            if(!k.IsSuccess&&k.WebErrorStatus!=CoreWebView2WebErrorStatus.OperationCanceled){
                Fail(p,L("请检查网络和网址，然后按 F5 重试。","Check the connection and address, then press F5.")+"  ·  "+k.WebErrorStatus);return;
            }
            p.Loading=false;
            if(p==active)Sync();
            if(k.IsSuccess)e.Event(L("浏览器页面已载入","Web page loaded"));
        };
        core.ProcessFailed+=(_,k)=>{
            if(p.View!=view||k.ProcessFailedKind is not (CoreWebView2ProcessFailedKind.BrowserProcessExited or CoreWebView2ProcessFailedKind.RenderProcessExited))return;
            Dispatcher.BeginInvoke(new Action(()=>{
                if(p.View!=view)return;
                DisposeView(p);environment=null;Fail(p,L("网页进程已结束，按 F5 重新打开。","The page stopped. Press F5 to reopen."));
            }));
        };
        core.DownloadStarting+=(_,k)=>{
            k.Cancel=true;
            if(p!=active||!Uri.TryCreate(k.DownloadOperation.Uri,UriKind.Absolute,out var source)||!Allowed(source))return;
            var dlg=new SaveFileDialog{FileName=Path.GetFileName(k.ResultFilePath)};
            if(dlg.ShowDialog(this)!=true||File.Exists(dlg.FileName))return;
            k.ResultFilePath=dlg.FileName;k.Handled=true;k.Cancel=false;
            e.S.Audit("browser_download",source.Host,L("已选择下载位置","Download location selected"));
        };
    }
    async Task Guard(Func<Task> action){
        try{Notice("");await action();}
        catch(Exception ex){if(!closed)Notice(ex is IOException or UnauthorizedAccessException?ex.Message:L("操作未完成，请刷新页面后重试。","Please reload the page and try again."));}
    }
    async Task Read(){
        var p=active;var page=p.View;var url=p.Url;
        var text=await page.ExecuteScriptAsync("document.body?.innerText.slice(0,16000) || ''");
        if(p!=active||p.View!=page||url!=p.Url)return;
        output.Text=U.Safe(JsonSerializer.Deserialize<string>(text)??"");output.ScrollToHome();ShowPanel(false);
        if(output.Text=="")Notice(L("页面中没有可读取的文字。","No readable text on this page."));
    }
    async Task SaveImage(){
        var p=active;var dlg=new SaveFileDialog{Filter="PNG|*.png",FileName=L("网页截图.png","Page.png")};
        if(dlg.ShowDialog(this)!=true||active!=p||!p.Ready)return;
        using var data=new MemoryStream();
        await p.View.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,data);
        await File.WriteAllBytesAsync(dlg.FileName,data.ToArray());Notice(L("已保存网页截图。","Screenshot saved."));
    }
    async Task<(string info,string query)> Inspect(){
        string raw=selector.Text.Trim();if(raw=="")throw new IOException(L("请先填写页面元素。","Enter a selector first."));
        string query=JsonSerializer.Serialize(raw);
        string json=await active.View.ExecuteScriptAsync("(()=>{const e=document.querySelector("+query+");return e ? {tag:e.tagName,type:e.type,label:e.innerText?.slice(0,100),rect:e.getBoundingClientRect().toJSON()} : null})()");
        if(json=="null")throw new IOException(L("未找到元素，请检查选择器。","No matching element. Check the selector."));
        using var doc=JsonDocument.Parse(json);var el=doc.RootElement;var rect=el.GetProperty("rect");
        var info=el.GetProperty("tag").GetString()+"  "+el.GetProperty("label").GetString()+$"\nX {rect.GetProperty("x").GetDouble():0}   Y {rect.GetProperty("y").GetDouble():0}   ·   {rect.GetProperty("width").GetDouble():0} × {rect.GetProperty("height").GetDouble():0}";
        return (info,query);
    }
    async Task Operate(bool fill){
        if(e.S.Get("grantLevel") is not("电脑控制" or "高级 Agent"))throw new UnauthorizedAccessException(L("「设置 › 高级」中已限制操作应用。","App control is disabled in Settings › Advanced."));
        var p=active;var url=p.Url;var view=p.View;var text=value.Text;
        var (_,query)=await Inspect();
        bool Same()=>active==p&&p.Ready&&p.View==view&&view.CoreWebView2.Source==url.AbsoluteUri;
        if(!Same())return;
        var origin=url.GetLeftPart(UriPartial.Authority);
        string act=fill?"if(!(e instanceof HTMLInputElement||e instanceof HTMLTextAreaElement)||['password','file','hidden'].includes(e.type)||e.readOnly)return false;e.value="+JsonSerializer.Serialize(text)+";e.dispatchEvent(new Event('input',{bubbles:true}));e.dispatchEvent(new Event('change',{bubbles:true}));":"e.click();";
        var result=await view.ExecuteScriptAsync("(()=>{const e=document.querySelector("+query+");if(!e||e.disabled)return false;"+act+"return true})()");
        if(result!="true")throw new IOException(L("网页未接受操作。","The page did not accept the action."));
        e.S.Audit(fill?"browser_fill":"browser_click",origin,"DOM");Notice(L("操作已发送，请检查网页。","Action sent. Check the page for the result."));
    }
}
