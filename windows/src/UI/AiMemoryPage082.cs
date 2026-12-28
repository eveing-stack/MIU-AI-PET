using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using static Miu.WorkView;

namespace Miu;

sealed partial class Desk
{
    internal void ImportAiPage082(Action saved)
    {
        var shade=new Grid{Background=new SolidColorBrush(Color.FromArgb(72,14,29,54))};
        var page=ChatGrid(GridLength.Auto,GridLength.Auto,Fill,GridLength.Auto);
        var top=new DockPanel();
        var close=Command(Words.T("关闭"),"\uE711",()=>dismissOverlay?.Invoke(),"auxBtn",true);
        DockPanel.SetDock(close,Dock.Right);top.Children.Add(close);
        var title=Text(L("从其他 AI 带入记忆","Bring memories from another AI"),20);
        title.VerticalAlignment=VerticalAlignment.Center;top.Children.Add(title);ChatRow(page,top,0);
        var intro=Text("",13,"secondary",true);intro.Margin=new Thickness(0,8,18,17);ChatRow(page,intro,1);
        var main=new Grid();ChatRow(page,main,2);
        var footer=new DockPanel{Margin=new Thickness(0,14,0,0)};ChatRow(page,footer,3);
        var state=Text("",12,"secondary",true);state.VerticalAlignment=VerticalAlignment.Center;state.Margin=new Thickness(4,0,10,0);
        var input=new TextBox{AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            Tag=L("把 AI 返回的完整内容粘贴在这里。","Paste the complete response here."),Padding=new Thickness(9),FontSize=14};
        AutomationProperties.SetName(input,L("AI 返回的内容","AI response"));
        var paste=ChatGrid(GridLength.Auto,Fill,GridLength.Auto,Fill);
        void Bar(string caption,Button button,int index){
            var bar=new DockPanel{Margin=new Thickness(0,index==0?0:12,0,7)};
            DockPanel.SetDock(button,Dock.Right);bar.Children.Add(button);
            var heading=Text(caption,15);heading.VerticalAlignment=VerticalAlignment.Center;bar.Children.Add(heading);ChatRow(paste,bar,index);
        }
        Bar(L("1   发给常用的 AI","1   Ask your usual AI"),Command(L("复制模板","Copy template"),"\uE8C8",
            ()=>ChatCopy.Text(AiMemory082.Template,t=>state.Text=Words.T(t)),"primaryBtn"),0);
        var template=new TextBox{Text=AiMemory082.Template,TextWrapping=TextWrapping.Wrap,IsReadOnly=true,
            Padding=new Thickness(8),FontSize=13,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        template.SetResourceReference(BackgroundProperty,"surface2");template.SetResourceReference(ForegroundProperty,"secondary");
        ChatRow(paste,template,1);
        Bar(L("2   粘贴回复","2   Paste the response"),Command(Words.T("粘贴"),"\uE77F",()=>{
            try{if(Clipboard.ContainsText()){input.Text=Clipboard.GetText();input.Focus();}else state.Text=L("剪贴板里没有文字。","There is no text on the clipboard.");}
            catch(Exception){state.Text=L("暂时无法读取剪贴板，请再试一次。","Clipboard busy. Please try again.");}
        }),2);
        ChatRow(paste,input,3);
        var review=Command(L("预览并选择","Review and select"),"\uE76C",null,"primaryBtn");
        review.IsEnabled=false;input.TextChanged+=(_,_)=>review.IsEnabled=!string.IsNullOrWhiteSpace(input.Text);
        void Footer(Button apply,Button back=null){
            footer.Children.Clear();
            DockPanel.SetDock(apply,Dock.Right);footer.Children.Add(apply);
            if(back!=null){DockPanel.SetDock(back,Dock.Right);footer.Children.Add(back);}
            footer.Children.Add(state);
        }
        void Start(){
            intro.Text=L("把模板发给豆包、ChatGPT、Gemini 或 DeepSeek。它只能整理自己能看到的内容，资料不足时可以留空。",
                "Send the template to Doubao, ChatGPT, Gemini or DeepSeek. It can use only information available to it and can leave unknowns blank.");
            state.Text=L("MIU 在本机解析，确认导入后才会保存。","MIU reads the reply locally and saves only what you confirm.");
            main.Children.Clear();main.Children.Add(paste);Footer(review);
        }
        void Preview(AiMemory082 value){
            int total=value.Memories.Count;
            state.Text=L($"跳过 {value.Duplicates} 项重复内容，拦截 {value.Blocked} 项敏感或过长内容。",
                $"Skipped {value.Duplicates} duplicates and blocked {value.Blocked} sensitive or oversized entries.");
            if(total==0&&value.Persona==""){
                state.Text=value.Blocked+value.Duplicates==0
                    ?L("对方没有返回可用的记忆或人设。可以先告诉它想长期保留的偏好，再发一次模板。","No profile or memories came back. Tell the AI which preferences to keep, then send the template again.")
                    :L("没有可导入的新内容。","Nothing new to import. ")+state.Text;
                return;
            }
            intro.Text=L("请核对每一项。人设会影响 MIU 之后的回答，只有勾选后才会追加到现有系统提示词。","Review each item. A selected profile changes future replies and will be appended to your current system prompt.");
            var list=new StackPanel{Margin=new Thickness(0,0,10,0)};
            main.Children.Clear();main.Children.Add(new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
            var choices=new List<(CheckBox Flag,string Text)>();
            var profile=new CheckBox{Content=L("追加人设提示词","Append profile to my system prompt"),IsChecked=false,Margin=new Thickness(1,3,0,9)};
            var profileText=new TextBox{Text=value.Persona,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,MinHeight=80,MaxHeight=168,
                VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Padding=new Thickness(7),Margin=new Thickness(1,0,1,15)};
            AutomationProperties.SetName(profileText,L("待导入人设","Profile to import"));
            if(value.Persona!=""){list.Children.Add(profile);list.Children.Add(profileText);}
            var all=Command(L("取消全选","Clear selection"),"\uE8B3",null);
            var heading=Text("",16);heading.VerticalAlignment=VerticalAlignment.Center;
            if(total>0){
                var bar=new DockPanel{Margin=new Thickness(0,0,0,5)};
                DockPanel.SetDock(all,Dock.Right);bar.Children.Add(all);bar.Children.Add(heading);list.Children.Add(bar);
            }
            var apply=Command(L("确认导入","Import selection"),"\uE73E",null,"primaryBtn");
            void Update(){
                int n=choices.Count(entry=>entry.Flag.IsChecked==true);
                heading.Text=L("长期记忆","Memories")+"    "+n+" / "+total;
                if(all.Content is StackPanel row)row.Children.OfType<TextBlock>().Last().Text=n==total?L("取消全选","Clear selection"):L("全选","Select all");
                apply.IsEnabled=n>0||profile.IsChecked==true&&!string.IsNullOrWhiteSpace(profileText.Text);
            }
            foreach(string text in value.Memories){
                var flag=new CheckBox{IsChecked=true,Margin=new Thickness(0,0,12,0),VerticalAlignment=VerticalAlignment.Top};
                AutomationProperties.SetName(flag,Data.Short(text,60));
                var line=new DockPanel{Margin=new Thickness(2,11,4,11)};
                line.Children.Add(flag);line.Children.Add(Text(text,14,"ink",true));list.Children.Add(line);
                var rule=new Border{Height=1};rule.SetResourceReference(Border.BackgroundProperty,"separator");list.Children.Add(rule);
                choices.Add((flag,text));flag.Click+=(_,_)=>Update();
            }
            all.Click+=(_,_)=>{bool on=choices.Any(x=>x.Flag.IsChecked!=true);foreach(var x in choices)x.Flag.IsChecked=on;Update();};
            profile.Click+=(_,_)=>Update();profileText.TextChanged+=(_,_)=>Update();Update();
            apply.Click+=(_,_)=>{
                try{
                    var result=e.Books.ImportAi082(profile.IsChecked==true?profileText.Text:"",choices.Where(x=>x.Flag.IsChecked==true).Select(x=>x.Text));
                    dismissOverlay?.Invoke();saved?.Invoke();
                    Notice082(L($"已导入 {result.Count} 条记忆",$"Imported {result.Count} memories")+(result.Profile?L("，已追加人设。"," and appended your profile."):""));
                }catch(Exception ex){state.Text=U.Safe(ex.Message);}
            };
            Footer(apply,Command(L("返回","Back"),"\uE72B",()=>{Start();input.Focus();}));apply.Focus();
        }
        review.Click+=(_,_)=>{
            try{Preview(AiMemory082.Parse(input.Text,e.Books,s.Prompt));}catch(Exception ex){state.Text=U.Safe(ex.Message);}
        };
        Start();
        var panel=Pane(page,23,"menu",21);panel.MaxWidth=770;panel.MaxHeight=710;panel.Margin=new Thickness(30);
        shade.Children.Add(panel);Overlay(shade,panel,close);
    }
}
