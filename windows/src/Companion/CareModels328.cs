using System;using System.IO;using System.Linq;using System.Text;using System.Text.Json.Nodes;using System.Net.Http;using System.Threading;using System.Threading.Tasks;
namespace Miu;sealed partial class Models {
 // The proactive feature, generation mode and daily budget are checked by the scheduler.
 internal GrantScope CareScope(string model)=>Scope(model,"proactive-text");
 internal (int reserve,PermissionTicket ticket) CarePlan(string model,string prompt,int cap){if(string.IsNullOrWhiteSpace(model))throw new IOException("未配置主动模型");var q=CareRequest(model,prompt,cap);var ticket=Access.Authorize(q);return (Math.Min(4000,prompt.Length+72+cap),ticket);}
 PermissionRequest CareRequest(string model,string prompt,int cap)=>new(CareScope(model),Permissions326.Digest(prompt,model,cap.ToString()),"仅短问候草案和允许的话题标签");
 internal async Task<(string text,int? used)> CareOnce(string model,string prompt,PermissionTicket ticket,int cap,CancellationToken ct){var q=CareRequest(model,prompt,cap);bool responses=s.Get("api")=="Responses";var body=new JsonObject{["model"]=model,[responses?"input":"messages"]=new JsonArray(new JsonObject{["role"]="user",["content"]=prompt}),[responses?"max_output_tokens":"max_tokens"]=cap,["stream"]=false};var rpc=await Send(q,ticket,responses?"responses":"chat/completions",HttpMethod.Post,new StringContent(body.ToJsonString(),Encoding.UTF8,"application/json"),Math.Min(4000,prompt.Length+72+cap),ct);using var res=rpc.response;if(!res.IsSuccessStatusCode)throw new IOException("HTTP "+(int)res.StatusCode);var js=JsonNode.Parse(await res.Content.ReadAsStringAsync(ct));string answer=responses?string.Concat((js?["output"] as JsonArray??new()).SelectMany(x=>x?["content"] as JsonArray??new()).Select(x=>U.S(x,"text"))):U.S((js?["choices"] as JsonArray)?.FirstOrDefault()?["message"],"content");if(string.IsNullOrWhiteSpace(answer)||answer.Length>400)throw new IOException("未收到有效的简短问候");var u=js?["usage"];int i=U.I(u,responses?"input_tokens":"prompt_tokens",-1),o=U.I(u,responses?"output_tokens":"completion_tokens",-1);if(i>=0&&o>=0){db.Usage(rpc.budget,i,o,U.I(u?[responses?"input_tokens_details":"prompt_tokens_details"],"cached_tokens",0));return(answer,i+o);}return(answer,null);}
 string ChatProfile091(){
    if(!db.RecallPaused)return s.P.ToJsonString();
    var copy=(JsonObject)s.P.DeepClone();copy.Remove("user");return copy.ToJsonString();
 }
 internal string LivingSystem(string user,string role)=>s.Prompt+"\n角色："+ChatProfile091()+"\n"+Persona328.Context(s,db,user,role)+
    "\n遵循用户要求的输出格式。没有特殊要求时，长回复可使用 Markdown。用户请你撰写可复用的提示词时，将每一份完整提示词分别放在标记为 prompt 的 Markdown 围栏代码块内，说明放在块外。需要可复制的 Markdown 源码时，使用标记为 markdown 的围栏，外层围栏长于内部围栏。";
}
