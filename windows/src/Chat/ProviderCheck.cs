using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace Miu;
internal sealed class ProviderHistory
{
    readonly Store store; readonly string file; static readonly object gate=new();
    internal ProviderHistory(Store s){store=s;file=Path.Combine(s.MachineRoot,"security",Permissions326.Digest(s.Config.ToUpperInvariant()),"provider-status.json");}
    JsonObject Read(){try{return File.Exists(file)?JsonNode.Parse(File.ReadAllText(file)) as JsonObject??new():new();}catch(System.Text.Json.JsonException){return new();}}
    string Id(GrantScope s,string api)=>Permissions326.Digest(s.Provider,s.Base,s.Model,s.Kind,api);
    public JsonObject Get(GrantScope scope,string api){lock(gate)return Read()[Id(scope,api)]?.DeepClone() as JsonObject??new();}
    void Write(GrantScope scope,string api,Action<JsonObject> edit){lock(gate){var all=Read();var key=Id(scope,api);var row=all[key] as JsonObject;if(row==null)all[key]=row=new JsonObject();edit(row);row["at"]=DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss");row["ticks"]=DateTime.UtcNow.Ticks;U.Atomic(file,all.ToJsonString());}}
    public void Success(GrantScope scope,string api,string route,bool sse,bool usage,long ms,bool verified){Write(scope,api,j=>{j["ok"]=verified;j["status"]=verified?"已验证":"收到响应，识别未通过";if(verified)j["route"]=route;j["sse"]=sse;j["usage"]=usage;j["ms"]=ms;});}
    public void Catalog(GrantScope scope,string protocol,string[] ids)=>Write(scope,protocol,j=>{j["ids"]=new JsonArray(ids.Select(x=>(JsonNode)JsonValue.Create(x)).ToArray());j["count"]=ids.Length;j["ok"]=true;j["status"]="收到 "+ids.Length+" 个模型 ID";});
    public void Status(GrantScope scope,string api,bool ok,string text)=>Write(scope,api,j=>{j["ok"]=ok;j["status"]=text;});
    public string[] Routes(GrantScope scope,string api){var current=Get(scope,api);if(scope.Kind=="chat-text"){var probe=Get(scope with{Kind="probe-chat"},api);if(U.S(probe,"route")!=""&&(long?)probe["ticks"]>((long?)current["ticks"]??0))current=probe;}var best=U.S(current,"route");return best=="Responses"?new[]{"Responses","Chat Completions"}:new[]{"Chat Completions","Responses"};}
}
internal static class ProviderCheck
{
    internal static bool IsRed(string answer)=>new[]{"red","红","红色"}.Contains(answer.Trim().TrimEnd('.','。','!','！').Trim(),StringComparer.OrdinalIgnoreCase);
    internal static GrantScope Target(Store s,string what)=>new(s.Get("provider").Trim(),Models.Normalize(s.Get("base")).AbsoluteUri,what=="目录"?"":s.Model(what=="图像"?"vision":what=="工具"?"tools":"chat"),what switch{"目录"=>"catalog","图像"=>"probe-image","工具"=>"probe-tools",_=>"probe-chat"});
    internal static async Task<string[]> Probe(Store s,Models api,string what,CancellationToken ct){var scope=Target(s,what);var protocol=s.Get("api");try{if(what=="目录"){var list=await api.List(ct);api.History.Catalog(scope,protocol,list);return list;}var txt=await api.Talk(what=="工具"?Models.ProbeTool:what=="图像"?Models.ProbeVision:Models.ProbeText,what=="图像"?"vision":what=="工具"?"tools":"chat",null,ct,what=="图像"?Models.Red.Value:null,true,what=="工具");if(what=="图像"&&!IsRed(txt))throw new IOException(WorkView.L("模型没有认出内置的红色色块，请检查视觉模型。","The model did not identify the red swatch. Check the vision model."));return Array.Empty<string>();}catch(OperationCanceledException){api.History.Status(scope,protocol,false,"未授权、已取消或超时");throw;}catch(Exception ex){api.History.Status(scope,protocol,false,Data.Short(Engine.Friendly082(ex),150));throw;}}
    // The CLI is noninteractive: existing matching local rules are required; --test-chat is not a grant.
    public static async Task<int> Run(Store s,string dest,bool connect){var r=new JsonObject{["time"]=DateTimeOffset.Now.ToString("o"),["catalog"]=false,["chat"]=false};using var api=new Models(s,new Books(s));using var ct=new CancellationTokenSource(TimeSpan.FromSeconds(65));int code=1;try{r["provider"]=s.Get("provider");r["host"]=api.Base().DnsSafeHost;var list=await Probe(s,api,"目录",ct.Token);r["catalog"]=true;r["count"]=list.Length;if(connect){await Probe(s,api,"聊天",ct.Token);r["chat"]=true;r["model"]=s.Model("chat");r["format"]=api.LastMode;r["sse"]=api.LastSse;r["usageReturned"]=api.LastUsage;}code=0;}catch(Exception ex){r["error"]=U.Safe(ex.Message);}U.Atomic(dest,r.ToJsonString(U.Opt));return code;}
}
