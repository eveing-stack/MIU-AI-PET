using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;

namespace Miu;

sealed partial class Desk {
    Action dismissOverlay;
    bool menuVisible;

    void Overlay(Grid shade,FrameworkElement pane,UIElement focus,Action dismissed=null){
        studio?.CloseStage();
        CloseNotice082();
        var previous=Keyboard.FocusedElement;
        WindowChrome.SetIsHitTestVisibleInChrome(shade,true);
        KeyboardNavigation.SetTabNavigation(shade,KeyboardNavigationMode.Cycle);
        KeyboardNavigation.SetDirectionalNavigation(shade,KeyboardNavigationMode.Cycle);
        void Close(){
            if(TransferActive082||dismissOverlay!=Close)return;
            menuVisible=false;dismissOverlay=null;glassScene.Children.Remove(shade);root.IsEnabled=true;
            if(IsVisible&&previous is UIElement {IsVisible:true} node)node.Focus();
            dismissed?.Invoke();
        }
        dismissOverlay=Close;
        shade.MouseLeftButtonDown+=(_,k)=>{if(k.OriginalSource==shade){k.Handled=true;Close();}};
        shade.PreviewKeyDown+=(_,k)=>{if(k.Key==Key.Escape){k.Handled=true;Close();}};
        glassScene.Children.Add(shade);root.IsEnabled=false;focus.Focus();Enter(pane);
    }

    void MenuR(){
        if(dismissOverlay!=null){dismissOverlay();return;}
        var shade=new Grid{Background=Brushes.Transparent};
        var items=new StackPanel();
        var sheet=Glass(items,"flyoutSurface",15,6);
        sheet.SetResourceReference(Border.BorderBrushProperty,"choiceEdge");
        var box=ComposerSurface(sheet);box.Width=208;
        box.HorizontalAlignment=HorizontalAlignment.Right;box.VerticalAlignment=VerticalAlignment.Top;
        shade.Children.Add(box);
        shade.SizeChanged+=(_,a)=>{
            var p=pageMenu.TranslatePoint(new Point(pageMenu.ActualWidth,pageMenu.ActualHeight),glassScene);
            box.Margin=new Thickness(0,p.Y+5,Math.Max(12,a.NewSize.Width-p.X),0);
        };
        void Item(string label,string code,Action action,string shortcut=""){
            var content=new DockPanel();
            var icon=Glyph(code,15);icon.Width=18;icon.Margin=new Thickness(0,0,9,0);
            content.Children.Add(icon);
            if(shortcut.Length>0){
                var hint=Ink(shortcut,11.5,"muted");DockPanel.SetDock(hint,Dock.Right);content.Children.Add(hint);
            }
            var name=Ink(label,13);name.Margin=new Thickness(0,0,0,2);content.Children.Add(name);
            var b=Btn("",()=>{dismissOverlay?.Invoke();action();});
            b.Style=(Style)FindResource("pageAction");b.Content=content;
            AutomationProperties.SetName(b,Words.T(label));items.Children.Add(b);
        }
        Item("查找功能","E721",PaletteR,"Ctrl+K");
        Item("打开聊天气泡","E8F2",()=>e.Dispatch("bubble"));
        var split=new Border{Height=1,Margin=new Thickness(10,4,10,4)};
        split.SetResourceReference(Border.BackgroundProperty,"hair");items.Children.Add(split);
        Item("备份与换机","E895",()=>Select("迁移"));
        Item("关于 MIU","E946",()=>Select("关于"));
        menuVisible=true;
        Overlay(shade,box,items.Children[0]);
    }

    void PaletteR(){
        if(dismissOverlay!=null){
            bool fromMenu=menuVisible;
            dismissOverlay();if(!fromMenu)return;
        }
        var shade=new Grid{Background=Material.B(dark?"#76040812":"#36233254")};
        var panel=new DockPanel{LastChildFill=true};
        var surface=Glass(panel,"flyoutSurface",18,0);
        surface.SetResourceReference(Border.BorderBrushProperty,"choiceEdge");
        var box=ComposerSurface(surface);box.MaxWidth=530;box.MaxHeight=420;
        box.VerticalAlignment=VerticalAlignment.Top;
        shade.SizeChanged+=(_,a)=>box.Margin=new Thickness(32,Math.Max(54,(a.NewSize.Height-440)*.5),32,44);
        shade.Children.Add(box);
        var row=new DockPanel{Margin=new Thickness(18,10,13,10)};
        DockPanel.SetDock(row,Dock.Top);panel.Children.Add(row);
        var icon=Glyph("E721",17);icon.Margin=new Thickness(0,0,12,0);row.Children.Add(icon);
        var close=Btn("Esc",()=>dismissOverlay?.Invoke());close.Style=(Style)FindResource("auxBtn");
        close.FontSize=12;close.Margin=new Thickness(0);close.Padding=new Thickness(9,0,9,1);
        AutomationProperties.SetName(close,Words.T("关闭"));DockPanel.SetDock(close,Dock.Right);row.Children.Add(close);
        var field=new TextBox{Style=(Style)FindResource("homeEditor"),VerticalAlignment=VerticalAlignment.Center,
            MaxLines=1,FontSize=16,Margin=new Thickness(0,0,9,2)};
        AutomationProperties.SetName(field,Words.T("查找功能"));
        field.Tag=Words.T("输入功能或页面名称…");row.Children.Add(field);
        var rule=new Border{Height=1};rule.SetResourceReference(Border.BackgroundProperty,"separator");
        DockPanel.SetDock(rule,Dock.Top);panel.Children.Add(rule);
        var host=new Grid{Margin=new Thickness(8)};
        var list=new ListBox{Background=Brushes.Transparent};
        list.SetResourceReference(ForegroundProperty,"ink");
        AutomationProperties.SetName(list,Words.T("搜索结果"));
        var empty=Ink("没有匹配的功能，换个关键词试试。",14,"muted");
        empty.HorizontalAlignment=HorizontalAlignment.Center;empty.VerticalAlignment=VerticalAlignment.Center;
        host.Children.Add(list);host.Children.Add(empty);panel.Children.Add(host);
        void Go(){
            if(list.SelectedItem is not ListBoxItem {Tag:string id})return;
            dismissOverlay?.Invoke();Select(id);
        }
        var ids=new[]{"首页","聊天","活动"}.Concat(subpages.Values.SelectMany(v=>v)).Append("桌宠随机表情").Distinct();
        var rows=ids.Select(id=>{
            string name=id=="桌宠随机表情"?WorkView.L("桌宠随机表情","Random desktop stickers"):DisplayR(id),major=Major(id);
            var content=new DockPanel();
            var symbol=id switch {
                "外观工作室"=>"E790","渲染与画质"=>"E7F4","执行日志"=>"E9D9","浏览器"=>"E774","附件分析"=>"E723","创作与提示词"=>"E70F","视频分析"=>"E714",
                "表情包" or "桌宠随机表情"=>"E899","快捷键"=>"E765","关于"=>"E946","用量与预算"=>"E9D2","存储"=>"EDA2",
                "反推指令"=>"E70F","迁移"=>"E895","主动互动"=>"E7ED","人格调节"=>"E9E9",
                _=>pages.TryGetValue(id,out var info)?info.icon:navIcons[Array.IndexOf(sectionsR,major)]
            };
            var glyph=Glyph(symbol,15);glyph.Margin=new Thickness(6,0,11,0);
            content.Children.Add(glyph);
            if(major!=id){
                var group=Ink(major,12,"muted");group.Margin=new Thickness(10,0,7,2);
                DockPanel.SetDock(group,Dock.Right);content.Children.Add(group);
            }
            var title=Ink(name,14);title.Margin=new Thickness(0,0,0,2);content.Children.Add(title);
            var item=new ListBoxItem{Content=content,Tag=id,MinHeight=39};
            AutomationProperties.SetName(item,Words.T(name));
            item.MouseLeftButtonUp+=(_,k)=>{k.Handled=true;list.SelectedItem=item;Go();};
            var extra=id switch {
                "关于"=>"GitHub 仓库地址 检查更新 启动时检查更新 更新日志 问题反馈 check for updates release history report an issue",
                "桌宠随机表情"=>"点击随机表情 待机随机表情 待机随机切换表情 待机间隔 待机表情也播放音效 待机音效 点击随机表情包 待机随机表情包 random sticker on click random sticker while idle idle interval play sounds for idle stickers",
                "表情包"=>"贴纸 emoji stickers","模型"=>"API URL 提供方 服务商 provider",
                "反推指令"=>"反推提示词 自定义指令 图片 视频 分镜 reverse prompt image video storyboard",
                "设置"=>"主题 语言 开机 启动 theme language startup","动画"=>"宠物 动画","外观工作室"=>"颜色 调色盘 灯光 光影 材质 皮肤 预设 外观 base color palette lights skins studio","渲染与画质"=>"刷新率 画质 性能 帧率 显卡 抗锯齿 fps gpu quality performance","声音"=>"声音 voice",_=>""
            };
            return (item,terms:string.Join(" ",id,name,major,Words.Translation(name),Words.Translation(major),extra));
        }).ToArray();
        void Filter(){
            var query=field.Text.Trim();
            list.ItemsSource=rows.Where(x=>x.terms.Contains(query,StringComparison.OrdinalIgnoreCase)).Select(x=>x.item).ToArray();
            bool any=list.Items.Count>0;
            host.MinHeight=any?0:90;empty.Visibility=any?Visibility.Collapsed:Visibility.Visible;
            if(any){list.SelectedIndex=0;list.ScrollIntoView(list.SelectedItem);}
        }
        field.TextChanged+=(_,_)=>Filter();
        shade.PreviewKeyDown+=(_,k)=>{
            if(k.Key==Key.Enter&&!close.IsKeyboardFocused){k.Handled=true;Go();}
            else if(k.Key is Key.Down or Key.Up&&list.Items.Count>0){
                k.Handled=true;list.SelectedIndex=Math.Clamp(list.SelectedIndex+(k.Key==Key.Down?1:-1),0,list.Items.Count-1);
                list.ScrollIntoView(list.SelectedItem);
            }
        };
        Filter();Overlay(shade,box,field);
    }
}
