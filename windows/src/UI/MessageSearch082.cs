using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using static Miu.WorkView;

namespace Miu;

sealed partial class Desk
{
    void SearchMessages082(bool favorites)
    {
        var shade=new Grid{Background=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(72,14,29,54))};
        var panel=ChatGrid(GridLength.Auto,GridLength.Auto,Fill,GridLength.Auto);
        var head=new DockPanel{Margin=new Thickness(0,0,0,15)};
        var done=Command(Words.T("关闭"),"\uE711",()=>dismissOverlay?.Invoke(),"auxBtn",true);
        DockPanel.SetDock(done,Dock.Right);head.Children.Add(done);
        var title=Text(L("搜索全部消息","Search all messages"),19);title.VerticalAlignment=VerticalAlignment.Center;
        head.Children.Add(title);ChatRow(panel,head,0);
        var filter=new DockPanel{Margin=new Thickness(0,0,0,10)};
        var toggle=new CheckBox{Content=L("仅收藏","Favorites only"),VerticalAlignment=VerticalAlignment.Center,
            IsChecked=favorites,Margin=new Thickness(15,0,0,0)};
        DockPanel.SetDock(toggle,Dock.Right);filter.Children.Add(toggle);
        var input=Input(L("搜索消息正文","Search message text"),L("输入关键词，查找所有对话中的消息","Find text across conversations"),favorites?"":queryText);
        input.Height=40;input.SetResourceReference(StyleProperty,"search082");filter.Children.Add(input);ChatRow(panel,filter,1);
        var results=new StackPanel();
        var viewer=new ScrollViewer{Content=results,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        ChatRow(panel,viewer,2);
        int pageIndex=0,revision=0;
        var controls=new DockPanel{Margin=new Thickness(0,10,0,0)};
        var next=Command(L("下一页","Next"),"\uE76C",null);
        var prev=Command(L("上一页","Previous"),"\uE76B",null);
        foreach(var x in new[]{next,prev}){DockPanel.SetDock(x,Dock.Right);controls.Children.Add(x);}
        var state=Text("",12,"muted");state.VerticalAlignment=VerticalAlignment.Center;controls.Children.Add(state);ChatRow(panel,controls,3);
        void Jump(Books.Match match){
            if(SessionLocked||receipt!=null){state.Text=L("请先完成或停止当前操作。","Finish or stop the current task first.");return;}
            try{
                if(e.Books.Read($"select 1 from msgs where id={match.Id} and sid={Db.Q(match.Sid)} and at={Db.Q(match.At)}").Count==0)
                    throw new IOException(L("消息已变更，请重新查找。","This message changed. Search again."));
                var ids=e.Books.Read($"select id from msgs where sid={Db.Q(match.Sid)} and id>{match.Id} order by id desc");
                dismissOverlay?.Invoke();SwitchChat(match.Sid);
                beforeMessage=0;newerPages.Clear();
                for(int i=ChatPageSize-1;i<ids.Count;i+=ChatPageSize){
                    newerPages.Push(beforeMessage);beforeMessage=long.Parse(ids[i][0]);
                }
                RenderChatV4();
                var row=conversationRows.Children.OfType<FrameworkElement>().FirstOrDefault(x=>x.Tag is ChatStamp r&&r.Id==match.Id.ToString());
                if(row!=null){
                    conversationScroll.Stop();conversationScroll.UpdateLayout();
                    double top=row.TranslatePoint(new Point(),conversationScroll).Y+conversationScroll.VerticalOffset;
                    conversationScroll.ScrollToVerticalOffset(Math.Max(0,top-26));Flash(row);
                }
            }catch(Exception ex){Notice082(U.Safe(ex.Message));}
        }
        async void Search(){
            int version=++revision;string query=input.Text.Trim();bool stars=toggle.IsChecked==true;
            prev.IsEnabled=next.IsEnabled=false;
            try{
                int start=pageIndex*40;
                var items=await Task.Run(()=>e.Books.FindMessages(query,stars,start));
                if(version!=revision||!shade.IsLoaded)return;
                results.Children.Clear();viewer.ScrollToHome();
                next.IsEnabled=items.Count>40;prev.IsEnabled=pageIndex>0;
                state.Text=items.Count==0?L("没有符合条件的消息","No matching messages"):$"{start+1} – {start+Math.Min(40,items.Count)}";
                if(items.Count==0){
                    var empty=Text(stars&&query==""?L("右键点击一条消息，选择「收藏消息」。","Right-click any message to add it to favorites."):
                        L("换一个关键词试试。","Try a different search."),14,"muted",true);
                    empty.Margin=new Thickness(18,42,18,0);empty.TextAlignment=TextAlignment.Center;results.Children.Add(empty);
                }
                foreach(var hit in items.Take(40)){
                    var content=new StackPanel();
                    string date=DateTimeOffset.TryParse(hit.At,out var at)?at.ToLocalTime().ToString("yyyy-MM-dd  HH:mm"):"";
                    var heading=Text((hit.Starred?"★   ":"")+Data.Short(hit.Title.ReplaceLineEndings(" "),28)+"   ·   "+(hit.Role=="user"?Words.T("你"):"MIU")+"   ·   "+date,12,hit.Starred?"brand":"muted");
                    heading.TextTrimming=TextTrimming.CharacterEllipsis;content.Children.Add(heading);
                    var body=hit.Body.ReplaceLineEndings(" ");
                    int from=Math.Max(0,body.IndexOf(query,StringComparison.OrdinalIgnoreCase)-32);
                    if(from>0&&char.IsLowSurrogate(body[from]))from--;
                    var snippet=Text((from>0?"…":"")+Data.Short(body[from..],140),14,"ink",true);
                    snippet.Margin=new Thickness(0,4,0,0);snippet.TextAlignment=TextAlignment.Left;
                    snippet.TextTrimming=TextTrimming.CharacterEllipsis;snippet.MaxHeight=60;content.Children.Add(snippet);
                    var button=new Button{Content=content,HorizontalContentAlignment=HorizontalAlignment.Stretch,
                        Padding=new Thickness(10,9,10,9),Margin=new Thickness(0,2,5,2)};
                    button.SetResourceReference(StyleProperty,"auxBtn");
                    AutomationProperties.SetName(button,snippet.Text);
                    button.Click+=(_,_)=>Jump(hit);results.Children.Add(button);
                }
            }catch(Exception ex){if(version==revision)state.Text=U.Safe(ex.Message);}
        }
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(190)};
        timer.Tick+=(_,_)=>{timer.Stop();Search();};
        input.TextChanged+=(_,_)=>{revision++;timer.Stop();pageIndex=0;timer.Start();};
        input.PreviewKeyDown+=(_,args)=>{if(args.Key==Key.Enter){args.Handled=true;timer.Stop();Search();}};
        toggle.Click+=(_,_)=>{timer.Stop();pageIndex=0;Search();};
        prev.Click+=(_,_)=>{pageIndex--;Search();};next.Click+=(_,_)=>{pageIndex++;Search();};
        shade.Unloaded+=(_,_)=>{timer.Stop();revision++;};
        var frame=Pane(panel,21,"menu",20);frame.MaxWidth=700;frame.MaxHeight=690;frame.Margin=new Thickness(34);shade.Children.Add(frame);
        shade.Loaded+=(_,_)=>Search();Overlay(shade,frame,input);
    }
}
