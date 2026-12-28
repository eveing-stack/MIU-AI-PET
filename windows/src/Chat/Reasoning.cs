using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace Miu;

internal static class Reasoning
{
    internal static readonly string[] Levels={"auto","low","medium","high","max"};
    internal static int Index(Store store){
        int i=Array.IndexOf(Levels,store.Get("effort"));
        return i<0?Levels.Length-1:i;
    }
    internal static string Name(int index)=>Words.English?
        index switch{0=>"Auto",1=>"Low",2=>"Medium",3=>"High",_=>"Max"}:
        index switch{0=>"跟随",1=>"低",2=>"中",3=>"高",_=>"最高"};

    internal static void Apply(JsonObject body,bool responses,string value){
        body.Remove(responses?"reasoning":"reasoning_effort");
        if(value=="auto")return;
        if(responses)body["reasoning"]=new JsonObject{["effort"]=value};
        else body["reasoning_effort"]=value;
    }

    // Only negotiate on an explicit rejection of this parameter, before any output.
    internal static async Task<string> Fallback(HttpResponseMessage response,string value,CancellationToken token){
        if(value=="auto"||(int)response.StatusCode is not (400 or 422))return null;
        var data=new byte[8192];
        var stream=await response.Content.ReadAsStreamAsync(token);
        int length=await stream.ReadAtLeastAsync(data,data.Length,false,token);
        string error=Encoding.UTF8.GetString(data,0,length).ToLowerInvariant();
        string param="";
        try{
            var root=JsonNode.Parse(error);
            if(root is JsonObject obj && obj["error"] is JsonObject e){
                param=U.S(e,"param");
                error=U.S(e,"code")+" "+U.S(e,"message");
            }
        }catch(JsonException){}
        if(param!=""&&param is not ("reasoning" or "reasoning.effort" or "reasoning_effort"))return null;
        if(param==""&&!error.Contains("reasoning_effort")&&!error.Contains("reasoning.effort"))return null;
        if(error.Contains("unsupported_parameter")||error.Contains("unknown parameter")||error.Contains("unrecognized request argument"))return "auto";
        if(!new[]{"unsupported","not supported","does not support","invalid","allowed values","not permitted","不支持","无效"}.Any(error.Contains))return null;
        if(value=="max"&&(error.Contains("xhigh")||error.Contains("unsupported_value")&&!error.Contains("high")))return "xhigh";
        if(value is "max" or "xhigh"&&(error.Contains("unsupported_value")||error.Contains("high")||error.Contains("invalid value")))return "high";
        return "auto";
    }
}

sealed partial class Models
{
    // Compatibility is scoped to a single service, model, protocol and requested level.
    readonly ConcurrentDictionary<(string Url,string Model,string Api,string Requested),string> effortOverrides=new();
    internal string EffortNote(string model){
        var pref=Reasoning.Levels[Reasoning.Index(s)];
        string protocol=s.Get("api");
        if(protocol=="自动")protocol=LastMode;
        if(effortOverrides.IsEmpty||protocol==null||string.IsNullOrWhiteSpace(s.Get("base")))return "";
        string url;
        try{url=Base().AbsoluteUri;}catch(InvalidOperationException){return "";}
        if(!effortOverrides.TryGetValue((url,model,protocol,pref),out var value))return "";
        if(value=="auto")return WorkView.L("此接口不接受所选强度，本次跟随模型。","This endpoint uses the model default.");
        return WorkView.L($"此接口使用兼容档位 {value}。",$"This endpoint uses {value}.");
    }
}