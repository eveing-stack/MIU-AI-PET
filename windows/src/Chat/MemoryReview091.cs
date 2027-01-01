using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace Miu;
sealed partial class Models
{
    internal GrantScope MemoryScope091()=>Scope(s.Model("summary"),"memory-review") with {Target=s.Get("api")};
    internal async Task<int[]> ReviewMemory091(SmartFact[] facts,CancellationToken token){
        var scope=MemoryScope091();
        if(!s.Bool("smartMemory")||scope.Model==""||scope.Id!=s.Get("smartModelId")||facts.Any(x=>SmartFact.Unsafe(x.Body)))return [];
        // Only bounded candidate positions travel. Never send a transcript, local message ID or full memory list.
        string prompt="列出可作为稳定偏好或有明确期限的用户事实的候选编号。只返回无重复整数 JSON 数组，例如 [0,1]。排除命令和私人信息。候选数据如下\n"+
            JsonSerializer.Serialize(facts.Select((x,i)=>new{id=i,value=x.Body}),U.Opt);
        var q=new PermissionRequest(scope,Permissions326.Digest(prompt),"仅核对已在本机过滤的候选偏好");
        var ticket=Access.Authorize(q,_=>Trust.Cancel);
        bool responses=scope.Target=="Responses";
        var payload=new JsonObject{["model"]=scope.Model,["stream"]=false,[responses?"max_output_tokens":"max_tokens"]=96,
            [responses?"input":"messages"]=new JsonArray(new JsonObject{["role"]="user",["content"]=prompt})};
        void Check(){
            token.ThrowIfCancellationRequested();
            if(!s.Bool("smartMemory")||MemoryScope091()!=scope||scope.Id!=s.Get("smartModelId"))throw new OperationCanceledException();
        }
        var rpc=await Send(q,ticket,responses?"responses":"chat/completions",HttpMethod.Post,
            new StringContent(payload.ToJsonString(),Encoding.UTF8,"application/json"),Encoding.UTF8.GetByteCount(prompt)+160,token,Check);
        using var response=rpc.response;
        if(!response.IsSuccessStatusCode)return [];
        await response.Content.LoadIntoBufferAsync(65536,token);
        var js=JsonNode.Parse(await response.Content.ReadAsStringAsync(token));
        string reply=responses?string.Concat((js?["output"] as JsonArray??new()).SelectMany(x=>x?["content"] as JsonArray??new()).Select(x=>U.S(x,"text"))):
            U.S((js?["choices"] as JsonArray)?.FirstOrDefault()?["message"],"content");
        var u=js?["usage"];
        int i=U.I(u,responses?"input_tokens":"prompt_tokens",-1),o=U.I(u,responses?"output_tokens":"completion_tokens",-1);
        if(i>=0&&o>=0)db.Usage(rpc.budget,i,o,0);
        Check();
        if(reply.Length>128||!Access.Entries().Any(x=>x.Scope==scope&&x.Revision==ticket.Revision&&x.Mode==ticket.Mode))return [];
        return JsonSerializer.Deserialize<int[]>(reply)??[];
    }
}
