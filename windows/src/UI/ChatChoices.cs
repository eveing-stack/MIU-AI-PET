using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using static Miu.WorkView;

namespace Miu;

sealed partial class Desk
{
    Button effortButton;
    TextBlock chatModelName,effortName;
    EffortBadge effortBadge;
    Brush EffortColor=>(Brush)FindResource("brand");

    FrameworkElement ChatChoices(){
        var line=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        modelButton=ChatAction(L("选择模型","Choose model"),PickChatModel);
        chatModelName=WorkView.Text("",12.5,"secondary");chatModelName.MaxWidth=156;
        chatModelName.VerticalAlignment=VerticalAlignment.Center;
        var model=new StackPanel{Orientation=Orientation.Horizontal};
        model.Children.Add(chatModelName);
        var chevron=Glyph("E70D",10);chevron.Margin=new Thickness(6,0,0,0);model.Children.Add(chevron);
        modelButton.ContentTemplate=null;modelButton.Content=model;line.Children.Add(modelButton);
        effortButton=ChatAction(L("思考强度","Reasoning effort"),PickEffort);
        effortButton.Padding=new Thickness(5,0,9,0);effortButton.Height=35;
        effortButton.Margin=new Thickness(2,0,7,0);
        var mark=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        effortBadge=new EffortBadge();mark.Children.Add(effortBadge);
        effortName=WorkView.Text("",13,"brand");effortName.FontWeight=FontWeights.SemiBold;
        effortName.Margin=new Thickness(5,0,5,1);effortName.VerticalAlignment=VerticalAlignment.Center;
        mark.Children.Add(effortName);
        var up=Glyph("E70E",9);up.SetResourceReference(TextBlock.ForegroundProperty,"brand");mark.Children.Add(up);
        effortButton.ContentTemplate=null;effortButton.Content=mark;line.Children.Add(effortButton);
        return line;
    }

    void UpdateChoices(){
        string model=s.Model(ChatRole(DraftFor(conversationId)));
        chatModelName.Text=string.IsNullOrEmpty(model)?L("选择模型","Choose model"):model;
        modelButton.ToolTip=L("切换模型","Choose model")+(model==""?"":"  ·  "+model);
        int index=Reasoning.Index(s);
        effortName.Text=Reasoning.Name(index);
        effortBadge.SetLevel(index);
        effortButton.SetResourceReference(Control.BackgroundProperty,index==4?"thoughtSurface":"hover");
        effortButton.SetResourceReference(Control.BorderBrushProperty,index==4?"thoughtEdge":"hair");
        var note=e.AI.EffortNote(model);
        effortButton.ToolTip=L("思考强度","Reasoning effort")+"  ·  "+effortName.Text+(note==""?"":"\n"+note);
        AutomationProperties.SetHelpText(effortButton,(string)effortButton.ToolTip);
    }

    void ChatSheet(FrameworkElement content,UIElement focus,double width){
        var shade=new Grid{Background=Brushes.Transparent,ClipToBounds=true};
        var scroller=new ScrollViewer{Content=content,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        var sheet=Glass(scroller,"flyoutSurface",17,7);
        sheet.SetResourceReference(Border.BorderBrushProperty,"choiceEdge");
        var box=ComposerSurface(sheet);
        box.HorizontalAlignment=HorizontalAlignment.Left;box.VerticalAlignment=VerticalAlignment.Bottom;
        shade.Children.Add(box);
        void Place(){
            const double gap=16;
            if(!effortButton.IsVisible||!shade.IsVisible||!glassScene.IsAncestorOf(effortButton))return;
            var anchor=focus is EffortSlider?effortButton:modelButton;
            var p=anchor.TranslatePoint(new Point(anchor.ActualWidth*.5,0),shade);
            var origin=chatComposer.TranslatePoint(new Point(0,0),shade);
            box.Width=Math.Min(width,Math.Max(1,shade.ActualWidth-2*gap));
            double edge=Math.Max(gap,Math.Min(shade.ActualWidth-gap,origin.X+chatComposer.ActualWidth)-box.Width);
            double x=Math.Clamp(p.X-box.Width*.70,gap,edge);
            double y=Math.Clamp(origin.Y-10,gap,Math.Max(gap,shade.ActualHeight-gap));
            box.MaxHeight=Math.Max(1,y-gap);
            box.Margin=new Thickness(x,0,0,Math.Max(gap,shade.ActualHeight-y));
        }
        shade.SizeChanged+=(_,_)=>Place();
        shade.Loaded+=(_,_)=>{Place();focus.Focus();};
        menuVisible=true;Overlay(shade,box,focus);
    }

    void PickChatModel(){
        if(SessionLocked||!CurrentChat(conversationId))return;
        dismissOverlay?.Invoke();
        string sid=conversationId;
        var draft=DraftFor(sid);
        var items=new StackPanel();
        var heading=WorkView.Text(L("对话模型","Chat model"),12,"muted");heading.Margin=new Thickness(11,6,0,6);items.Children.Add(heading);
        Button chosen=null;
        foreach(var (role,zh,en,icon) in new[]{
            ("auto","跟随附件类型","Automatic","E945"),("chat","日常聊天","Chat","E8BD"),("reason","深度推理","Reasoning","EA80"),
            ("vision","视觉","Vision","E91B"),("files","文件分析","Documents","E8A5"),("code","代码","Code","E943")}){
            bool selected=role==draft.Role;
            var model=s.Model(role=="auto"?draft.File?.Png!=null?"vision":draft.File?.Text!=null?"files":"chat":role);
            var line=new DockPanel{Height=39};
            var symbol=Glyph(icon,15);symbol.Width=21;symbol.Margin=new Thickness(0,0,8,0);line.Children.Add(symbol);
            string roleName=L(zh,en);
            var name=WorkView.Text(roleName,13,selected?"brand":"ink");
            name.Width=Words.English?103:96;name.VerticalAlignment=VerticalAlignment.Center;
            if(selected)name.FontWeight=FontWeights.SemiBold;
            line.Children.Add(name);
            var check=Glyph("E73E",13);check.Width=20;check.Opacity=selected?1:0;check.SetResourceReference(ForegroundProperty,"brand");DockPanel.SetDock(check,Dock.Right);line.Children.Add(check);
            var value=WorkView.Text(model==""?L("未配置","Not set"):model,12.5,"secondary");
            value.Margin=new Thickness(0,0,5,0);value.VerticalAlignment=VerticalAlignment.Center;line.Children.Add(value);
            var row=Btn("",()=>{
                dismissOverlay?.Invoke();
                if(CurrentChat(sid)&&!SessionLocked){draft.Role=role;RefreshStage();}
            });
            row.Style=(Style)FindResource("pageAction");row.Content=line;
            row.IsEnabled=model!=""&&(draft.File?.Png==null||role is "auto" or "vision");
            row.Opacity=row.IsEnabled?1:.62;
            row.ToolTip=roleName+(model==""?"":"  ·  "+model);
            AutomationProperties.SetName(row,roleName);AutomationProperties.SetHelpText(row,(string)row.ToolTip);
            if(selected&&row.IsEnabled)chosen=row;
            var wrap=new Border{CornerRadius=new CornerRadius(10),Child=row};
            if(selected)wrap.SetResourceReference(Border.BackgroundProperty,"navHighlight");
            items.Children.Add(wrap);
        }
        var rule=new Border{Height=1,Margin=new Thickness(9,5,9,5)};
        rule.SetResourceReference(Border.BackgroundProperty,"separator");items.Children.Add(rule);
        var manage=Command(L("管理模型连接","Manage connections"),"\uE713",()=>{dismissOverlay?.Invoke();Select("模型");},"pageAction");
        manage.HorizontalContentAlignment=HorizontalAlignment.Left;items.Children.Add(manage);
        ChatSheet(items,chosen??manage,372);
    }

    void PickEffort(){
        if(SessionLocked||!CurrentChat(conversationId))return;
        dismissOverlay?.Invoke();
        var control=EffortControl(true,out var slider);
        ChatSheet(control,slider,424);
    }

    FrameworkElement EffortControl(bool chat,out EffortSlider focus){
        var panel=new StackPanel{MaxWidth=428,Margin=new Thickness(2,1,2,3)};
        var slider=focus=new EffortSlider(Reasoning.Index(s));
        var header=new DockPanel{Height=36,Margin=new Thickness(14,4,14,0)};
        panel.Children.Add(header);
        var title=WorkView.Text("",14,"brand");title.FontWeight=FontWeights.SemiBold;
        title.Margin=new Thickness(12,0,0,0);title.VerticalAlignment=VerticalAlignment.Center;
        DockPanel.SetDock(title,Dock.Right);header.Children.Add(title);
        var caption=WorkView.Text(L("思考强度","Reasoning effort"),14.5);
        caption.FontWeight=FontWeights.SemiBold;caption.VerticalAlignment=VerticalAlignment.Center;
        header.Children.Add(caption);
        var hint=WorkView.Text("",12,"muted");hint.Margin=new Thickness(6,0,0,0);
        hint.TextAlignment=TextAlignment.Right;hint.VerticalAlignment=VerticalAlignment.Center;
        header.Children.Add(hint);
        panel.Children.Add(slider);
        var stops=new UniformGrid{Columns=Reasoning.Levels.Length,Margin=new Thickness(0,-3,0,0)};panel.Children.Add(stops);
        var captions=new TextBlock[Reasoning.Levels.Length];
        for(int i=0;i<captions.Length;i++){
            int level=i;
            var stop=ChatAction(Reasoning.Name(i),()=>slider.Value=level);
            stop.MinHeight=29;stop.Padding=new Thickness(0);
            stop.ContentTemplate=null;stop.Content=captions[i]=WorkView.Text(Reasoning.Name(i),13,"secondary");stops.Children.Add(stop);
        }
        void Update(){
            int index=(int)slider.Value;
            title.Text=Reasoning.Name(index);
            hint.Text=index switch{
                0=>L("由模型决定","Model default"),
                1=>L("简短问答","Quick replies"),
                2=>L("日常写作","Everyday writing"),
                3=>L("多步分析","Complex tasks"),
                _=>L("深入推演","Deep reasoning")
            };
            if(chat&&index!=Reasoning.Index(s)){Material.Fade(title,135,.55);Material.Fade(hint,135,.55);}
            AutomationProperties.SetItemStatus(slider,title.Text+" · "+hint.Text);
            for(int i=0;i<captions.Length;i++){
                captions[i].Foreground=i==index?EffortColor:(Brush)FindResource("secondary");
                captions[i].FontWeight=i==index?FontWeights.SemiBold:FontWeights.Normal;
            }
        }
        slider.ValueChanged+=(_,_)=>Update();Update();
        slider.Commit+=index=>{
            int previous=Reasoning.Index(s);
            if(index==previous)return;
            s.S["effort"]=Reasoning.Levels[index];
            try{s.Save();}
            catch(Exception ex) when(ex is System.IO.IOException or UnauthorizedAccessException){
                s.S["effort"]=Reasoning.Levels[previous];slider.Value=previous;
                Note(L("未能保存思考强度，请检查本机存储。","Couldn't save reasoning effort. Check local storage."));return;
            }
            if(chat&&MountedChat)UpdateChoices();
        };
        return panel;
    }

    void ReasoningSettings(){
        var grid=new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition());grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.RowDefinitions.Add(new RowDefinition());grid.RowDefinitions.Add(new RowDefinition());
        var intro=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(5,5,12,5)};
        intro.Children.Add(WorkView.Text(L("思考强度","Reasoning effort"),17));
        var hint=WorkView.Text(L("与聊天同步，调整后自动保存。强度越高，回复可能越慢，也可能消耗更多额度。","Changes sync with chat and save automatically. More reasoning can take longer and use more tokens."),13,"secondary",true);
        hint.Margin=new Thickness(0,6,0,0);intro.Children.Add(hint);grid.Children.Add(intro);
        var slider=EffortControl(false,out _);grid.Children.Add(slider);
        grid.SizeChanged+=(_,ev)=>{
            bool wide=ev.NewSize.Width>=665;
            Grid.SetColumnSpan(intro,wide?1:2);Grid.SetColumn(slider,wide?1:0);Grid.SetColumnSpan(slider,wide?1:2);Grid.SetRow(slider,wide?0:1);
        };
        canvas.Children.Add(Pane(grid,12));
    }
}