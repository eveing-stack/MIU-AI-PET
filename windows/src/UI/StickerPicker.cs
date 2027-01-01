using System;using System.IO;using System.Linq;using System.Collections.Generic;using System.Threading.Tasks;using System.Windows;using System.Windows.Automation;using System.Windows.Controls;using System.Windows.Controls.Primitives;using System.Windows.Input;using Microsoft.Win32;using System.Windows.Media;
namespace Miu;
internal sealed class StickerPicker:Window {
 readonly StickerEngine engine;readonly TextBox editor,search=new(){MaxLength=96};readonly ListBox list=new(){BorderThickness=new Thickness(0)};readonly ComboBox filter=new(){MinWidth=88};readonly StackPanel modes=new(){Orientation=Orientation.Horizontal},details=new();readonly ChoiceTrack modeTrack;readonly TextBlock status=Label("",12,"muted");readonly WrapPanel emojiGrid=new();readonly ScrollViewer emojiScroll=new();readonly Grid shelf=new();readonly ScrollViewer detailScroll=new(){VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};readonly Button insert;string mode;string chosenEmoji;bool refreshing,busy;
 readonly Border library=new(){CornerRadius=new CornerRadius(13),Padding=new Thickness(5)};
 readonly UniformGrid compactTools=new(){Rows=1,Margin=new Thickness(0,7,0,0),Visibility=Visibility.Collapsed};
 bool compact;
 sealed class StickerRow:DockPanel {
    public StickerRow(){
        var icon=new Image{Width=31,Height=31,Margin=new Thickness(0,0,7,0)};
        RenderOptions.SetBitmapScalingMode(icon,BitmapScalingMode.HighQuality);
        var name=new ContentPresenter{ContentTemplate=Words.Options(),VerticalAlignment=VerticalAlignment.Center};
        Children.Add(icon);Children.Add(name);
        DataContextChanged+=(_,args)=>{
            if(args.NewValue is not StickerAsset a)return;
            icon.Visibility=a.Builtin?Visibility.Visible:Visibility.Collapsed;
            icon.Source=a.Builtin?Portraits.Action(a.Id):null;
            name.Content=a;ToolTip=a.Builtin?Words.T(a.Name):a.Name;
        };
    }
 }
 internal static readonly string[] Emoji={"😄 开心 笑 glad|Happy","😏 俏皮 得意 playful|Playful","😂 大笑 哈哈 laugh|Laugh","🙄 无奈 傲娇|Eye roll","😤 生气 怒|Angry","🤔 思考 think|Thinking","🥺 委屈 可怜|Pleading","😴 睡眠 晚安|Sleepy","😎 酷 墨镜|Cool","🤭 害羞 偷笑|Shy","🫠 融化 疲惫|Melting","🙃 无奈 倒立|Upside down","😌 放松 关心|Relaxed","🥳 庆祝 派对|Party","✨ 闪亮 灵感|Sparkles","💬 聊天 对话|Chat","🫶 比心 喜欢|Heart hands","🎉 庆祝 成功|Celebrate","😮 惊讶|Surprised","😳 害羞|Blushing","😵‍💫 困惑|Confused","💪🏽 鼓励 加油 肤色|Strength","👩🏽‍💻 工作 编程 科技|Programming","🎨 设计 绘画|Art","📷 摄影|Photography","🤖 科技 机器人|Robot","☕ 休息 咖啡|Coffee break","❤️ 爱心|Heart","👍🏻 收到 赞|Thumbs up","👋 打招呼 告别|Waving","🌙 夜晚|Moon","🌞 早晨|Sun","🖥️ 电脑 工作|Computer","🏳️‍🌈 彩虹旗|Rainbow flag","🇨🇳 中国 国旗|China","🇺🇸 美国 国旗|USA","👨‍👩‍👧‍👦 家人 家庭|Family","🧑‍🎨 艺术 设计师|Artist","🧋 奶茶|Bubble tea","🌻 花 鼓励|Sunflower"};
 internal static void Open(Engine e,TextBox target=null,bool emoji=false){var owner=target!=null?Window.GetWindow(target):e.Desk;var p=new StickerPicker(e.Stickers,owner,target,emoji);p.ShowDialog();target?.Focus();}
 internal static void Manage(Engine e,string id=null){
    var p=new StickerPicker(e.Stickers,e.Desk,null);
    p.mode="管理";p.Refresh();
    if(id!=null&&p.list.Items.OfType<StickerAsset>().FirstOrDefault(x=>x.Id==id) is {} item){
        p.list.SelectedItem=item;p.list.ScrollIntoView(item);
    }
    p.ShowDialog();
 }
 internal static bool InsertText(TextBox box,string text){if(box==null||box.IsReadOnly||box.MaxLength>0&&box.Text.Length-box.SelectionLength+text.Length>box.MaxLength)return false;int start=box.SelectionStart;box.SelectedText=text;box.Select(start+text.Length,0);box.Focus();return true;}
 static string EmojiText(string row)=>Words.English?row[(row.IndexOf('|')+1)..]:row[(row.IndexOf(' ')+1)..row.IndexOf('|')];
 static TextBlock Label(string s,double size,string tone){var t=new TextBlock{Text=s,FontSize=size,TextWrapping=TextWrapping.Wrap};t.SetResourceReference(TextBlock.ForegroundProperty,tone);return t;}
 static Button B(string text,Action action){var b=new Button{Content=Words.T(text),Padding=new Thickness(10,5,10,5),Margin=new Thickness(0,0,4,4),MinHeight=29};b.SetResourceReference(StyleProperty,"auxBtn");AutomationProperties.SetName(b,Words.T(text));b.Click+=(_,_)=>action();return b;}
 void Safe(Action op){try{op();}catch(Exception ex){status.Text=U.Safe(ex.Message);}}
 internal StickerPicker(StickerEngine service,Window owner,TextBox target,bool emoji=false){
    engine=service;editor=target;mode=emoji?"Emoji":"贴纸";Title=Words.T("表情与贴纸");
    Width=Math.Min(616,SystemParameters.WorkArea.Width);Height=Math.Min(568,SystemParameters.WorkArea.Height);
    MinWidth=360;MinHeight=330;ShowInTaskbar=false;
    WindowStartupLocation=owner?.IsVisible==true?WindowStartupLocation.CenterOwner:WindowStartupLocation.CenterScreen;
    if(owner!=null){Resources=owner.Resources;if(owner.IsVisible)Owner=owner;FontFamily=owner.FontFamily;Topmost=owner.Topmost;}
    var root=new DockPanel{Margin=new Thickness(17,0,17,14)};
    Desk.StickerWindow(this,root);
    var top=new StackPanel();DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
    modeTrack=new ChoiceTrack(modes);top.Children.Add(modeTrack);
    foreach(string key in new[]{"贴纸","Emoji","管理"}){
        var b=B(key,()=>{if(mode==key)return;mode=key;if(search.Text.Length==0)Refresh();else search.Clear();});
        b.SetResourceReference(StyleProperty,"sectionTab");b.ClearValue(PaddingProperty);b.ClearValue(MarginProperty);b.ClearValue(MinHeightProperty);
        modes.Children.Add(b);
    }
    var tools=new DockPanel{Margin=new Thickness(0,7,0,12)};top.Children.Add(tools);
    filter.MinWidth=105;filter.MaxWidth=144;filter.Margin=new Thickness(8,0,0,0);
    filter.VerticalAlignment=VerticalAlignment.Center;
    DockPanel.SetDock(filter,Dock.Right);tools.Children.Add(filter);
    AutomationProperties.SetName(filter,Words.T("分类"));
    filter.SelectionChanged+=(_,_)=>{if(!refreshing)Refresh();};
    filter.PreviewMouseWheel+=(_,a)=>{
        if(filter.IsDropDownOpen)return;
        DependencyObject view=list;
        while(view is not ScrollViewer&&VisualTreeHelper.GetChildrenCount(view)>0)view=VisualTreeHelper.GetChild(view,0);
        if(view is ScrollViewer viewer)viewer.ScrollToVerticalOffset(viewer.VerticalOffset-a.Delta*.6);
        a.Handled=true;
    };
    search.Tag=Words.T("搜索名称、标签或心情");search.FontSize=13;
    search.VerticalAlignment=VerticalAlignment.Center;search.SetResourceReference(StyleProperty,"homeEditor");
    AutomationProperties.SetName(search,Words.T("搜索表情"));
    var field=new DockPanel();
    var lens=Label("\uE721",14,"muted");lens.FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");lens.Margin=new Thickness(0,0,7,0);
    field.Children.Add(lens);field.Children.Add(search);
    var well=new Border{Child=field,CornerRadius=new CornerRadius(10),Height=38,Padding=new Thickness(12,0,8,1),BorderThickness=new Thickness(1)};
    well.SetResourceReference(Border.BackgroundProperty,"homeGlass");well.SetResourceReference(Border.BorderBrushProperty,"hair");
    search.IsKeyboardFocusedChanged+=(_,a)=>well.SetResourceReference(Border.BorderBrushProperty,(bool)a.NewValue?"homeEdge":"hair");
    well.MouseLeftButtonDown+=(_,_)=>search.Focus();tools.Children.Add(well);search.TextChanged+=(_,_)=>Refresh();
    var foot=new DockPanel{Margin=new Thickness(2,11,0,0)};
    DockPanel.SetDock(foot,Dock.Bottom);root.Children.Add(foot);
    insert=B(editor==null?"复制":"插入草稿",()=>Safe(Choose));insert.SetResourceReference(StyleProperty,"primaryBtn");
    insert.Margin=new Thickness(7,0,0,0);insert.MinHeight=35;insert.Padding=new Thickness(17,3,17,5);
    DockPanel.SetDock(insert,Dock.Right);foot.Children.Add(insert);foot.Children.Add(status);
    DockPanel.SetDock(compactTools,Dock.Bottom);root.Children.Add(compactTools);
    root.Children.Add(shelf);
    SizeChanged+=(_,args)=>{
        bool next=args.NewSize.Height<510;
        if(next==compact)return;
        compact=next;if(mode!="Emoji")Preview();
    };
    shelf.ColumnDefinitions.Add(new());shelf.ColumnDefinitions.Add(new());
    list.SetResourceReference(Control.ForegroundProperty,"ink");list.Background=Brushes.Transparent;
    list.ItemTemplate=new DataTemplate{VisualTree=new FrameworkElementFactory(typeof(StickerRow))};
    ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
    if(Words.English)filter.ItemTemplate=Words.Options();
    list.SetResourceReference(ItemsControl.ItemContainerStyleProperty,"stickerRow");
    library.Child=list;
    library.SetResourceReference(Border.BackgroundProperty,"railGlass");shelf.Children.Add(library);
    AutomationProperties.SetName(list,Words.T("贴纸列表"));list.SelectionChanged+=(_,_)=>{
        if(refreshing)return;
        Preview();
        if(list.SelectedItem is StickerAsset {Builtin:true} item)engine.PlayCue(item.Id);
    };
    list.PreviewMouseLeftButtonDown+=(_,a)=>{
        if(a.ClickCount==1&&a.OriginalSource is DependencyObject source&&
           ItemsControl.ContainerFromElement(list,source) is ListBoxItem {IsSelected:true,Content:StickerAsset {Builtin:true} item}){
            Preview();engine.PlayCue(item.Id);
        }
    };
    list.MouseDoubleClick+=(_,_)=>Safe(Choose);list.KeyDown+=(_,k)=>{if(k.Key==Key.Enter){k.Handled=true;Safe(Choose);}};
    details.Margin=new Thickness(12,0,1,0);detailScroll.Content=details;Grid.SetColumn(detailScroll,1);shelf.Children.Add(detailScroll);
    emojiScroll.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;emojiScroll.Content=emojiGrid;
    Grid.SetColumnSpan(emojiScroll,2);shelf.Children.Add(emojiScroll);
    AllowDrop=true;DragOver+=(_,k)=>{k.Effects=k.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;k.Handled=true;};Drop+=(_,k)=>{if(k.Data.GetData(DataFormats.FileDrop) is string[] paths)Import(paths);};PreviewKeyDown+=(_,k)=>{if(k.Key==Key.Escape){k.Handled=true;Close();}};Loaded+=(_,_)=>search.Focus();Refresh();}
 void Refresh(){if(refreshing)return;refreshing=true;try{foreach(Button b in modes.Children){bool active=Equals(b.Content,Words.T(mode));if(active)modeTrack.Select(b);b.SetResourceReference(ForegroundProperty,active?"brand":"muted");}
    bool em=mode=="Emoji";
    if(em){compactTools.Visibility=Visibility.Collapsed;details.Children.Clear();}
    library.Visibility=detailScroll.Visibility=filter.Visibility=em?Visibility.Collapsed:Visibility.Visible;emojiScroll.Visibility=em?Visibility.Visible:Visibility.Collapsed;insert.Visibility=mode is "管理" or "Emoji"?Visibility.Collapsed:Visibility.Visible;if(em){emojiGrid.Children.Clear();chosenEmoji=null;insert.IsEnabled=false;int n=0;foreach(var row in Emoji.Where(x=>x.Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)||EmojiText(x).Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase))){var g=row.Split(' ')[0];var b=B(g,()=>{chosenEmoji=g;Safe(Choose);});b.Width=48;b.Height=45;b.Padding=new Thickness(4);b.Content=StickerMessage.EmojiView(g,25);b.ToolTip=EmojiText(row);AutomationProperties.SetName(b,g+" "+b.ToolTip);emojiGrid.Children.Add(b);n++;}status.Text=n==0?Words.T("没有找到匹配的 Emoji。"):Words.English?$"{n} emoji · Click to {(editor==null?"copy":"insert")}":$"{n} 个 Emoji · 选择即可{(editor==null?"复制":"插入草稿")}";return;}var previous=(list.SelectedItem as StickerAsset)?.Id;string group=filter.SelectedItem as string??"全部";var all=engine.Search();filter.ItemsSource=new[]{"全部","MIU","我的","收藏","最近"}.Concat(all.Select(x=>x.Category)).Distinct().ToArray();filter.SelectedItem=filter.Items.Contains(group)?group:"全部";var items=engine.Search(search.Text,filter.SelectedItem as string);list.ItemsSource=items;list.SelectedItem=items.FirstOrDefault(x=>x.Id==previous)??items.FirstOrDefault();if(list.SelectedItem!=null)list.ScrollIntoView(list.SelectedItem);status.Text=items.Count==0?Words.T("没有找到贴纸。可更换分类或从管理页导入。"):Words.English?$"{items.Count} stickers · MIU {all.Count(x=>x.Builtin)} · Custom {all.Count(x=>!x.Builtin)}":$"{items.Count} 个贴纸 · MIU {all.Count(x=>x.Builtin)}　自定义 {all.Count(x=>!x.Builtin)}";Preview();}catch(Exception ex){status.Text=U.Safe(ex.Message);}finally{refreshing=false;}}
 void Preview(){
    details.Children.Clear();detailScroll.ScrollToTop();compactTools.Children.Clear();
    compactTools.Visibility=compact&&mode=="管理"?Visibility.Visible:Visibility.Collapsed;
    var a=list.SelectedItem as StickerAsset;insert.IsEnabled=a!=null;
    if(a!=null){
        var player=engine.View(a.Id);
        if(compact)player.Width=player.Height=88;
        details.Children.Add(new PreviewStage(player,compact?102:136));
        var name=Label(a.Builtin?Words.T(a.Name):a.Name,15,"ink");
        name.Margin=new Thickness(2,8,2,0);name.FontWeight=FontWeights.SemiBold;name.TextAlignment=TextAlignment.Center;details.Children.Add(name);
        var info=Label(Words.English?$"{(a.Builtin?Words.T(a.Category):a.Category)} · Used {a.Uses} times":$"{a.Category} · 已使用 {a.Uses} 次",12,"muted");
        info.Margin=new Thickness(0,2,0,9);info.TextAlignment=TextAlignment.Center;details.Children.Add(info);
    }
    if(mode!="管理")return;
    var bar=compact?compactTools:new UniformGrid{Columns=2};
    if(!compact)details.Children.Add(bar);
    void AddTool(Button b,string code){
        if(compact){
            b.ToolTip=b.Content;b.Content=code;b.FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
            b.FontSize=15;b.MinHeight=33;b.Padding=new Thickness(0);b.Margin=new Thickness(2,0,2,0);
        }
        bar.Children.Add(b);
    }
    void Tool(string label,string code,Action run){
        var b=B(label,run);b.SetResourceReference(StyleProperty,"uiButton");
        b.Margin=new Thickness(2);b.Padding=new Thickness(3,2,3,4);b.MinHeight=33;b.FontSize=12;
        if(label=="移除…")b.SetResourceReference(ForegroundProperty,"danger");
        AddTool(b,code);
    }
    Tool("导入…","\uE8B5",Pick);Tool("文件夹…","\uE8B7",Folder);
    if(a!=null){
        Tool("编辑…","\uE70F",()=>Edit(a));
        Tool(a.Favorite?"取消收藏":"收藏",a.Favorite?"\uE735":"\uE734",()=>Safe(()=>{engine.Favorite(a.Id,!a.Favorite);Refresh();}));
        Tool("导出…","\uE74E",()=>Export(a));
        Tool("移除…","\uE74D",()=>Safe(()=>{
            if(Desk.Confirm(this,"移除贴纸",Words.English?$"Remove {(a.Builtin?Words.T(a.Name):a.Name)} from the library? The original file will be kept.":"从表情库移除“"+a.Name+"”？原始文件会保留。")){
                engine.Remove(a.Id);Refresh();
            }
        }));
    }
    var restore=B("恢复 MIU 默认…",()=>Safe(()=>{
        if(Desk.Confirm(this,"恢复 MIU 默认",Words.T("恢复内置贴纸及其初始标签和自动发送设置？"))){
            engine.RestoreDefaults();Refresh();
        }
    }));
    restore.FontSize=12;restore.Padding=new Thickness(2,0,2,2);restore.Margin=new Thickness(0,3,0,0);if(compact)AddTool(restore,"\uE72C");else details.Children.Add(restore);
 }
 void Choose(){string text=chosenEmoji;var a=list.SelectedItem as StickerAsset;if(mode=="管理")return;if(mode!="Emoji"){if(a==null)return;text=engine.Marker(a.Id);}if(text==null)return;if(editor!=null){if(!InsertText(editor,text)){status.Text=Words.T("草稿已满，无法继续插入。");return;}}else Clipboard.SetText(text);if(mode!="Emoji")engine.Use(a.Id);Close();}
 void Pick(){var f=new OpenFileDialog{Filter=(Words.English?"Sticker images":"表情图片")+"|*.png;*.gif;*.webp;*.apng",Multiselect=true};if(f.ShowDialog(this)==true)Import(f.FileNames);}void Folder(){var f=new OpenFolderDialog{Title=Words.T("选择表情文件夹")};if(f.ShowDialog(this)==true)Import(new[]{f.FolderName});}
 async void Import(string[] paths){if(busy)return;busy=true;mode="管理";Refresh();status.Text=Words.T("正在导入…");try{var result=await Task.Run(()=>{int ok=0,failed=0;string last="";var files=paths.SelectMany(p=>{StoragePaths.Plain(p);return Directory.Exists(p)?Directory.EnumerateFiles(p).Where(x=>new[]{".png",".apng",".gif",".webp"}.Contains(Path.GetExtension(x),StringComparer.OrdinalIgnoreCase)):new[]{p};});foreach(var file in files.Take(StickerEngine.MaxImports+1)){if(ok+failed==StickerEngine.MaxImports){last=Words.T("每次最多导入 192 个文件");break;}try{engine.Import(file);ok++;}catch(Exception ex){failed++;last=U.Safe(ex.Message);}}return Words.English?$"{ok} imported, {failed} failed. {last}":$"已导入 {ok} 个，失败 {failed} 个。 {last}";});if(IsVisible){Refresh();status.Text=result;}}catch(Exception ex){status.Text=U.Safe(ex.Message);}finally{busy=false;}}
 void Export(StickerAsset a){if(a.Builtin){new StickerExportDialog(this,engine,a).ShowDialog();return;}var ext=a.Extension;var f=new SaveFileDialog{FileName=a.Name,DefaultExt="."+ext,Filter=(Words.English?"Sticker":"贴纸")+$" (*.{ext})|*.{ext}"};if(f.ShowDialog(this)==true)Safe(()=>{engine.Export(a.Id,f.FileName);status.Text=Words.T("已导出贴纸。");});}
 void Edit(StickerAsset a){var p=new StackPanel{Margin=new Thickness(18,6,18,14)};var w=new Window{Owner=this,Resources=Resources,FontFamily=FontFamily,Title=Words.T("编辑贴纸"),SizeToContent=SizeToContent.Height,Width=370,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false};Desk.StickerWindow(w,p);TextBox Field(string tag,string value,int max){p.Children.Add(Label(Words.T(tag),12,"secondary"));var t=new TextBox{Text=value,MaxLength=max,Margin=new Thickness(0,3,0,8)};AutomationProperties.SetName(t,Words.T(tag));p.Children.Add(t);return t;}var name=Field("名称",a.Name,64);var cat=Field("分类",a.Category,32);var tags=Field("情绪标签（以空格分隔）",a.Tags,256);var allow=new CheckBox{Content=Words.T("允许 MIU 自动发送"),IsChecked=a.Automatic,Margin=new Thickness(0,3,0,10)};p.Children.Add(allow);var err=Label("",12,"secondary");p.Children.Add(err);p.Children.Add(B("保存",()=>{try{engine.Edit(a.Id,name.Text,cat.Text,tags.Text,allow.IsChecked==true);w.DialogResult=true;}catch(Exception ex){err.Text=U.Safe(ex.Message);}}));if(w.ShowDialog()==true)Refresh();}
}
