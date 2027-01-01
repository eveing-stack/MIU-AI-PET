using System;
using System.Linq;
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
    DispatcherTimer saveDraft082;
    string dirtyDraft082;
    internal void FlushDraft082()
    {
        saveDraft082?.Stop();
        if(dirtyDraft082==null)return;
        try{
            if(conversationDrafts.TryGetValue(dirtyDraft082,out var draft))
                e.Books.SaveDraft(dirtyDraft082,draft.Text);
            dirtyDraft082=null;
        }catch(Exception){ChatNotice(L("草稿暂未保存到本机。","Could not save this draft on this PC."));}
    }

    internal void SetDraft082(string sid,string text,TextBox sender=null,TextChangedEventArgs edit=null)
    {
        var draft=DraftFor(sid);
        var previous=draft.Text;
        bool changed=previous!=text;
        draft.Text=text;
        if(changed){
            dirtyDraft082=sid;
            if(saveDraft082==null){
                saveDraft082=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(420)};
                saveDraft082.Tick+=(_,_)=>{SyncEditors082();FlushDraft082();};
            }
            saveDraft082.Stop();
            if(text.Length==0)FlushDraft082();else saveDraft082.Start();
        }
        if(e.Books.Session!=sid)return;
        // Keep the shared draft current, but avoid laying out a hidden editor on every key.
        if(sender!=null&&text.Length!=0&&changed&&
           (sender==conversationEditor?e.bubble?.Draft.IsVisible!=true:conversationEditor?.IsVisible!=true))return;
        void Mirror(TextBox box){
            if(box==null||box==sender||box.Text==text)return;
            if(edit?.Changes.Count==1&&box.Text==previous){
                var change=edit.Changes.First();
                box.Select(change.Offset,change.RemovedLength);
                box.SelectedText=text.Substring(change.Offset,change.AddedLength);
            }else box.Text=text;
            box.CaretIndex=text.Length;
        }
        if(CurrentChat(sid))Mirror(conversationEditor);
        Mirror(e.bubble?.Draft);
    }
    internal void SyncEditors082()=>SetDraft082(e.Books.Session,SavedDraft082());
    internal string SavedDraft082()=>DraftFor(e.Books.Session).Text;
    internal void SwitchDraft082(string sid)
    {
        if(!Dispatcher.CheckAccess()){Dispatcher.BeginInvoke(new Action(()=>SwitchDraft082(sid)));return;}
        FlushDraft082();
        if(e.bubble!=null)SetDraft082(sid,DraftFor(sid).Text);
    }

    internal void BindMessage082(FrameworkElement row,MessageReader reader,string[] data,Grid floating=null)
    {
        string sid=e.Books.Session,role=data[1],body=data[2],at=data[3],media=data[4];
        string Selected()=>reader.Selection.IsEmpty?body:reader.Selection.Text.TrimEnd('\r','\n');
        var menu=reader.ContextMenu;
        menu.MinWidth=Words.English?246:223;
        row.ContextMenu=menu;
        void NoteHere(string text)=>Notice082(text,null,floating);
        void UseDraft(bool edit)
        {
            if(sid!=e.Books.Session)return;
            var prior=DraftFor(sid);
            var editor=floating==null?conversationEditor:e.bubble.Draft;
            if(edit){
                if(prior.File!=null||HasShared326(sid)||!string.IsNullOrWhiteSpace(prior.Text)){
                    NoteHere(L("请先发送或清空当前草稿。","Send or clear your draft first."));return;
                }
                if(body.Length>editor.MaxLength&&editor.MaxLength>0){NoteHere(L("消息太长，请选中部分文字复制。","Message too long. Select a passage to copy."));return;}
                if(!string.IsNullOrEmpty(media)){
                    var assets=e.Attachments.Sent(sid,media);
                    if(assets.Count!=media.Split(',').Length){NoteHere(L("原附件已移除，请重新添加。","A sent attachment is missing. Add it again."));return;}
                    foreach(var asset in assets)e.Attachments.Choose(asset.Id,true);
                }
                SetDraft082(sid,body);
                NoteHere(L("编辑后发送为新消息，原对话保留。","Send your edit as a new message. The original stays."));
            }else{
                string source=role=="user"?Words.T("你"):U.S(s.P,"name","MIU");
                string quote="> "+source+" · "+Data.Short(Selected().ReplaceLineEndings(" "),520)+"\n\n";
                if(prior.Text.Length+quote.Length>32000){NoteHere(L("草稿过长，请先缩短内容。","Shorten this draft first."));return;}
                SetDraft082(sid,quote+prior.Text);
            }
            editor.Focus();editor.CaretIndex=editor.Text.Length;
        }
        int index=0;
        MenuItem Add(string text,string icon,Action action){
            var item=Material.MenuAction(text,icon);
            item.Click+=(_,_)=>Dispatcher.BeginInvoke(new Action(()=>{
                try{if(sid==e.Books.Session)action();}catch(Exception ex){NoteHere(U.Safe(ex.Message));}
            }),DispatcherPriority.Input);
            menu.Items.Insert(index++,item);return item;
        }
        Add(L("引用回复","Quote reply"),"\uE97A",()=>UseDraft(false));
        if(role=="user")Add(L("编辑并重新发送","Edit and resend"),"\uE70F",()=>UseDraft(true));
        bool starred=false;
        var saved=Add(L("收藏消息","Add to favorites"),"\uE734",()=>{
            e.Books.Star(sid,role,at,!starred);
            NoteHere(starred?L("已取消收藏","Removed from favorites"):L("已收藏，可在聊天顶部查看。","Saved to chat favorites."));
        });
        Add(L("让 MIU 记住这句话","Remember this message"),"\uE82D",()=>Remember082(Selected(),floating));
        menu.Items.Insert(index,new Separator());
        menu.Opened+=(_,_)=>{
            try{
                if(Window.GetWindow(row) is {} owner)menu.Resources=owner.Resources;
                starred=e.Books.Starred(sid,role,at);
                saved.Header=starred?L("取消收藏","Remove favorite"):L("收藏消息","Add to favorites");
                AutomationProperties.SetName(saved,(string)saved.Header);
                saved.Icon=WorkView.Icon(starred?"\uE735":"\uE734",14,starred?"brand":"secondary");
            }catch(Exception ex){menu.IsOpen=false;NoteHere(U.Safe(ex.Message));}
        };
    }

    Button chatBottom082;
    void AddBottom082()
    {
        var control=chatBottom082=Command(L("回到最新消息","Latest message"),"\uE74B",()=>{
            beforeMessage=0;newerPages.Clear();conversationScroll.Stop();RenderChatV4();conversationScroll.ScrollToEnd();
        },"auxBtn",true);
        control.ToolTip=AutomationProperties.GetName(control);
        var surface=Pane(control,2,"menu",20);
        surface.VerticalAlignment=VerticalAlignment.Bottom;surface.HorizontalAlignment=HorizontalAlignment.Right;
        surface.Margin=new Thickness(0,0,18,11);surface.Visibility=Visibility.Collapsed;
        ChatRow(conversationPane,surface,1);
        void Update(){
            bool show=beforeMessage>0||conversationScroll.ScrollableHeight-conversationScroll.VerticalOffset>80;
            if(show&&surface.Visibility!=Visibility.Visible){surface.Visibility=Visibility.Visible;Flash(surface);}
            if(!show)surface.Visibility=Visibility.Collapsed;
        }
        conversationScroll.ScrollChanged+=(_,_)=>Update();
        control.Tag=(Action)Update;
    }
}
