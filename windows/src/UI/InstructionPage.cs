using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using static Miu.WorkView;

namespace Miu;

sealed partial class Desk {
    readonly Dictionary<bool,string> instructionDrafts=new();
    bool editingVideo;

    void InstructionPage(){
        var intro=Text(L("仅在你要求反推、写提示词或分镜时使用。普通图片分析和视频问答不受影响。",
            "Applies only to prompt and storyboard requests. Other questions stay unchanged."),14,"secondary",true);
        intro.Margin=new Thickness(2,7,0,19);intro.LineHeight=22;canvas.Children.Add(intro);
        var panel=new StackPanel();
        var sheet=Pane(panel,0,"homeGlass",16);
        canvas.Children.Add(sheet);
        var head=new DockPanel{Margin=new Thickness(14,12,20,10)};
        var tabs=new StackPanel{Orientation=Orientation.Horizontal};
        var choice=new ChoiceTrack(tabs);
        DockPanel.SetDock(choice,Dock.Left);head.Children.Add(choice);
        var state=Text("",12,"muted");state.VerticalAlignment=VerticalAlignment.Center;
        state.HorizontalAlignment=HorizontalAlignment.Right;
        AutomationProperties.SetLiveSetting(state,AutomationLiveSetting.Polite);
        head.Children.Add(state);panel.Children.Add(head);

        void Rule(){
            var line=new Border{Height=1,Margin=new Thickness(19,0,19,0)};
            line.SetResourceReference(BackgroundProperty,"separator");panel.Children.Add(line);
        }
        Rule();
        var area=new Grid{Margin=new Thickness(20,15,16,14)};
        panel.Children.Add(area);
        Rule();
        var foot=new DockPanel{Margin=new Thickness(10,11,14,12)};panel.Children.Add(foot);
        var reset=Command(L("恢复默认","Restore default"),"\uE777",null);
        var save=Command(L("保存指令","Save"),"\uE73E",null,"primaryBtn");
        save.ToolTip=L("保存指令","Save instructions")+"   Ctrl+S";
        save.MinWidth=96;
        DockPanel.SetDock(save,Dock.Right);foot.Children.Add(save);
        DockPanel.SetDock(reset,Dock.Left);foot.Children.Add(reset);
        var count=Text("",12,"muted");count.VerticalAlignment=VerticalAlignment.Center;
        count.TextAlignment=TextAlignment.Right;count.Margin=new Thickness(0,0,14,0);foot.Children.Add(count);
        var editors=new Dictionary<bool,TextBox>();
        var buttons=new Dictionary<bool,Button>();

        void Update(string message=null){
            var box=editors[editingVideo];
            string value=box.Text.ReplaceLineEndings("\n");
            bool dirty=value!=ReverseInstructions.Current(s,editingVideo);
            if(dirty)instructionDrafts[editingVideo]=value;else instructionDrafts.Remove(editingVideo);
            bool empty=string.IsNullOrWhiteSpace(value),longText=value.Length>ReverseInstructions.Limit;
            save.IsEnabled=dirty&&!empty&&!longText;
            reset.IsEnabled=dirty||ReverseInstructions.Custom(s,editingVideo);
            state.Text=message??(empty?L("请填写指令或恢复默认","Enter instructions or restore the default"):
                longText?L("请缩短指令","Shorten your instructions"):
                dirty?L("未保存","Unsaved"):ReverseInstructions.Custom(s,editingVideo)?L("已自定义","Custom"):L("默认指令","Default"));
            state.SetResourceReference(TextBlock.ForegroundProperty,empty||longText?"warn":dirty?"brand":"secondary");
            count.Text=longText?$"{value.Length} / {ReverseInstructions.Limit}":value.Length+L(" 字"," characters");
        }
        void Commit(bool restore){
            var box=editors[editingVideo];
            try{
                ReverseInstructions.Save(s,editingVideo,restore?null:box.Text);
                if(restore){box.Text=ReverseInstructions.Default(editingVideo);box.ScrollToHome();}
                Update(restore?L("已恢复默认","Default restored"):L("已保存","Saved"));
            }catch(Exception ex){Note(L("保存失败，修改仍保留。","Could not save. Your edits are still here. ")+U.Safe(ex.Message));}
        }
        save.Click+=(_,_)=>Commit(false);reset.Click+=(_,_)=>Commit(true);
        void ShowEditor(bool video){
            editingVideo=video;
            choice.Select(buttons[video]);
            foreach(var (key,button) in buttons){
                editors[key].Visibility=key==video?Visibility.Visible:Visibility.Collapsed;
                foreach(TextBlock label in ((StackPanel)button.Content).Children)
                    label.SetResourceReference(TextBlock.ForegroundProperty,key==video?"brand":"secondary");
            }
            Update();
            if(area.IsLoaded)Material.Fade(editors[video],155,.7);
        }
        foreach(bool video in new[]{false,true}){
            string name=video?L("视频","Video"):L("图片","Image");
            var tab=Command(name,video?"\uE714":"\uE91B",()=>ShowEditor(video),"sectionTab");
            tab.MinWidth=86;tab.Padding=new Thickness(12,0,12,0);tab.Margin=new Thickness(1,1,4,2);
            tabs.Children.Add(tab);buttons[video]=tab;
            var editor=Input(video?L("视频反推指令","Video prompt instructions"):L("图片反推指令","Image prompt instructions"),
                L("写下希望 MIU 遵循的要求…","Describe how MIU should write your prompt…"),
                instructionDrafts.GetValueOrDefault(video)??ReverseInstructions.Current(s,video));
            editor.Style=(Style)FindResource("homeEditor");editor.FontSize=15;
            editor.AcceptsReturn=true;editor.TextWrapping=TextWrapping.Wrap;editor.VerticalContentAlignment=VerticalAlignment.Top;
            editor.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;editor.Padding=new Thickness(0);
            TextBlock.SetLineHeight(editor,25);
            editor.TextChanged+=(_,_)=>{if(editingVideo==video)Update();};
            editor.PreviewKeyDown+=(_,a)=>{
                if(a.Key==Key.S&&Keyboard.Modifiers==ModifierKeys.Control){a.Handled=true;if(save.IsEnabled)Commit(false);}
            };
            editor.IsKeyboardFocusWithinChanged+=(_,a)=>sheet.SetResourceReference(Border.BorderBrushProperty,(bool)a.NewValue?"focus":"separator");
            area.Children.Add(editor);editors[video]=editor;
        }
        void Resize(object sender,SizeChangedEventArgs args)=>area.Height=Math.Clamp(scroll.ActualHeight-intro.ActualHeight-205,165,382);
        sheet.Loaded+=(_,_)=>{scroll.SizeChanged+=Resize;Resize(null,null);};
        sheet.Unloaded+=(_,_)=>scroll.SizeChanged-=Resize;
        ShowEditor(editingVideo);
    }
}
