using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using static Miu.WorkView;

namespace Miu;

sealed partial class Desk
{
    Action refreshDigest091;
    void MemorySummary091()=>ReadSummary091("");
    void ReadSummary091(string anchor){
        var books=e.Books;
        var parts=books.ActiveMemory091();
        var sections=MemoryDigest091.Build(parts);
        var root=ChatGrid(GridLength.Auto,Fill,GridLength.Auto);
        root.MinHeight=268;
        root.SetBinding(HeightProperty,new System.Windows.Data.Binding("ViewportHeight"){Source=scroll});
        root.Margin=new Thickness(0,0,5,0);
        scroll.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
        scroll.Content=root;scroll.ScrollToHome();

        var bar=new DockPanel{Margin=new Thickness(0,8,0,12)};
        ChatRow(root,bar,0);
        var layout=ChatGrid(Fill);
        layout.ColumnDefinitions.Add(new(){Width=GridLength.Auto});layout.ColumnDefinitions.Add(new(){Width=Fill});
        ChatRow(root,layout,1);
        var menu=new StackPanel{Margin=new Thickness(0,11,10,0)};
        var index=new ScrollViewer{Content=menu,Width=Words.English?192:162,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        layout.Children.Add(index);
        var article=new StackPanel{Margin=new Thickness(31,17,26,32)};
        var reader=new ScrollViewer{Content=article,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        var sheet=Pane(reader,1,"homeGlass",16);sheet.ClipToBounds=true;
        Grid.SetColumn(sheet,1);layout.Children.Add(sheet);
        var bottom=new DockPanel{Margin=new Thickness(0,11,0,4)};ChatRow(root,bottom,2);
        var search=Input(L("试问记忆","Test recall"),L("试问记忆，例如「我平时有什么爱好？」","Test recall, e.g. What are my hobbies?"));
        var test=Command(L("查看引用","Show matches"),"\uE721",null);
        var links=new List<(FrameworkElement heading,Button link)>();int current=-1;
        TextBox editing=null;string original="";
        bool CanLeave()=>editing==null||editing.Text.ReplaceLineEndings("\n").Trim()==original||Confirm(this,L("放弃修改？","Discard changes?"),
            L("这段摘要还没有保存。","You have unsaved changes in this section."));
        canLeaveMemory082=CanLeave;
        void Leave(Action action){if(CanLeave())action();else editing?.Focus();}
        void Reload(string key){if(ReferenceEquals(scroll.Content,root))ReadSummary091(key);}
        void Jump(int i){
            if(i<0||i>=links.Count)return;
            var offset=links[i].heading.TranslatePoint(new Point(0,0),article).Y;
            reader.ScrollToVerticalOffset(offset);Highlight(i);
        }
        var import=Command(L("从 AI 导入","Import from AI"),"\uE8B5",()=>Leave(()=>ImportAiPage082(()=>Reload(""))),"primaryBtn");
        var raw=Command(L("原始记录","Saved records"),"\uE8A5",()=>Leave(MemoryPage082));
        var copy=Command(L("复制摘要","Copy summary"),"\uE8C8",()=>ChatCopy.Text(string.Join("\n\n",sections.Select(x=>
            MemoryDigest091.Headed(MemoryDigest091.Label(x.Title),x.Body))),t=>Notice082(Words.T(t))),"auxBtn",true);
        copy.IsEnabled=sections.Count!=0;
        foreach(var button in new[]{import,raw,copy}){DockPanel.SetDock(button,Dock.Right);bar.Children.Add(button);}
        var title=Text(L("记忆摘要","Memory summary"),18);title.VerticalAlignment=VerticalAlignment.Center;
        title.Margin=new Thickness(0,0,13,0);DockPanel.SetDock(title,Dock.Left);bar.Children.Add(title);
        var latest=parts.OrderByDescending(p=>p.Item.At).FirstOrDefault()?.Item.Created;
        var stamp=Text(latest==null?L("在本机自动整理","Organized locally"):L("更新于 ","Updated ")+latest,12,"muted");
        stamp.VerticalAlignment=VerticalAlignment.Center;bar.Children.Add(stamp);
        var history=Command(L("变更记录","Changes"),"\uE81C",()=>Leave(()=>MemoryChanges091()));
        var privacy=Command(L("学习与隐私","Learning & privacy"),"\uE72E",()=>Leave(MemorySettings091));
        foreach(var button in new[]{privacy,history,test}){DockPanel.SetDock(button,Dock.Right);bottom.Children.Add(button);}
        bottom.Children.Add(search);
        test.ToolTip=L("预览本轮可能引用的片段，不发送给模型。","Preview matches locally without contacting a model.");
        void Preview(){
            string q=search.Text.Trim();if(q==""){search.Focus();return;}
            string recalled=books.Relevant(q);
            var content=new StackPanel();
            content.Children.Add(Text(L("本次会引用的记忆","Memories for this question"),18,"ink",true));
            var question=Text(q,15,"brand",true);question.Margin=new Thickness(0,10,0,0);content.Children.Add(question);
            content.Children.Add(Hint082(L("仅在本机检索，不会发送消息或产生模型用量。","Local lookup only. No message or model call.")));
            if(books.RecallPaused)content.Children.Add(Text(L("当前会话已暂停引用记忆。","Memory is paused for this chat."),15,"secondary",true));
            else if(recalled.Length==0&&MemoryDigest091.AsksName(q)){
                var disabled=bool.TryParse(U.S(s.P,"moodNoNickname"),out var off)&&off;
                var help=disabled?L("当前已停用称呼。","Names are disabled."):
                    L("本次没有找到你的姓名或称呼。你可以在聊天里说「我叫……」，也可以在原始记录里添加称呼。","No name or nickname matched. Introduce yourself in chat or add a name to your saved records.");
                content.Children.Add(Text(help,15,"secondary",true));
            }
            else if(recalled.Length==0)content.Children.Add(Text(L("没有匹配的片段。可以换个问法，或检查原始记录。","No matches. Rephrase the question or check saved records."),15,"secondary",true));
            else foreach(string line in recalled.Split('\n')){
                var paragraph=Text(line,15,"ink",true);paragraph.Margin=new Thickness(0,10,0,2);paragraph.LineHeight=24;content.Children.Add(paragraph);
            }
            var close=Command(Words.T("关闭"),"",()=>dismissOverlay?.Invoke());
            Actions082(content).Children.Add(close);Dialog082(content,close);
        }
        search.PreviewKeyDown+=(_,k)=>{if(k.Key==Key.Enter){k.Handled=true;Preview();}};
        test.Click+=(_,_)=>Preview();
        if(sections.Count==0){
            var blank=Text(L("还没有可整理的记忆","No memories to summarize yet"),19);
            blank.Margin=new Thickness(0,20,0,9);article.Children.Add(blank);
            article.Children.Add(Text(L("可以导入已有的长文，或者在聊天时告诉 MIU 你的习惯。","Import an existing profile or tell MIU about your preferences in chat."),14,"secondary",true));
            var write=Command(L("添加记忆","Add memory"),"\uE710",()=>MemoryRecords091(true));
            write.HorizontalAlignment=HorizontalAlignment.Left;write.Margin=new Thickness(0,20,0,0);article.Children.Add(write);
        }
        var contents=Text(L("目录","Contents"),13,"muted");contents.Margin=new Thickness(10,0,0,9);menu.Children.Add(contents);
        void AddSection(MemorySection091 section){
            int i=links.Count;
            string label=MemoryDigest091.Label(section.Title);
            var link=Command(label,"",()=>Jump(i));
            link.Margin=new Thickness(0,1,0,2);link.Padding=new Thickness(10,5,6,5);
            link.Content=Text(label,13,"secondary",true);link.ToolTip=label;link.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            menu.Children.Add(link);
            var head=new DockPanel{Margin=new Thickness(0,i==0?0:21,0,5)};
            links.Add((head,link));article.Children.Add(head);
            var pencil=Command(L("编辑","Edit")+" "+label,"\uE70F",null,"auxBtn",true);
            pencil.IsEnabled=section.Edited?.Locked!=true;
            DockPanel.SetDock(pencil,Dock.Right);head.Children.Add(pencil);
            if(section.Edited!=null){
                var revert=Command(L("恢复自动整理","Revert to automatic"),"\uE7A7",null,"auxBtn",true);
                revert.IsEnabled=pencil.IsEnabled&&(section.Originals>0||section.Title==MemoryDigest091.Overview&&sections.Count>2);
                DockPanel.SetDock(revert,Dock.Right);head.Children.Add(revert);
                var manual=Text(section.Edited.Locked?L("已锁定","Locked"):L("手动编辑","Edited"),12,"muted");
                manual.VerticalAlignment=VerticalAlignment.Center;DockPanel.SetDock(manual,Dock.Right);head.Children.Add(manual);
                revert.Click+=(_,_)=>{
                    if(!CanLeave()||!Confirm(this,L("恢复自动整理？","Revert to automatic?"),L("将移除本节手动稿，按原始记忆重新整理。","Remove your edited text and rebuild this section from the original records.")))return;
                    try{books.ForgetMemory(section.Edited.Id,section.Edited.Body);Reload(section.Title);}
                    catch(Exception ex){Notice082(U.Safe(ex.Message));}
                };
            }
            var h=Text(label,18,"ink",true);h.VerticalAlignment=VerticalAlignment.Center;head.Children.Add(h);
            var view=new Grid();article.Children.Add(view);
            var prose=Text(section.Body,15,"ink",true);prose.LineHeight=26;prose.TextTrimming=TextTrimming.None;
            view.Children.Add(prose);
            pencil.Click+=(_,_)=>{
                if(editing!=null){editing.Focus();Notice082(L("先保存或取消当前章节的修改。","Finish the current section first."));return;}
                original=section.Body.ReplaceLineEndings("\n");
                var box=new TextBox{Text=original,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                    FontSize=15,MinHeight=115,MaxHeight=Math.Max(130,reader.ActualHeight*.47),Padding=new Thickness(10),VerticalContentAlignment=VerticalAlignment.Top};
                TextBlock.SetLineHeight(box,25);
                AutomationProperties.SetName(box,L("编辑正文","Edit text")+" "+label);
                editing=box;copy.IsEnabled=false;
                var actions=new DockPanel{Margin=new Thickness(0,9,0,0)};
                var save=Command(L("保存本节","Save section"),"\uE73E",null,"primaryBtn");
                var cancel=Command(L("取消","Cancel"),"",()=>Reload(section.Title));
                foreach(var b in new[]{save,cancel}){DockPanel.SetDock(b,Dock.Right);actions.Children.Add(b);}
                var hint=Text("",12,"muted",true);hint.VerticalAlignment=VerticalAlignment.Center;actions.Children.Add(hint);
                void Update(){
                    var body=MemoryDigest091.Headed(section.Title,box.Text.ReplaceLineEndings("\n"));
                    save.IsEnabled=box.Text.Trim().Length>0&&body.Length<=6000&&box.Text.ReplaceLineEndings("\n").Trim()!=original;
                    hint.Text=body.Length>6000?L("本节超过 6000 字，请精简。","Shorten this section to 6,000 characters."):
                        L("保留原始记录，自动学习不会覆盖手动稿。","Originals are kept. Learning will not overwrite edits.");
                }
                void Save(){
                    if(!save.IsEnabled)return;
                    try{
                        string value=MemoryDigest091.Headed(section.Title,box.Text.ReplaceLineEndings("\n"));
                        if(AiMemory082.Unsafe(value)||SmartFact.Unsafe(value))throw new ArgumentException(L("请移除敏感信息后重试。","Remove sensitive information and retry."));
                        if(books.SaveMemory(value,section.Edited?.Id,expected:section.Edited?.Body)==null){Notice082(L("相同内容已在原始记录中。","That text already exists."));return;}
                        Reload(section.Title);Notice082(L("已保存本节","Section saved"));
                    }catch(Exception ex){Notice082(U.Safe(ex.Message));}
                }
                box.TextChanged+=(_,_)=>Update();save.Click+=(_,_)=>Save();
                box.PreviewKeyDown+=(_,key)=>{
                    if(key.Key==Key.S&&Keyboard.Modifiers==ModifierKeys.Control){key.Handled=true;Save();}
                    if(key.Key==Key.Escape){key.Handled=true;Reload(section.Title);}
                };
                var panel=new StackPanel();panel.Children.Add(box);panel.Children.Add(actions);
                view.Children.Clear();view.Children.Add(panel);Update();box.Focus();box.CaretIndex=0;
                box.Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>Jump(i)));
            };
        }
        foreach(var section in sections)AddSection(section);
        if(sections.Count>0){
            var origin=Text(L($"共 {parts.Count} 条来源，自动整理于本机。",$"{parts.Count} records, organized locally."),12,"muted",true);
            origin.Margin=new Thickness(0,28,0,4);article.Children.Add(origin);
        }
        void Active(){
            if(links.Count==0||!reader.IsLoaded)return;
            int i=links.FindLastIndex(x=>x.heading.TranslatePoint(new Point(0,0),article).Y<=reader.VerticalOffset+3);
            if(reader.ScrollableHeight>5&&reader.VerticalOffset>=reader.ScrollableHeight-1)
                i=current>i?current:links.Count-1;
            Highlight(Math.Max(0,i));
        }
        void Highlight(int i){
            if(i==current)return;
            void Tone(int n,bool hot){
                var btn=links[n].link;
                var label=(TextBlock)btn.Content;
                label.SetResourceReference(TextBlock.ForegroundProperty,hot?"brand":"secondary");
                label.FontWeight=hot?FontWeights.SemiBold:FontWeights.Normal;
                if(hot)btn.SetResourceReference(Control.BackgroundProperty,"surface2");else btn.ClearValue(Control.BackgroundProperty);
            }
            if(current>=0)Tone(current,false);Tone(i,true);current=i;
        }
        reader.ScrollChanged+=(_,_)=>Active();
        root.SizeChanged+=(_,_)=>{
            var small=root.ActualWidth<(Words.English?720:575);
            bool tiny=root.ActualWidth<450;
            index.Visibility=small||sections.Count<2?Visibility.Collapsed:Visibility.Visible;
            stamp.Visibility=small?Visibility.Collapsed:Visibility.Visible;
            article.Margin=small?new Thickness(16,9,14,18):new Thickness(30,16,25,32);
            IconOnly(privacy,small);IconOnly(history,small);IconOnly(raw,small);IconOnly(test,tiny);IconOnly(import,tiny);
        };
        root.Loaded+=(_,_)=>{Jump(links.FindIndex(x=>((TextBlock)x.link.Content).Text==MemoryDigest091.Label(anchor)));Active();};
        Action refresh=()=>{if(ReferenceEquals(scroll.Content,root)&&editing==null)Reload(current<0?"":sections[current].Title);};
        refreshDigest091=refresh;root.Unloaded+=(_,_)=>{if(refreshDigest091==refresh)refreshDigest091=null;};
    }
}
