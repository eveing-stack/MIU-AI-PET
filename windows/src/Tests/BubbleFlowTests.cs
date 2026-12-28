using System;using System.IO;using System.Linq;using System.Text;using System.Text.Json;using System.Text.Json.Nodes;using System.Net;using System.Net.Sockets;using System.Threading;using System.Threading.Tasks;using System.Collections.Generic;using System.Windows;using System.Windows.Controls;using System.Windows.Automation;using System.Windows.Threading;using System.Windows.Input;
namespace Miu {static class BubbleFlowTests {internal static async Task Attachments(Engine e,string dir,List<string> checks)
{
    string sid=e.Books.Session;var w=e.bubble;string path=Path.Combine(dir,"附件验收-中文.txt");File.WriteAllText(path,"雨景参考：保留猫头像和录音按钮。",Encoding.UTF8);
    var previous=e.S.S["attachmentsLocalOnly"]?.DeepClone();e.S.S["attachmentsLocalOnly"]=true;
    static void Check(bool yes,string why){if(!yes)throw new InvalidOperationException(why);}
    async Task DirectSend(Action trigger){int prior=e.Books.Messages().Count;trigger();for(int i=0;i<120&&e.Books.Messages().Count<=prior;i++){if(Application.Current.Windows.Cast<Window>().Any(x=>x.IsVisible&&(x.Title=="确认发送附件"||x.Title=="本机分析范围")))throw new Exception("unexpected attachment modal");await Task.Delay(40);}Check(e.Books.Messages().Count>prior,"direct attachment not sent");}
    try{
        w.ShowNear();w.Width=396;w.Height=266;w.Draft.Clear();w.SetReply("附件已就绪。预览后，可以把它和这条对话一起发送。",true);
        var data=new DataObject(DataFormats.FileDrop,new[]{path});w.Draft.RaiseEvent(new DataObjectPastingEventArgs(data,false,DataFormats.FileDrop));
        for(int i=0;i<120 && !e.Attachments.Pending(sid).Any(x=>x.Label==Path.GetFileName(path));i++)await Task.Delay(40);
        var asset=e.Attachments.Pending(sid).Single(x=>x.Label==Path.GetFileName(path));for(int i=0;i<50&&!w.Primary.IsEnabled;i++)await Task.Delay(20);Check(w.Primary.IsEnabled,"attachment-only bubble disabled");
        Check(e.Attachments.Pending(sid).Any(x=>x.Id==asset.Id),"selected item missing");
        w.SavePreview(Path.Combine(dir,"bubble-attachment.png"));w.Transfer("聊天");await Task.Delay(140);e.Desk.UpdateLayout();
        var editor=BubbleChecks.Visuals<TextBox>(e.Desk).First(t=>AutomationProperties.GetName(t)=="消息草稿");editor.Clear();var send=BubbleChecks.Visuals<Button>(e.Desk).First(b=>AutomationProperties.GetName(b)=="发送");Check(send.IsEnabled&&sid==e.Books.Session,"shared attachment not carried into same chat");
        w.ShowNear();w.Draft.Clear();editor.Clear();e.Attachments.Choose(asset.Id,false);
        Check(!w.Primary.IsEnabled&&!send.IsEnabled,"Changed/remove did not disable both mounted composers");
        e.Attachments.Choose(asset.Id,true);Check(w.Primary.IsEnabled&&send.IsEnabled,"Changed/reuse did not enable both mounted composers");
        checks.Add("两个真实窗口同时挂载且文本为空：仅触发库 Changed，移除后两按钮同步禁用，复用后两按钮同步启用，未触发 TextChanged");w.Hide();e.Desk.Activate();
        await DirectSend(()=>send.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)));
        var pair=e.Books.TailRows(sid,2);
        Check(e.Books.Session==sid&&pair.Count==2&&pair[0][1]=="assistant"&&pair[1][1]=="user"&&pair[1][2]=="分析附件"
            &&pair[1][4]==asset.Id&&e.Attachments.Sent(sid,pair[1][4]).Single().Label==asset.Label&&w.ReplyText.Contains("雨景参考"),
            "local-only attachment send did not reach history and bubble");
        Check(!e.Attachments.Pending(sid).Any()&&!send.IsEnabled&&!w.Primary.IsEnabled,"sent attachment still staged");
        e.Attachments.Choose(asset.Id,true);Check(send.IsEnabled,"history asset not reusable");
        editor.Text="同名草稿";e.Desk.Hide();w.ShowNear();w.Draft.Text="同名草稿";await DirectSend(w.Submit);Check(w.Draft.Text==""&&editor.Text=="同名草稿","shared success cleared wrong composer");
        await w.Dispatcher.InvokeAsync(w.UpdateLayout,DispatcherPriority.ContextIdle);
        var well=w.Client.Children.OfType<Border>().Single();
        Check(well.ActualHeight-well.Child.DesiredSize.Height<20,"empty attachment strip still reserves space");
        e.Attachments.Choose(asset.Id,false);
        checks.Add("真实附件库与两个编辑器：仅附件可发送、无二次确认、同会话带到聊天、本机分析写入历史、移除/复用、同文草稿只清发起方（无外网）");
    }finally{if(previous==null)e.S.S.Remove("attachmentsLocalOnly");else e.S.S["attachmentsLocalOnly"]=previous;}
}
public static async Task Run(Engine eng,List<string> checks){using var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();var s=eng.S;s.S["base"]="http://127.0.0.1:"+((IPEndPoint)listener.LocalEndpoint).Port+"/v1";s.S["chat"]="fixture";s.S["retry"]=0;s.S["api"]="Chat Completions";var pending=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(20));var server=Task.Run(async()=>{for(int turn=0;turn<3;turn++){using var client=await listener.AcceptTcpClientAsync(timeout.Token);using var st=client.GetStream();var buff=new List<byte>();var one=new byte[1];while(buff.Count<16000){if(await st.ReadAsync(one,timeout.Token)!=1)throw new IOException("fixture request closed");buff.Add(one[0]);if(buff.Count>=4&&Encoding.ASCII.GetString(buff.ToArray(),buff.Count-4,4)=="\r\n\r\n")break;}var headers=Encoding.ASCII.GetString(buff.ToArray());var len=headers.Split("\r\n").FirstOrDefault(l=>l.StartsWith("Content-Length:",StringComparison.OrdinalIgnoreCase));if(len!=null)await st.ReadExactlyAsync(new byte[int.Parse(len.Split(':')[1])],timeout.Token);async Task Write(string str){await st.WriteAsync(Encoding.UTF8.GetBytes(str),timeout.Token);await st.FlushAsync(timeout.Token);}if(turn==2){await Write("HTTP/1.1 503 Unavailable\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");continue;}await Write("HTTP/1.1 200 OK\r\nContent-Type: text/event-stream\r\nConnection: close\r\n\r\n");string ev(string text)=>"data: "+JsonSerializer.Serialize(new{choices=new[]{new{delta=new{content=text}}}})+"\n\n";if(turn==0){await Write(ev("首段")+ev("，第二段 [emotion:Happy]")+"data: [DONE]\n\n");}else{await Write(ev("已接收部分文字"));await pending.Task.WaitAsync(timeout.Token);}}});var w=eng.bubble;var prior=eng.AI.Access.Prompt;eng.AI.Access.Prompt=q=>Uri.TryCreate(q.Scope.Base,UriKind.Absolute,out var u)&&u.IsLoopback&&u.Port==((IPEndPoint)listener.LocalEndpoint).Port?Trust.Once:Trust.Cancel;try{await eng.Chat("夹具验证一",confirmed:true);if(w.ReplyText!="首段，第二段"||eng.Emotion!="Happy")throw new Exception("fixture reply/label mismatch: "+w.ReplyText+" / "+eng.Emotion);var interrupted=eng.Chat("夹具验证二",confirmed:true);for(int i=0;i<70&&!w.ReplyText.Contains("部分文字");i++)await Task.Delay(45);if(!eng.Busy||!w.ReplyText.Contains("部分文字"))throw new Exception("no partial");w.Draft.Text="边回复边编写的下一条";w.Primary.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));await interrupted.WaitAsync(timeout.Token);pending.TrySetResult(true);if(!w.ReplyText.Contains("部分文字")||!w.ReplyText.Contains("已停止")||eng.Busy||w.Draft.Text!="边回复边编写的下一条")throw new Exception("cancel lost partial/draft");await eng.Chat("夹具验证三",confirmed:true);if(!w.ReplyText.Contains("503")||eng.Busy)throw new Exception("error not visible");await server;checks.Add("本机测试服务端：气泡流式显示、完整回复去除情绪标签、停止保留已收内容、HTTP 503 就地显示");}finally{eng.AI.Access.Prompt=prior;pending.TrySetResult(true);}}}
}


