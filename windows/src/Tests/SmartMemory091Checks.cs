using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Miu;
static partial class Release082Checks
{
    // Loopback only. Capture counts, never the full request body.
    static async Task SmartUi091(Engine e,string dir){
        using var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();
        var s=e.S;var b=e.Books;var d=e.Desk;
        s.S["base"]="http://127.0.0.1:"+((IPEndPoint)listener.LocalEndpoint).Port+"/v1";
        s.S["api"]="Chat Completions";s.S["chat"]="fixture";s.S["summary"]="memory-fixture";s.S["retry"]=0;
        s.S["smartMemory"]=false;s.S.Remove("smartModelId");
        using var guard=new CancellationTokenSource(TimeSpan.FromSeconds(65));
        int calls=0;
        async Task Page(string name){
            await Task.Delay(400);var root=(FrameworkElement)d.Content;
            var bmp=new RenderTargetBitmap((int)Math.Ceiling(root.ActualWidth),(int)Math.Ceiling(root.ActualHeight),96,96,PixelFormats.Pbgra32);
            bmp.Render(root);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
            using var file=File.Create(Path.Combine(dir,name+".png"));encoder.Save(file);
        }
        File.WriteAllText(Path.Combine(dir,"loopback.tsv"),"learning\tsend_to_first_delta_ms\tcall\n");
        async Task<(TcpClient client,JsonElement msgs)> Receive(){
            using var wait=CancellationTokenSource.CreateLinkedTokenSource(guard.Token);wait.CancelAfter(5000);
            var client=await listener.AcceptTcpClientAsync(wait.Token);calls++;
            var stream=client.GetStream();var header=new byte[16384];int n=0;
            do{await stream.ReadExactlyAsync(header.AsMemory(n++,1),wait.Token);}
            while(n<4||Encoding.ASCII.GetString(header,n-4,4)!="\r\n\r\n");
            string h=Encoding.ASCII.GetString(header,0,n);
            var length=int.Parse(h.Split("\r\n").Single(x=>x.StartsWith("Content-Length:",StringComparison.OrdinalIgnoreCase)).Split(':')[1]);
            var data=new byte[length];await stream.ReadExactlyAsync(data,wait.Token);
            using var doc=JsonDocument.Parse(data);
            return (client,doc.RootElement.GetProperty("messages").Clone());
        }
        async Task Answer(TcpClient client,string value,bool stream,Stopwatch watch=null){
            string payload=stream?"data: "+JsonSerializer.Serialize(new{choices=new[]{new{delta=new{content=value}}}})+"\n\ndata: [DONE]\n\n":
                JsonSerializer.Serialize(new{choices=new[]{new{message=new{content=value}}},usage=new{prompt_tokens=32,completion_tokens=4}});
            var bytes=Encoding.UTF8.GetBytes(payload);
            var header=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nConnection: close\r\nContent-Type: "+(stream?"text/event-stream":"application/json")+"\r\nContent-Length: "+bytes.Length+"\r\n\r\n");
            using(client){
                var net=client.GetStream();await net.WriteAsync(header,guard.Token);
                if(stream){
                    int tail=Encoding.UTF8.GetByteCount("data: [DONE]\n\n");
                    await net.WriteAsync(bytes.AsMemory(0,bytes.Length-tail),guard.Token);
                    await net.FlushAsync(guard.Token);
                    while(!e.Partial.Contains(value))await Task.Delay(2,guard.Token);
                    File.AppendAllText(Path.Combine(dir,"loopback.tsv"),$"{s.Bool("smartMemory")}\t{watch.Elapsed.TotalMilliseconds:F2}\t{calls}\n");
                    await net.WriteAsync(bytes.AsMemory(bytes.Length-tail),guard.Token);
                }else await net.WriteAsync(bytes,guard.Token);
                await net.FlushAsync(guard.Token);
            }
        }
        async Task<string> Chat(TextBox editor,string text,Action send){
            editor.Focus();editor.Text=text;var sw=Stopwatch.StartNew();send();
            var request=await Receive();
            await Answer(request.client,"收到。",true,sw);await Until(()=>!e.Busy,"M09 loopback stream completed");
            await b.WhenLearned.WaitAsync(guard.Token);await Task.Delay(160);
            Check(editor.IsKeyboardFocusWithin,"M02 focus retained");
            return request.msgs[0].GetProperty("content").GetString();
        }
        void PressMain()=>Press(Find<Button>(d,"发送"));
        int Count(Window window,string name)=>Nodes<Button>(window).Count(x=>x.IsVisible&&AutomationProperties.GetName(x)==name);
        d.Select("聊天");await Task.Delay(420);
        var draft=Find<TextBox>(d,"消息草稿");
        await Chat(draft,"我一直习惯中文教程",PressMain);
        Check(b.MemoryItems().Count==0&&calls==1,"M01 explicitly disabled local learning");
        s.S["smartMemory"]=true;
        await Chat(draft,"我一直习惯中文教程",PressMain);
        Check(b.MemoryItems().Count==1&&calls==2&&Count(d,"查看")==1,"M02 main notification");
        await Page("memory-chat-saved");
        Press(Find<Button>(d,"查看"));await Page("memory-changes");
        Press(Find<Button>(d,"查看原消息"));await Task.Delay(220);
        Check(Find<TextBox>(d,"消息草稿")!=null,"M02 opened source message");
        e.Dispatch("bubble");await Task.Delay(250);var w=e.bubble;
        await Chat(w.Draft,"以后教程用英文",w.Submit);
        Check(Count(w,"查看")==1&&Count(d,"查看")==0&&b.MemoryItems().Single().Body.Contains("英文"),"M02 one bubble notice");
        w.SavePreview(Path.Combine(dir,"memory-bubble-updated.png"));
        Press(Find<Button>(w,"撤销"));
        Check(b.MemoryItems().Single().Body.Contains("中文"),"M05 undo in bubble");
        w.Hide();d.Activate();d.Select("聊天");await Task.Delay(300);
        Press(Find<Button>(d,"新对话"));await Task.Delay(200);
        draft=Find<TextBox>(d,"消息草稿");
        string system=await Chat(draft,"玻璃边缘怎么打亮",PressMain);
        Check(system.Contains("教程用中文")&&b.LastRecall.Contains("教程用中文"),"M06 exact outgoing memory on new conversation");
        b.SetSessionPrivacy(false,true);
        system=await Chat(draft,"玻璃边缘怎么打亮",PressMain);
        Check(!system.Contains("教程用中文")&&b.LastRecall=="","M06 no reference in actual request");
        b.SetSessionPrivacy(false,false);
        for(int sample=0;sample<10;sample++){
            s.S["smartMemory"]=sample%2!=0;
            await Chat(draft,"我一直习惯中文教程",PressMain);
        }
        int chatCount=calls;
        d.Select("记忆");await Page("memory-page");
        Press(Find<Button>(d,"学习与隐私"));await Page("memory-settings");
        Words.English=true;s.S["theme"]="深色";s.S["language"]="en-US";d.Width=960;d.Height=640;
        d.Select("记忆");d.ApplyThemeTest();await Page("memory-dark-small");
        Press(Find<Button>(d,"Changes"));await Page("memory-history-dark");
        Words.English=false;s.S["language"]="zh-CN";
        var scope=e.AI.MemoryScope091();
        s.S["smartModelId"]=scope.Id;
        b.CommitUser091("我喜欢摄影",true,false);await b.WhenLearned;
        Check(!listener.Pending()&&b.MemoryItems().Count==1,"M07 chat permission cannot grant background analysis");
        e.AI.Access.Authorize(new PermissionRequest(scope,"setup",""),_=>Trust.Always);
        b.CommitUser091("我喜欢摄影，账号为000123",true,false);await b.WhenLearned;
        Check(!listener.Pending(),"M07 sensitive input rejected before separate model request");
        b.CommitUser091("我喜欢摄影",true,false);
        var review=await Receive();var prompt=review.msgs[0].GetProperty("content").GetString();
        Check(review.msgs.GetArrayLength()==1&&!prompt.Contains("000123")&&!prompt.Contains("中文")&&prompt.Contains("喜欢摄影"),"M07 bounded filtered candidate only");
        await Answer(review.client,"[0]",false);await b.WhenLearned;
        Check(b.MemoryItems().Count==2,"M08 confirmed local candidate");
        b.CommitUser091("我喜欢音乐",true,false);var bad=await Receive();
        await Answer(bad.client,"{\"value\":\"injected\"}",false);await b.WhenLearned;
        Check(b.MemoryItems().Count==2,"M08 malformed reply rejected");
        s.S["dailyLimitsEnabled"]=true;s.S["maxCalls"]=1;
        b.CommitUser091("我喜欢喝茶",true,false);await b.WhenLearned;
        Check(!listener.Pending()&&b.MemoryItems().Count==2,"M08 no request on exhausted budget");
        File.WriteAllText(Path.Combine(dir,"redacted-model.json"),JsonSerializer.Serialize(new{
            endpoint="loopback",chat=chatCount,learning=calls-chatCount,filtered=true,usage=b.Stats(),externalRequests=0
        },U.Opt));
    }
}
