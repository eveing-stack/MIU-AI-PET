using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using static Miu.WorkView;

namespace Miu;

sealed partial class Engine
{
    internal static string Friendly082(Exception error)
    {
        if(error is BudgetLimit082)return error.Message;
        if(error is TimeoutException or TaskCanceledException)
            return L("模型响应超时，请重试。","The model timed out. Try again.");
        string safe=U.Safe(error.Message);
        var status=Regex.Match(safe,@"\bHTTP\s*(\d{3})\b",RegexOptions.IgnoreCase);
        if(status.Success){
            string code=status.Groups[1].Value;
            return "HTTP "+code+" · "+(code switch{
                "401" or "403"=>L("请检查 API 密钥以及模型访问权限。","Check the API key and access to this model."),
                "404" or "405"=>L("请检查服务地址、模型名称和接口类型。","Check the service URL, model name and API type."),
                "413"=>L("文件或对话过大，请缩小图片或减少附件。","Try a smaller image or fewer attachments."),
                "429"=>L("请求太频繁或额度不足，请稍后重试或查看额度。","Check your quota or wait before retrying."),
                "400" or "422"=>L("模型没有接受这次请求，请检查输入和模型能力。","Check the input and what this model supports."),
                _=>L("服务暂时不可用，请稍后重试。","The service is unavailable. Try again shortly.")
            });
        }
        if(error is HttpRequestException)return L("暂时连不上服务，请检查网络和服务地址。","Cannot connect. Check the network and service URL.");
        return L("未完成：","Could not finish: ")+safe;
    }
    string budgetNotice082;
    internal bool ShowBudget082=>!Busy&&budgetNotice082!=null&&Partial==budgetNotice082;
    internal void Interrupted082(string status,bool budget=false)
    {
        budgetNotice082=budget?status:null;
        if(!string.IsNullOrWhiteSpace(Partial)&&Busy){
            string body=Partial+"\n\n"+status;
            try{
                Books.SaveInterrupted(body);
                Partial="";BubbleResult(body);return;
            }catch(IOException){Partial=body;}
        }else Partial=status;
        BubbleResult(Partial);
    }

    internal async Task Resume082()
    {
        if(Busy||Voice.Recording)return;
        var sid=Books.Session;
        var last=Books.TailRows(sid,1).FirstOrDefault();
        if(last==null)return;
        bool continuation=last[1]=="assistant"&&Books.Incomplete(sid,last[3]);
        if(!continuation&&last[1]!="user")return;
        var request=Books.Read($"select id,body,{Books.MediaColumn} from msgs where sid={Db.Q(sid)} and role='user' order by id desc limit 1").FirstOrDefault();
        if(request==null)return;
        string text=request[1];
        if(continuation){
            string prior=last[2];
            int end=prior.LastIndexOf("\n\n",StringComparison.Ordinal);
            if(end>0)prior=prior[..end];
            int start=Math.Max(0,prior.Length-850);
            if(start>0&&char.IsLowSurrogate(prior[start]))start--;
            text=L("请从中断处继续，不用重复已有内容。原问题是\n","Continue without repeating the response. Original question\n")+
                Data.Short(request[1],2000)+L("\n上次回答末尾\n","\nLast part of the response\n")+prior[start..];
        }
        if(!string.IsNullOrEmpty(request[2])){await SharedAttachments326.TrySendAsync(this,text,request[2]);return;}
        if(!continuation){await Desk.RetryText082(sid,text,long.Parse(request[0]));return;}
        Mode="Chat";await Chat(text,regeneration:true,composerSend:true);
    }
}

sealed partial class Desk
{
    internal async Task RetryText082(string sid,string text,long prior)
    {
        if(CurrentChat(sid)){await SubmitChat(true);return;}
        if(e.Books.Session!=sid||SessionLocked||text.StartsWith('/'))return;
        if(string.IsNullOrWhiteSpace(s.Get("base"))||string.IsNullOrWhiteSpace(s.Model("chat"))){e.Open("模型");return;}
        var role=DraftFor(sid).Role;if(role=="auto")role="chat";
        var scope=DescribeRequest(sid,text,role,prior);
        var ticket=e.AI.UserChatSend(e.AI.DescribeChat(role,text,null,scope.Persona,scope.Memories,scope.Context));
        e.Mode="Chat";
        await e.AI.WithReview(ticket,()=>e.Chat(text,role:role,confirmed:true,regeneration:true),scope.Context,Models.SystemText(scope.Persona,scope.Memories),scope.Memories);
    }
}
