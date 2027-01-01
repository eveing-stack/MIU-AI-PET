using System;using System.Windows.Media;using System.Windows.Automation;using System.IO;using System.Linq;using System.Collections.Generic;using System.Windows;using System.Windows.Controls;using System.Windows.Threading;
namespace Miu;
sealed partial class CompanionBubble {
 readonly StackPanel past=new(), messages=new();Button older,jump,retryMedia,openBudget;string lastMedia;MessageReader pendingRead;Border pendingShell;bool recentMedia,streamRevealed,interrupted082;readonly ThinkingIndicator thinking=new();string timelineSid="",lastBody="",lastRole="";long newest,earliest;bool timelinePending,historyAvailable,resetting;
 void InitTimeline(){
    reading.ScrollChanged+=(_,a)=>{if(a.OriginalSource==reading&&!resetting)RefreshVisibleRows();};
    reading.AddHandler(UIElement.PreviewMouseWheelEvent,new System.Windows.Input.MouseWheelEventHandler((_,ev)=>{
        if(ev.Delta<=0)return;
        following=false;
        if(reading.VerticalOffset<=1&&historyAvailable&&!resetting){
            reading.Stop();ev.Handled=true;LoadPage(3);
        }
    }),true);
    older=new Button{Visibility=Visibility.Collapsed,Content=Words.T("查看更早消息 ↑"),MinHeight=27,Margin=new Thickness(0,0,0,5)};older.Click+=async(_,_)=>{
        reading.Stop();following=false;older.IsEnabled=false;
        string sid=timelineSid;
        try{
            // Yield to typing and painting between small groups of older rows.
            for(int i=0;i<8&&historyAvailable&&timelineSid==sid&&IsVisible&&!following;i++){
                LoadPage(3);
                await Dispatcher.Yield(DispatcherPriority.Background);
            }
        }finally{older.IsEnabled=true;}
    };past.Children.Add(older);past.Children.Add(messages);pendingRead=new MessageReader("",Copy,false,true,engine.Stickers);past.Children.Add(thinking);pendingShell=MessageShell(pendingRead,false);past.Children.Add(pendingShell);
    retryMedia=new Button{Content=WorkView.L("重试这条消息","Retry message"),Style=(Style)FindResource("auxBtn"),HorizontalAlignment=HorizontalAlignment.Left,Visibility=Visibility.Collapsed};
    retryMedia.Click+=async(_,_)=>{
        try{if(!engine.Busy&&timelineSid==engine.Books.Session)await engine.Resume082();}
        catch(Exception ex){SetReply(Engine.Friendly082(ex),true);}
    };
    openBudget=WorkView.Command(Words.T("打开用量与预算"),"\uE9D2",()=>engine.Open("用量与预算"));
    openBudget.Visibility=Visibility.Collapsed;
    past.Children.Add(new WrapPanel{Children={retryMedia,openBudget}});reading.Content=past;engine.Books.SessionChanged+=Switched;engine.Books.MessagesChanged+=Added;Closed+=(o,k)=>{engine.Books.SessionChanged-=Switched;engine.Books.MessagesChanged-=Added;};}
 void Switched(string sid){if(!Dispatcher.CheckAccess()){Dispatcher.BeginInvoke(new Action(()=>Switched(sid)));return;}timelineSid="";last="";engine.LastBubbleReply="";if(IsVisible)LoadTimeline(true);}
 void Added(string sid){if(sid!=engine.Books.Session||!IsVisible)return;if(timelinePending)return;timelinePending=true;Dispatcher.BeginInvoke(new Action(()=>{timelinePending=false;if(IsVisible)LoadTimeline(false);}),DispatcherPriority.DataBind);}
 Border MessageShell(MessageReader reader,bool mine,string media=null){
    var block=new DewBubble(reader,mine,VisualTreeHelper.GetDpi(this).PixelsPerDip,true,SharedAttachments326.Gallery(engine,media,true)){
        Margin=new Thickness(mine?24:0,3,mine?0:24,4),HorizontalAlignment=mine?HorizontalAlignment.Right:HorizontalAlignment.Left
    };
    AutomationProperties.SetName(block,mine?Words.T("你"):U.S(engine.S.P,"name","MIU"));
    return block;
 }
 void RowFrom(string[] row,bool prepend,bool animate=false){
    var lineBox=BuildLine(row,out bool compact);
    var slot=new Decorator{Child=lineBox,Tag=row};
    if(prepend)messages.Children.Insert(0,slot);else messages.Children.Add(slot);
    bool mine=row[1]=="user";
    if(animate&&(mine||!streamRevealed))BubbleMotion.Arrive(lineBox,mine,compact);
    if(!mine&&!prepend)streamRevealed=false;
 }
 // Retain measured space, not hundreds of live FlowDocuments, while reading history.
 void RefreshVisibleRows(){
    if(messages.Children.Count<=24||reading.ViewportHeight<=0)return;
    double height=reading.ViewportHeight;
    double top=reading.VerticalOffset-VisualTreeHelper.GetOffset(messages).Y;
    foreach(Decorator slot in messages.Children){
        double y=VisualTreeHelper.GetOffset(slot).Y;
        if(slot.ActualHeight<=0)continue;
        if(slot.Child==null){
            if(y>top+2*height||y+slot.ActualHeight<top-height)continue;
            slot.Child=BuildLine((string[])slot.Tag,out _);
            slot.Height=double.NaN;
        }else if((y>top+4*height||y+slot.ActualHeight<top-3*height)&&!slot.IsKeyboardFocusWithin&&!slot.IsMouseCaptureWithin){
            slot.Height=slot.ActualHeight;
            slot.Child=null;
        }
    }
 }
 DockPanel BuildLine(string[] row,out bool compact){
    bool mine=row[1]=="user";
    var reader=new MessageReader(row[2],Copy,!mine,stickers:engine.Stickers,openLink:url=>new Browser(engine,url).Show(),snapshot:row.Length>5?row[5]:"");
    var block=MessageShell(reader,mine,row[4]);
    var lineBox=new DockPanel{HorizontalAlignment=block.HorizontalAlignment};
    compact=double.IsFinite(reader.MaxWidth)&&row[2].Length<90;
    block.Margin=new Thickness(0,3,0,4);
    var copy=reader.CopyButton(mine);
    DockPanel.SetDock(copy,mine?Dock.Left:Dock.Right);
    copy.VerticalAlignment=VerticalAlignment.Bottom;copy.Margin=new Thickness(2,0,2,6);
    lineBox.Children.Add(copy);lineBox.Children.Add(block);
    engine.Desk.BindMessage082(lineBox,reader,row,layout);
    return lineBox;
 }
 void LoadTimeline(bool force){string sid=engine.Books.Session;bool animate=!force&&following&&timelineSid==sid;if(force||timelineSid!=sid||newest==0){reading.Stop();timelineSid=sid;newest=earliest=0;messages.Children.Clear();lastBody=lastRole=lastMedia="";recentMedia=false;var rows=engine.Books.TailRows(sid,25);historyAvailable=rows.Count>24;foreach(var r in rows.Take(24).Reverse()){RowFrom(r,false,animate&&r==rows[0]);newest=long.Parse(r[0]);if(earliest==0)earliest=newest;lastRole=r[1];lastBody=r[2];lastMedia=r[4];if(lastRole=="user")recentMedia=!string.IsNullOrEmpty(lastMedia);}following=true;}else{var rows=engine.Books.TailRows(sid,100,above:newest);foreach(var r in rows){if(newest==0&&earliest==0)earliest=long.Parse(r[0]);newest=long.Parse(r[0]);RowFrom(r,false,animate&&r==rows[^1]);lastRole=r[1];lastBody=r[2];lastMedia=r[4];if(lastRole=="user")recentMedia=!string.IsNullOrEmpty(lastMedia);}}
    interrupted082=lastRole=="assistant"&&engine.Books.Incomplete(sid,engine.Books.TailRows(sid,1).FirstOrDefault()?[3]);
    SizeToMedia();older.Visibility=historyAvailable?Visibility.Visible:Visibility.Collapsed;ShowPending();if(following)BottomLater();}
 void BottomLater(){Dispatcher.BeginInvoke(new Action(()=>{if(IsVisible&&following)reading.ScrollToEnd();}),DispatcherPriority.Loaded);}
 void LoadPage(int count){
    if(!historyAvailable||earliest==0||resetting)return;
    following=false;
    var rows=engine.Books.TailRows(timelineSid,count+1,below:earliest);
    var before=reading.ExtentHeight;var pos=reading.VerticalOffset;
    resetting=true;
    try{
        foreach(var r in rows.Take(count)){RowFrom(r,true);earliest=long.Parse(r[0]);}
        historyAvailable=rows.Count>count;
        older.Visibility=historyAvailable?Visibility.Visible:Visibility.Collapsed;
        reading.UpdateLayout();
        reading.ScrollToVerticalOffset(Math.Max(0,pos+reading.ExtentHeight-before));
    }finally{resetting=false;}
 }
 internal void BeginMedia(){
    last="";dirty=false;following=true;streamRevealed=false;
    pendingShell.Visibility=retryMedia.Visibility=openBudget.Visibility=Visibility.Collapsed;
 }
 void ShowPending(){
    if(pendingRead==null)return;
    retryMedia.Content=interrupted082?WorkView.L("继续生成","Continue reply"):WorkView.L("重试这条消息","Retry message");
    retryMedia.Visibility=!engine.Busy&&(lastRole=="user"||interrupted082)?Visibility.Visible:Visibility.Collapsed;
    openBudget.Visibility=engine.ShowBudget082&&retryMedia.Visibility==Visibility.Visible?Visibility.Visible:Visibility.Collapsed;
    bool saved=lastRole=="assistant"&&lastBody==last;
    if(engine.WaitingForReply)streamRevealed=false;
    thinking.SetWaiting(engine.WaitingForReply);
    bool show=!engine.WaitingForReply&&last.Length>0&&!saved&&(engine.Busy||newest==0||last!=InitialGreeting);
    bool fresh=show&&pendingShell.Visibility!=Visibility.Visible;
    pendingShell.Visibility=show?Visibility.Visible:Visibility.Collapsed;
    if(show){
        pendingRead.SetContent(last==InitialGreeting?Words.T(last):last,false);
        pendingRead.FitBubble(VisualTreeHelper.GetDpi(this).PixelsPerDip);
        if(fresh&&following&&!timelinePending&&last!=InitialGreeting){
            streamRevealed=true;BubbleMotion.Arrive(pendingShell,false,last.Length<90);
        }
    }
    if(jump!=null)jump.Visibility=!following&&reading.ScrollableHeight>0?Visibility.Visible:Visibility.Collapsed;
 }
 const string InitialGreeting="我在。想聊聊，还是一起看看正在做的项目？";
}

