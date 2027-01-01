using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Miu;
static partial class Release082Checks
{
    internal static void Frame(FrameworkElement node,string file)
    {
        node.UpdateLayout();
        var image=new RenderTargetBitmap((int)Math.Ceiling(node.ActualWidth),(int)Math.Ceiling(node.ActualHeight),96,96,PixelFormats.Pbgra32);
        image.Render(node);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));
        using var stream=File.Create(file);encoder.Save(stream);
    }
    static async Task Chat(Engine e,string dir)
    {
        var b=e.Books;var d=e.Desk;var sid=b.Session;
        b.Add("user","请帮我记下这段 朱雀星桥");b.Add("assistant","**第一段**\n\n找到想法了。");
        d.Select("聊天");e.Dispatch("bubble");await Task.Delay(380);
        var bubble=e.bubble;
        var edit=Find<TextBox>(d,"消息草稿");
        bubble.Draft.Text=new string('测',31990);
        bubble.Draft.Select(42,2);bubble.Draft.SelectedText="中文\r\n🎬";
        Check(edit.Text==bubble.Draft.Text&&edit.Text.Contains("中文\r\n🎬"),"Long multiline edit mirrors in both windows");
        d.Hide();bubble.Draft.AppendText("新字");d.Show();
        Check(edit.Text==bubble.Draft.Text&&edit.Text.EndsWith("新字"),"Hidden editor catches up before debounce");
        edit.Text="接下来要写的小故事";await Task.Delay(670);
        Check(bubble.Draft.Text==edit.Text&&new Books(e.S).LoadDraft(sid)==edit.Text,"Typed draft mirrored and persisted after debounce");
        Check(b.Read("select value from miu_chat_view where key="+Db.Q("draft:"+sid)).Single()[0].IndexOf("小故事",StringComparison.Ordinal)<0,"No plaintext in draft store");
        Press(Find<Button>(d,"新对话"));var other=b.Session;
        Check(other!=sid&&edit.Text==""&&bubble.Draft.Text=="","New conversation isolates drafts");
        bubble.Draft.Text="只留在草稿中 321";await Task.Delay(690);
        Check(edit.Text==bubble.Draft.Text&&new Books(e.S).Session==other,"Draft-only conversation survives restart");
        b.Session=sid;d.RenderChatV4();await Task.Delay(170);
        Check(edit.Text.Contains("小故事")&&edit.Text==bubble.Draft.Text&&b.History("").Any(x=>x[0]==other),"Switch restores both drafts and draft-only index");
        edit.Clear();
        MessageReader Reader(DependencyObject root,string needle)=>Nodes<MessageReader>(root).First(x=>new TextRange(x.Document.ContentStart,x.Document.ContentEnd).Text.Contains(needle));
        async Task Use(FrameworkElement reader,string name,bool snap=false)
        {
            var menu=reader.ContextMenu;menu.PlacementTarget=reader;menu.IsOpen=true;await Task.Delay(210);
            Check(menu.IsOpen&&menu.ActualHeight>120,"Menu retained focus: "+name);
            if(snap)Frame(menu,Path.Combine(dir,"message-actions.png"));
            var item=menu.Items.OfType<MenuItem>().Single(x=>x.Header.ToString()==name);
            menu.IsOpen=false;item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent,item));await Task.Delay(155);
        }
        var note=Reader(bubble,"朱雀星桥");
        foreach(var host in new FrameworkElement[]{note,Reader(d,"朱雀星桥")}){
            var menu=host.ContextMenu;menu.PlacementTarget=host;
            for(int i=0;i<5;i++){
                menu.IsOpen=true;await Task.Delay(190);
                Check(menu.IsOpen&&menu.IsVisible&&menu.Items.Count>=4,"Reopened menu remains accessible "+(i+1));
                menu.IsOpen=false;await Task.Delay(70);
            }
        }
        await Use(note,"让 MIU 记住这句话",true);
        Check(b.MemoryItems("朱雀星桥").Single().Source=="chat","Floating message saved directly");
        Press(Find<Button>(bubble,"撤销"));Check(b.MemoryItems("朱雀星桥").Count==0,"Floating undo");
        await Use(note,"引用回复");
        Check(edit.Text.StartsWith("> ")&&edit.Text==bubble.Draft.Text&&edit.Text.Contains("星桥"),"Quoted text in both drafts");
        edit.Clear();bubble.Hide();
        var message=Reader(d,"朱雀星桥");
        await Use(message,"编辑并重新发送");
        Check(edit.Text=="请帮我记下这段 朱雀星桥"&&b.Messages().Count==2,"Edit creates unsent text, no destructive history rewrite");
        edit.Clear();await Use(message,"收藏消息");
        Check(b.FindMessages("朱雀",true,0).Single().Sid==sid,"Favorite across sessions");
        await Use(Reader(d,"找到想法"),"让 MIU 记住这句话");
        await Capture(d,dir,"remember-toast");Press(Find<Button>(d,"撤销"));
        for(int i=0;i<42;i++)b.Add(i%2==0?"user":"assistant","消息测试 "+i+"  ·  内容可以跨页查找");
        b.Session=other;b.Add("user","新会话的问题");d.RenderChatV4();
        Press(Find<Button>(d,"收藏的消息"));await Capture(d,dir,"favorites");
        var match=Nodes<Button>(d).Single(x=>AutomationProperties.GetName(x).Contains("朱雀星桥"));
        Press(match);await Task.Delay(250);
        Check(b.Session==sid&&Reader(d,"朱雀星桥").IsVisible,"Favorite navigates to the exact page in another chat");
        Press(Find<Button>(d,"回到最新消息"));await Task.Delay(120);
        Check(Reader(d,"消息测试 41").IsVisible,"Back to latest from historical page");
        Press(Find<Button>(d,"搜索全部消息"));await Task.Delay(190);
        Find<TextBox>(d,"搜索消息正文").Text="跨页查找";
        await Capture(d,dir,"search");
        Press(Find<Button>(d,"下一页"));await Task.Delay(260);
        Check(Nodes<Button>(d).Any(x=>AutomationProperties.GetName(x).StartsWith("消息测试 0 ")),"Body search exposes matches beyond page 1");
        Press(Find<Button>(d,"关闭"));
        b.SaveInterrupted("有文字的中断回复\n\n已停止。");d.RenderChatV4();
        Check(Find<Button>(d,"继续生成").IsVisible&&b.Incomplete(sid,b.TailRows(sid,1)[0][3]),"Partial saved and resume action visible");
        b.DeleteConversation(sid);
        Check(!b.FindMessages("朱雀星桥",true,0).Any()&&b.LoadDraft(sid)=="","Delete cleans matching indexes and draft");
        e.S.S["chat"]="";e.Mode="Chat";
        foreach(string request in new[]{"给我视频提示词","帮我生成视频提示词","给我做一段视频提示词","请设计海报 prompt","帮我生成视频，不要发给 Codex"}){
            await e.Chat(request,composerSend:true);
            Check(!Application.Current.Windows.OfType<Bridge326>().Any(),"Stay in chat: "+request);
        }
        e.OpenTask326("手动创建测试草稿",true);
        var bridge=Application.Current.Windows.OfType<Bridge326>().Single();
        Check(bridge.IsVisible,"Explicit Codex draft still opens");
        bridge.Close();
    }
}
