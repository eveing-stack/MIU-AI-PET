using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace Miu;

static partial class Release082Checks
{
    // Simulate a stalled provider, a stopped stream and recovery through both visible composers.
    static async Task RecoverReply082(Engine e,string dir){
        using var listener=new TcpListener(IPAddress.Loopback,0);
        listener.Start();
        var s=e.S;var b=e.Books;var d=e.Desk;var sid=b.Session;
        s.S["base"]="http://127.0.0.1:"+((IPEndPoint)listener.LocalEndpoint).Port+"/v1";
        s.S["api"]="Chat Completions";s.S["chat"]="fixture";s.S["vision"]="fixture";
        s.S["retry"]=0;s.S["timeout"]=5;s.S["attachmentsLocalOnly"]=false;
        e.AI.History.Success(ProviderCheck.Target(s,"图像"),s.Get("api"),s.Get("api"),true,true,7,true);
        d.Select("聊天");e.Dispatch("bubble");await Task.Delay(330);
        var edit=Find<TextBox>(d,"消息草稿");var w=e.bubble;
        using var guard=new CancellationTokenSource(TimeSpan.FromSeconds(42));
        async Task<(TcpClient Client,string Request)> ReadCall(Action send){
            send();
            using var wait=CancellationTokenSource.CreateLinkedTokenSource(guard.Token);
            wait.CancelAfter(3500);
            TcpClient client;
            try{client=await listener.AcceptTcpClientAsync(wait.Token);}
            catch(OperationCanceledException){throw new InvalidOperationException("No request: "+e.Activity+" / "+e.Partial);}
            var stream=client.GetStream();var header=new byte[16384];int n=0;
            do{await stream.ReadExactlyAsync(header.AsMemory(n++,1),wait.Token);}
            while(n<4||Encoding.ASCII.GetString(header,n-4,4)!="\r\n\r\n");
            string h=Encoding.ASCII.GetString(header,0,n);
            var length=int.Parse(h.Split("\r\n").Single(x=>x.StartsWith("Content-Length:",StringComparison.OrdinalIgnoreCase)).Split(':')[1]);
            var data=new byte[length];await stream.ReadExactlyAsync(data,wait.Token);
            using var json=JsonDocument.Parse(data);
            var body=json.RootElement.GetProperty("messages").EnumerateArray().Last().GetProperty("content");
            string request=body.ValueKind==JsonValueKind.String?body.GetString():string.Join("\n",body.EnumerateArray().Select(a=>a.GetProperty("type").GetString()=="text"?a.GetProperty("text").GetString():"[image]"));
            return (client,request);
        }
        async Task Answer(TcpClient client,string content,bool finish){
            var evt=JsonSerializer.Serialize(new{choices=new[]{new{delta=new{content}}}});
            var stream=client.GetStream();
            await stream.WriteAsync(Encoding.UTF8.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/event-stream\r\nConnection: close\r\n\r\ndata: "+evt+"\n\n"+(finish?"data: [DONE]\n\n":"")),guard.Token);
            await stream.FlushAsync(guard.Token);
            await Until(()=>finish?!e.Busy:e.Partial.Contains(content),"Stream event "+content);
        }
        void Main(string name)=>Press(Find<Button>(d,name));
        edit.Text="多久会超时";
        var first=await ReadCall(()=>Main("发送"));
        using(first.Client){
            Check(e.WaitingForReply&&edit.Text==""&&w.Draft.Text=="","Clear the accepted draft at request start");
            edit.Text="我正写下一条";
            await Until(()=>!e.Busy,"Configured five-second timeout",9);
        }
        Check(e.Partial.Contains("超时")&&w.ReplyText.Contains("超时")&&edit.Text==w.Draft.Text&&edit.Text=="我正写下一条","Timeout explained in both windows without losing the new draft");
        Check(!Nodes<TextBlock>(d).Any(t=>t.IsVisible&&t.Text=="正在回复"),"Status never lags behind a timeout");
        await Capture(d,dir,"timeout");
        var again=await ReadCall(()=>Main("重试这条消息"));
        using(again.Client){
            Check(again.Request.Contains("多久会超时")&&!again.Request.Contains("我正写下一条"),"Retry sends the original text, not the draft");
            await Answer(again.Client,"超时重试成功",true);
        }
        Check(b.Messages().Count==2&&edit.Text=="我正写下一条","Retry leaves exactly one user message");
        var interrupt=await ReadCall(w.Submit);
        using(interrupt.Client){
            await Answer(interrupt.Client,"薄荷色的湖边",false);
            edit.Text="下一条仍然是草稿";
            Press(w.Primary);await Until(()=>!e.Busy,"Partial stop");
        }
        var row=b.TailRows(sid,1).Single();
        Check(row[1]=="assistant"&&row[2].Contains("薄荷色")&&b.Incomplete(sid,row[3]),"Partial reply saved");
        await Capture(d,dir,"continue");
        var next=await ReadCall(()=>Main("继续生成"));
        using(next.Client){
            Check(next.Request.Contains("薄荷色")&&next.Request.Contains("我正写下一条")&&!next.Request.Contains("下一条仍然是草稿"),"Resume includes the prior question and the last fragment");
            await Answer(next.Client,"飞来了几只白鹭。",true);
        }
        Check(b.Messages().Count==5&&w.Draft.Text=="下一条仍然是草稿","Resume creates no synthetic user message");
        w.Draft.Text="看看这张图片";
        w.Draft.RaiseEvent(new DataObjectPastingEventArgs(SharedAttachments326.PictureData(Sample(680,350,0)),false,"PNG"));
        await Until(()=>e.Attachments.Pasting.Count==0&&e.Attachments.Pending(sid).Count==1,"Photo paste");
        var media=await ReadCall(()=>Main("发送"));
        using(media.Client){
            Check(media.Request.Contains("[image]")&&w.Draft.Text==""&&edit.Text==""&&!e.Attachments.Pending(sid).Any(),"Sent picture in the chat instead of the composer");
            edit.Text="新问题不能误发";
            Press(w.Primary);await Until(()=>!e.Busy,"Stopped before first image token");
        }
        await Task.Delay(270);
        var retry=await ReadCall(()=>Press(Nodes<Button>(w).Single(x=>x.IsVisible&&x.Content?.ToString()=="重试这条消息")));
        using(retry.Client){
            Check(retry.Request==media.Request&&edit.Text=="新问题不能误发","Reused the exact selected photo and question");
            await Answer(retry.Client,"一个红色的圆",false);
            Press(w.Primary);await Until(()=>!e.Busy,"Stopped mid image response");
        }
        await Task.Delay(250);
        var resume=await ReadCall(()=>Main("继续生成"));
        using(resume.Client){
            Check(resume.Request.Contains("[image]")&&resume.Request.Contains("一个红色的圆")&&!resume.Request.Contains("新问题不能误发"),"Image continuation preserves image and partial text");
            await Answer(resume.Client,"在画面中央。",true);
        }
        Check(b.Messages().Count==8&&w.Draft.Text=="新问题不能误发"&&edit.Text==w.Draft.Text,"No duplicate photo and no loss of new draft after stop and retry");
        Check(!e.Activity.Contains("已停止"),"Recovery clears the earlier stop status");
        await Capture(d,dir,"resumed-image");
    }
}
