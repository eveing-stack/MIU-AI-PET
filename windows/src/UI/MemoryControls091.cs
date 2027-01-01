using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using static Miu.WorkView;

namespace Miu;
sealed partial class Desk
{
    internal void NotifySmart091(SmartNotice notice){
        if(Dispatcher.HasShutdownStarted)return;
        Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>{
            if(e.Shutting||!s.Bool("smartMemory"))return;
            refreshDigest091?.Invoke();
            var host=notice.Bubble&&e.bubble?.IsVisible==true?e.bubble.Client:null;
            string text=string.Join("  ",new[]{
                notice.Added>0?L($"已记住 {notice.Added} 条",$"{notice.Added} saved"):"",
                notice.Updated>0?L($"已更新 {notice.Updated} 条",$"{notice.Updated} updated"):""
            }.Where(x=>x!=""));
            Notice082(text,()=>ShowUndo091(notice.Batch,true,host),host,()=>{
                e.Open("记忆");if(page=="记忆")MemoryChanges091();
            });
        }));
    }
    void ShowUndo091(string id,bool batch,Grid host=null){
        var (count,kept)=e.Books.UndoSmart(id,batch);
        if(count>0)refreshDigest091?.Invoke();
        string result=count>0?L($"已撤销 {count} 条",$"{count} undone"):L("没有可撤销的变更","Nothing to undo");
        if(kept>0)result+=L($"，保留了 {kept} 条后续更改或锁定项",$". Kept {kept} edited or locked");
        Notice082(result,null,host);
    }

    internal void MemoryMenu091(ContextMenu menu){
        void Add(string name,string icon,Action action){
            var item=Material.MenuAction(name,icon);
            item.Click+=(_,_)=>{try{action();}catch(Exception ex){Notice082(U.Safe(ex.Message));}};
            menu.Items.Add(item);
        }
        var b=e.Books;bool noLearn=b.LearningPaused,noRecall=b.RecallPaused;
        Add(noLearn?L("恢复本次学习","Resume learning here"):L("本次不学习","Pause learning here"),noLearn?"\uE73E":"\uE769",()=>b.SetSessionPrivacy(true,!noLearn));
        Add(noRecall?L("恢复引用记忆","Resume memory use"):L("本次不引用记忆","Don't use memories here"),noRecall?"\uE73E":"\uE72E",()=>b.SetSessionPrivacy(false,!noRecall));
        Add(L("本次参考了哪些记忆","Memories used this time"),"\uE8A5",()=>{
            if(!IsVisible)e.Open("聊天");
            var content=new StackPanel();
            content.Children.Add(Text(L("最近一次对话引用的记忆","Memories used for the latest request"),18,"ink",true));
            content.Children.Add(Hint082(b.LastRecall==""?L("没有引用记忆。","No memories were used."):b.LastRecall,14));
            var close=Command(Words.T("关闭"),"",()=>dismissOverlay?.Invoke());
            Actions082(content).Children.Add(close);Dialog082(content,close);
        });
        Add(L("管理记忆","Manage memories"),"\uE82D",()=>e.Open("记忆"));
    }
    CheckBox MemorySwitch091(string label,bool on,Action<bool> changed){
        var check=new CheckBox{Content=label,IsChecked=on,ToolTip=label,Margin=new Thickness(3,6,12,6),VerticalAlignment=VerticalAlignment.Center};
        check.SetResourceReference(ForegroundProperty,"secondary");AutomationProperties.SetName(check,label);
        check.Click+=(_,_)=>{
            try{changed(check.IsChecked==true);}catch(Exception ex){check.IsChecked=check.IsChecked!=true;Notice082(U.Safe(ex.Message));}
        };
        return check;
    }
    CheckBox LearningToggle091(){
        CheckBox toggle=null;
        toggle=MemorySwitch091(L("从日常聊天学习","Learn from daily chats"),s.Bool("smartMemory"),on=>{
            if(on&&!s.Bool("learningExplained")){
                if(!Confirm(this,L("从日常聊天学习？","Learn from daily chats?"),
                    L("只在本机分析你之后发送的聊天文字，自动保存明确偏好并提示。到「变更记录」可随时撤销。默认不联网、不产生额外费用。","MIU will use local rules on new chat text, save explicit preferences and notify you. Undo anytime in Changes. Online review is off by default and local learning is free."))){
                    toggle.IsChecked=false;return;
                }
                s.S["learningExplained"]=true;
            }
            if(!on)e.Books.CancelLearning();
            s.S["smartMemory"]=on;s.Save();
        });
        return toggle;
    }
    StackPanel MemorySection091(string title){
        canLeaveMemory082=null;
        var panel=new StackPanel{Margin=new Thickness(2,6,10,16)};
        var top=new DockPanel{Margin=new Thickness(0,0,0,10)};
        top.Children.Add(Command(L("返回记忆","Back to memories"),"\uE72B",MemorySummary091));
        var name=Text(title,18);name.Margin=new Thickness(13,0,0,0);name.VerticalAlignment=VerticalAlignment.Center;
        top.Children.Add(name);panel.Children.Add(top);
        scroll.Content=panel;scroll.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;scroll.ScrollToHome();
        return panel;
    }
    void MemorySettings091(){
        var panel=MemorySection091(L("学习与隐私","Learning & privacy"));
        var toggle=LearningToggle091();panel.Children.Add(toggle);
        panel.Children.Add(Hint082(L("默认在本机识别新发送的文字，不回看旧聊天。自动保存后会提示，可在变更记录里撤销。","Local rules check new messages only. You can undo any automatic save from Changes.")));
        panel.Children.Add(MemorySwitch091(L("自动保存以「记住：」开头的消息","Save messages starting with “Remember:”"),s.Bool("autoMemory"),on=>{s.S["autoMemory"]=on;s.Save();}));
        RuleR(panel);
        GrantScope scope=null;
        try{if(s.Model("summary")!="")scope=e.AI.MemoryScope091();}catch(InvalidOperationException){}
        var online=new CheckBox{Content=L("允许模型核对候选偏好","Let the model review candidate preferences"),
            IsChecked=scope!=null&&s.Get("smartModelId")==scope.Id&&e.AI.Access.DirectCatalogAvailable(scope),
            Margin=new Thickness(3,6,12,6),IsEnabled=scope!=null&&toggle.IsChecked==true};
        online.SetResourceReference(ForegroundProperty,"secondary");
        toggle.Click+=(_,_)=>online.IsEnabled=toggle.IsChecked==true&&scope!=null;
        online.Click+=(_,_)=>{
            e.Books.CancelLearning();
            try{
                if(online.IsChecked==true){
                    if(scope!=e.AI.MemoryScope091()||!Confirm(this,L("允许额外的模型请求？","Allow extra requests?"),
                        scope.Display+L("\n只发送过滤后的候选偏好。独立请求会消耗每日预算，可能产生费用。","\nOnly filtered candidates are shared. Requests use your daily budget and may cost money."))){
                        online.IsChecked=false;return;
                    }
                    e.AI.Access.Authorize(new PermissionRequest(scope,"memory-setup",""),_=>Trust.Always);
                    s.S["smartModelId"]=scope.Id;
                }else s.S.Remove("smartModelId");
                s.Save();
            }catch(Exception ex){online.IsChecked=false;Notice082(U.Safe(ex.Message));}
        };
        panel.Children.Add(online);
        panel.Children.Add(Hint082(scope==null?L("设置记忆摘要模型或聊天模型后可单独授权。","Set a summary or chat model to enable optional review."):
            $"{scope.Provider}  ·  {scope.Model}\n{scope.Base}\n"+L("仅发送已过滤的候选偏好，不发送聊天全文。计入每日预算，可能产生费用。","Only filtered candidates are shared. Requests count toward your daily budget and may cost money.")));
        RuleR(panel);
        panel.Children.Add(Text(L("不再记这类信息","Don't learn these categories"),16));
        panel.Children.Add(Hint082(L("勾选后停止学习这一类，已保存的记忆可单独删除。","Checked categories are skipped. Delete previously saved memories individually.")));
        var choices=new WrapPanel();panel.Children.Add(choices);
        foreach(var c in SmartFact.Categories)choices.Children.Add(MemorySwitch091(L(c.Zh,c.En),e.Books.Blocked(c.Key),on=>e.Books.BlockCategory(c.Key,on)));
    }

    void MemoryChanges091(long? mid=null,int offset=0){
        var panel=MemorySection091(L("变更记录","Changes"));
        var entries=e.Books.SmartChanges(mid,offset,21);
        if(entries.Count==0)panel.Children.Add(Hint082(L("从日常聊天学习后，新增、更新和合并记录会显示在这里。","New, updated and combined memories from daily chats appear here.")));
        foreach(var change in entries.Take(20)){
            string label=change.Kind switch{
                "protected"=>L("已保留原值","Original kept"),"update"=>L("已更新","Updated"),"merge"=>L("已合并","Merged"),_=>L("已记住","Saved")
            };
            string date=DateTimeOffset.TryParse(change.At,out var at)?at.ToLocalTime().ToString("yyyy-MM-dd  HH:mm"):"";
            var head=Text(label+"   ·   "+date+(change.Undone?L("   已撤销","   Undone"):""),13,change.Undone?"secondary":"brand",true);
            head.FontWeight=FontWeights.SemiBold;panel.Children.Add(head);
            if(change.Before!="")panel.Children.Add(Hint082(L("原值  ","Previous  ")+change.Before));
            panel.Children.Add(Text((change.Kind=="protected"?L("未采用  ","Skipped  "):"")+change.Body,15,"ink",true));
            if(!change.Undone&&change.Current!=""&&(change.Locked||change.Current!=change.Body&&change.Kind!="protected"))
                panel.Children.Add(Hint082((change.Locked?L("已锁定  ","Locked  "):L("当前值  ","Current  "))+change.Current));
            if(change.Expires>0)panel.Children.Add(Hint082(L("截止 ","Until ")+DateTimeOffset.FromUnixTimeSeconds(change.Expires).ToLocalTime().ToString("g")));
            var actions=new WrapPanel{Margin=new Thickness(-10,6,0,0)};panel.Children.Add(actions);
            actions.Children.Add(Command(L("查看原消息","Source message"),"\uE8BD",()=>{
                if(SessionLocked||receipt!=null){Notice082(L("请先完成或停止当前操作。","Finish or stop the current task first."));return;}
                var row=e.Books.Read($"select id from msgs where sid={Db.Q(change.Sid)} and role='user' and at={Db.Q(change.Stamp)}").FirstOrDefault();
                if(row==null){Notice082(L("此设备上没有原消息。","The source isn't on this device."));return;}
                Select("聊天");RevealMessage091(change.Sid,long.Parse(row[0]));
            }));
            if(!change.Undone&&change.Kind!="protected"){
                void Undo(bool batch){
                    try{ShowUndo091(batch?change.Batch:change.Id,batch);MemoryChanges091(mid,offset);}
                    catch(Exception ex){Notice082(U.Safe(ex.Message));}
                }
                actions.Children.Add(Command(L("撤销","Undo"),"\uE7A7",()=>Undo(false)));
                if(e.Books.Read($"select 1 from memory_changes where batch={Db.Q(change.Batch)} and cid<>{Db.Q(change.Id)} and undone=0 and kind<>'protected' limit 1",e.Books.Mem).Count>0)
                    actions.Children.Add(Command(L("撤销整批","Undo batch"),"\uE7A7",()=>Undo(true)));
            }
            RuleR(panel);
        }
        var pages=Actions082(panel);
        if(offset>0)pages.Children.Add(Command(L("上一页","Previous"),"\uE76B",()=>MemoryChanges091(mid,offset-20)));
        if(entries.Count>20)pages.Children.Add(Command(L("下一页","Next"),"\uE76C",()=>MemoryChanges091(mid,offset+20)));
    }
}
