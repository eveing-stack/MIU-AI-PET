using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.ComponentModel;

namespace Miu {
 static class Data {
  static Dictionary<string,object> Empty=new Dictionary<string,object>();
  internal static Dictionary<string,object> D(object x){return x as Dictionary<string,object> ?? Empty;}
  internal static object V(object x,string k){object v; return D(x).TryGetValue(k,out v)?v:null;}
  internal static object First(object x,params string[] keys){foreach(var k in keys){var v=V(x,k);if(v!=null && (!(v is string)||((string)v).Length>0))return v;}return null;}
  internal static string S(object x){return x as string ?? (x==null?"":Convert.ToString(x,CultureInfo.InvariantCulture));}
  internal static string S(object x,string k){return S(V(x,k));}
  internal static long N(object x){long n;return long.TryParse(S(x),out n)?n:0;}
  internal static IEnumerable<object> A(object x){return x as IEnumerable<object> ?? new object[0];}
  internal static readonly Codec J=new Codec();
  internal static object Parse(string s){try{return J.DeserializeObject(s);}catch(JsonException){return null;}catch(ArgumentException){return null;}}
  internal static bool SecretField(string key)=>SensitiveKey.IsMatch(key);
  static readonly TimeSpan RegexTime=TimeSpan.FromSeconds(1);
  static readonly Regex[] Secrets={
   new Regex(@"(?is)-----BEGIN [^\r\n-]{0,50}PRIVATE KEY-----.*?(?:-----END [^\r\n-]{0,50}PRIVATE KEY-----|\z)",RegexOptions.Compiled,RegexTime),
   new Regex(@"(?i)(\b(?:Bearer|Basic)\s+)[^\s'""`,;<>\]\\]+",RegexOptions.Compiled,RegexTime),
   new Regex(@"(?i)\b(?:sk-(?:proj-|svcacct-|ant-)?[a-z0-9_\-]{8,}|github_pat_[a-z0-9_]{12,}|gh[pousr]_[a-z0-9]{12,}|xox[baprs]-[a-z0-9-]{8,}|(?:AKIA|ASIA)[A-Z0-9]{16}|AIza[a-z0-9_-]{20,}|hf_[a-z0-9]{16,}|eyJ[A-Za-z0-9_-]{6,}\.[A-Za-z0-9_-]{6,}\.[A-Za-z0-9_-]{6,})\b",RegexOptions.Compiled,RegexTime),
   new Regex(@"(?i)(://[^/\s:@]+:)[^@/\s]+(?=@)",RegexOptions.Compiled,RegexTime),
   new Regex(@"(?im)((?<![\w.-])(?:[\w.-]{0,64}?(?:api[-_ ]?key|(?:access|refresh|id|auth|session|oauth|github|gh|npm|azure|personal[-_]?access)[-_ ]?token|token|auth|password|passwd|credential|secret|cookie)|proxy[-_]?authorization|authorization)(?:[\w.-]*(?:key|token|secret|password))?['""`]?\s*(?:=|:|\s(?=['""`]))\s*)(?:""[^""\r\n]*""|'[^'\r\n]*'|[^\s,;\]}""'`]+)",RegexOptions.Compiled,RegexTime),
   new Regex(@"(?i)((?:--(?:api-key|password|token|client-secret|access-token)|-AsPlainText)\s+)(?:""[^""\r\n]*""|'[^'\r\n]*'|[^\s;]+)",RegexOptions.Compiled,RegexTime)
  };
  static readonly Regex SensitiveKey=new Regex(@"(?i)(?:api.?key|password|passwd|private.?key|client.?secret|authorization|cookie|credential|^(?:access|refresh|id|auth|session)?[_-]?token$|^secret$)");
  static readonly Regex Escapes=new Regex(@"\x1B(?:\[[0-?]*[ -/]*[@-~]|\][^\x07]*(?:\x07|\x1B\\)|[@-_])|[\x00-\x08\x0B\x0C\x0E-\x1F\x7F]");
  internal static string Safe(string s){if(string.IsNullOrEmpty(s))return "";try{ s=Escapes.Replace(s,""); s=Secrets[0].Replace(s,"[已遮蔽]");s=Secrets[1].Replace(s,"$1[已遮蔽]");s=Secrets[2].Replace(s,"[已遮蔽]");for(int j=3;j<Secrets.Length;j++)s=Secrets[j].Replace(s,"$1[已遮蔽]");return s;}catch(RegexMatchTimeoutException){return "[内容过于复杂，已隐藏]";}}
  static object Clean(object x,int depth){if(depth>48)return "[深度超限]";var stringValue=x as string;if(stringValue!=null&&stringValue.StartsWith("data:",StringComparison.OrdinalIgnoreCase)&&stringValue.IndexOf(";base64,",StringComparison.OrdinalIgnoreCase)>=0)return "[嵌入媒体，原始载荷省略]";var d=x as Dictionary<string,object>;if(d!=null){var media=Media(S(d,"type"));if(media!=null)return media;var y=new Dictionary<string,object>();foreach(var p in d){if(p.Key=="encrypted_content"||p.Key=="raw_content"||p.Key=="internal_chat_message_metadata_passthrough"||p.Key=="base_instructions"||p.Key=="retained_context")continue;y[Safe(p.Key)]=SensitiveKey.IsMatch(p.Key)?"[已遮蔽]":Clean(p.Value,depth+1);}return y;}var a=x as IEnumerable<object>;if(a!=null)return a.Select(v=>Clean(v,depth+1)).ToArray();return x is string?Safe((string)x):x;}
  internal static string Media(string type){switch(type){case "image":case "input_image":case "output_image":case "image_url":case "audio":case "input_audio":case "output_audio":case "file":case "input_file":return "[媒体返回："+type+"，原始载荷省略]";default:return null;}}
  internal static string Text(object x){if(x==null)return ""; if(x is string)return Safe((string)x);return Safe(J.Serialize(Clean(x,0)));}
  internal static string Pretty(object x){if(x==null || x is string)return Text(x);var d=x as Dictionary<string,object>;if(d==null)return Text(x);return string.Join("\n",d.Where(k=>k.Key!="raw_content" && k.Key!="encrypted_content").Select(k=>Safe(k.Key)+": "+(SensitiveKey.IsMatch(k.Key)?"[已遮蔽]":Text(k.Value))));}
  internal static string Content(object x){var a=A(x).ToArray();return a.Length>0?string.Join("\n",a.Select(v=>V(v,"text")!=null?Text(V(v,"text")):V(v,"content")!=null?Content(V(v,"content")):Text(v))):Text(x);}
  internal static DateTime At(object x){DateTimeOffset dt;long n=N(x);if(n>0){try{return new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddMilliseconds(n>100000000000?n:n*1000.0);}catch(ArgumentOutOfRangeException){}}return DateTimeOffset.TryParse(S(x),CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out dt)?dt.UtcDateTime:DateTime.MinValue;}
  internal static string Plan(object plan){var steps=A(plan).ToArray();if(steps.Length==0)return Pretty(plan);return string.Join("\n",steps.Select(x=>{var label=S(First(x,"step","text","description"));var state=S(x,"status");return label.Length==0?Pretty(x):(state=="completed"?"✓  ":state=="in_progress"?"›  ":"○  ")+Safe(label);}));}
  internal static string Short(string s,int n){s=(s??"").Replace('\r',' ').Replace('\n',' ');return s.Length<=n?s:s.Substring(0,n)+"…";}
  internal static string Utc(DateTime d){return d==DateTime.MinValue?"":d.ToString("o");}
 }
 sealed class Entry {
  public DateTime At; public string Body,Source,FilePath,Command;public long Start;public int Length; public string Summary=>CleanSummary(Body); static string CleanSummary(string b){var s=(b??"").TrimStart();int nl=s.IndexOf('\n');return Data.Short(nl<0?s:s.Substring(0,nl),170);} public string Kind {get;set;} public string Title {get;set;} public int Size {get{return Body.Length+Title.Length;}}
  public string Clock {get{return At==DateTime.MinValue?"—":At.ToLocalTime().ToString("HH:mm:ss.fff");}}
  public string Preview {get{return Data.Short(Body,340);}}
  public string Label{get{return Kind=="DELETE"?"WRITE":Kind;}}
  public override string ToString(){return Clock+" ["+Label+"] "+Title;}
 }
 sealed class Session {
  public string Id,Path,Title,Cwd,Model,Origin,Parent;public DateTime Seen;public bool Archived;public long Size;
  public string StateText=>Status??""; public string Name{get{return string.IsNullOrWhiteSpace(Title)?Id:Data.Short(Title,88);}}
  public string Status; public string Group=>Status=="运行中"?"运行中":Archived||DateTime.UtcNow-Seen>TimeSpan.FromDays(3)?"历史":"最近";public string Hint{get{return (Archived?"归档":Parent!=null?"子代理":string.IsNullOrEmpty(Origin)?"Codex":Origin)+"  ·  "+Seen.ToLocalTime().ToString("MM-dd HH:mm");}}
 }
 sealed class Decoder {
  internal string Cwd="",Model="",Origin="",Task="",Plan="",Root="",Current="",Title="";
  internal DateTime Started,Ended,Last; internal long Input,Output,Cache,CacheWrite,Total; internal bool KnownTokens;
  internal string ActiveCommand=""; internal string Phase="未知",CurrentId=""; internal readonly Dictionary<string,string> Agents=new Dictionary<string,string>();
  internal readonly Queue<Entry> Files=new Queue<Entry>();
  sealed class Call {internal string Name,Kind;}
  readonly Dictionary<string,Call> calls=new Dictionary<string,Call>();
  readonly Queue<string> order=new Queue<string>();
  static readonly Regex Git=new Regex(@"(?i)(?:^|[\s;&|])git(?:\.exe)?\s+[^\r\n]+");
  static readonly Regex FileOp=new Regex(@"(?i)(?:^|[\s;|&])(?<op>Get-Content|Get-Item|cat|type|rg|Select-String|Get-ChildItem|Remove-Item|del|rm|New-Item|Set-Content|Add-Content|Out-File|Copy-Item|Move-Item)\b");
  static readonly Regex Test=new Regex(@"(?i)\b(?:pytest|npm test|dotnet test|cargo test|unittest|Invoke-Pester|ctest|--self-test|\w+\.Tests\.exe)\b");
  static readonly Regex Build=new Regex(@"(?i)\b(?:dotnet build|npm run build|cargo build|msbuild|csc(?:\.exe)?|cmake --build|javac|tsc)\b");
  static readonly Regex Fail=new Regex(@"(?im)(?:exited with code|exit code|exit status)\s*[:=]?\s*[1-9]\d*|^\s*(?:error|exception|traceback|fatal):|tool execution (?:failed|error)");
  static string Kind(string cmd){if(Git.IsMatch(cmd))return "EXEC"; if(Test.IsMatch(cmd))return "TEST"; if(Build.IsMatch(cmd))return "BUILD";var m=FileOp.Match(cmd);if(!m.Success)return "EXEC";var op=m.Groups["op"].Value.ToLowerInvariant();return "get-content get-item cat type rg select-string get-childitem".Split(' ').Contains(op)?"READ":"WRITE";}
  internal Entry Make(DateTime t,string kind,string title,string body,string source="JSONL"){return new Entry{At=t,Kind=kind,Title=Data.Safe(title),Body=Data.Safe(body),Source=source};}
  void AddFile(Entry e){Files.Enqueue(e);while(Files.Count>30)Files.Dequeue();}
  void Tokens(object v){if(!Data.D(v).ContainsKey("input_tokens"))return;KnownTokens=true;Input=Data.N(Data.V(v,"input_tokens"));Output=Data.N(Data.V(v,"output_tokens"));Cache=Data.N(Data.V(v,"cached_input_tokens"));CacheWrite=Data.N(Data.V(v,"cache_write_input_tokens"));Total=Data.N(Data.V(v,"total_tokens"));}
  string CallKind(string name){return name.StartsWith("mcp__",StringComparison.OrdinalIgnoreCase)?"MCP":name.IndexOf("apply_patch",StringComparison.OrdinalIgnoreCase)>=0?"PATCH":name.IndexOf("image",StringComparison.OrdinalIgnoreCase)>=0?"READ":"INFO";}
  static string Cmd(object value){var a=Data.A(value).Select(Data.Text).ToArray();if(a.Length==0)return Data.Text(value);return "argv: "+Data.Text(a)+"\n\n"+string.Join(" ",a);}
  static string OutputText(object value){var a=Data.A(value).ToArray();if(a.Length==0){var d=Data.D(value);return d.ContainsKey("content")?Data.Content(Data.V(value,"content"))+"\n"+Data.Pretty(d.Where(x=>x.Key!="content").ToDictionary(x=>x.Key,x=>x.Value)):Data.Pretty(value);}return string.Join("\n\n",a.Select(x=>{var type=Data.S(x,"type");return type=="text"?Data.Text(Data.V(x,"text")):(Data.Media(type)??Data.Pretty(x));}));}
  internal IEnumerable<Entry> Decode(object root){
   var rows=new List<Entry>(); string outer=Data.S(root,"type");object p=Data.V(root,"payload");string k=Data.S(p,"type");DateTime t=Data.At(Data.V(root,"timestamp"));if(t>Last)Last=t;
   Action<string,string,string> emit=(a,b,c)=>rows.Add(Make(t,a,b,c));
   switch(outer){
    case "session_meta":Cwd=Data.Text(Data.V(p,"cwd")); Origin=Data.Text(Data.First(p,"originator","source"));Root=Data.S(p,"id");return rows;
    case "turn_context":var model=Data.Text(Data.V(p,"model"));var cwd=Data.Text(Data.V(p,"cwd"));if(model!="")Model=model;if(cwd!="")Cwd=cwd;return rows;
    case "token_usage_record":Tokens(Data.V(p,"thread_token_usage"));return rows;
    case "compacted":emit("SYSTEM","上下文压缩","Codex 已记录上下文压缩事件。");return rows;
   }
   if(outer=="event_msg")switch(k){
    case "token_count":Tokens(Data.V(Data.V(p,"info"),"total_token_usage"));break;
    case "task_started":case "turn_started":Started=Data.At(Data.V(p,"started_at"));if(Started==DateTime.MinValue)Started=t;Ended=DateTime.MinValue;Phase="运行中";ActiveCommand="";Current="任务已开始";CurrentId="";emit("SYSTEM","任务开始",Data.Text(Data.V(p,"turn_id")));break;
    case "task_complete":case "turn_completed":case "turn_aborted":case "turn_failed":
     Ended=Data.At(Data.V(p,"completed_at"));if(Ended==DateTime.MinValue)Ended=t;long dur=Data.N(Data.V(p,"duration_ms"));if(dur>0 && Ended!=DateTime.MinValue)Started=Ended.AddMilliseconds(-dur);
     var err=Data.Text(Data.First(p,"error","reason"));Phase=k=="turn_aborted"?"已中止":k=="turn_failed"||err!=""?"任务失败":"已结束";Current=Phase;CurrentId="";ActiveCommand="";
     emit(Phase=="已结束"?"SUCCESS":Phase=="已中止"?"WARNING":"ERROR",Phase,(dur>0?"耗时 "+TimeSpan.FromMilliseconds(dur).ToString(@"hh\:mm\:ss")+"\n":"")+err);break;
    case "error":case "stream_error":case "warning":case "retry":case "task_error":var eventText=Data.Text(Data.First(p,"message","error","reason"));emit(k=="warning"||k=="retry"||k=="stream_error"?"WARNING":"ERROR",k,eventText);break;
    case "user_message":var user=Data.Content(Data.First(p,"message","content"));if(user!=""){Task=user;emit("INFO","用户任务",user);}break;
    case "agent_message":emit("INFO","Codex 消息",Data.Content(Data.First(p,"message","content")));break;
    case "agent_reasoning":case "reasoning_summary":var summary=Data.Content(Data.First(p,"summary","text"));if(summary!="")emit("INFO","已记录的推理摘要",summary);break;
    case "plan_update":case "plan_delta":case "turn_plan_updated":Plan=Data.Plan(Data.First(p,"plan","explanation","delta","text"));if(Plan!="")emit("INFO","任务计划",Plan);break;
    case "item_started":case "item_completed":Item(t, Data.V(p,"item"),k=="item_started",rows);break;
    case "exec_command_begin":case "exec_command_end":var copy=new Dictionary<string,object>(Data.D(p));copy["type"]="CommandExecution";Item(t,copy,k.EndsWith("begin"),rows);break;
    case "patch_apply_begin":case "patch_apply_end":var patch=new Dictionary<string,object>(Data.D(p));patch["type"]="FileChange";Item(t,patch,k.EndsWith("begin"),rows);break;
    case "mcp_tool_call_begin":case "mcp_tool_call_end":var mcp=new Dictionary<string,object>(Data.D(p));mcp["type"]="McpToolCall";Item(t,mcp,k.EndsWith("begin"),rows);break;
   }
   if(outer!="response_item")return rows;
   var id=Data.S(p,"call_id");
   if(k=="function_call"||k=="custom_tool_call"||k=="local_shell_call"){
    string name=Data.Text(Data.V(p,"name")), ns=Data.Text(Data.V(p,"namespace"));if(name=="")name=k;
    if(ns!=""&&!name.StartsWith(ns))name=ns+"."+name;
    object a=Data.First(p,"arguments","input","action"); if(a is string){object parsed=Data.Parse((string)a);if(parsed!=null)a=parsed;}
    var commandValue=Data.First(a,"cmd","command");string cmd=commandValue is string?(string)commandValue:commandValue==null?"":Cmd(commandValue); string kind=cmd!=""?Kind(cmd):CallKind(name);
    if(name.EndsWith("write_stdin"))kind="EXEC";bool plan=name.EndsWith("update_plan");if(plan)Plan=Data.Plan(Data.V(a,"plan")??a);
    string body=cmd!=""?Data.Safe(cmd)+"\n\n参数\n"+Data.Pretty(Data.D(a).Where(x=>x.Key!="cmd"&&x.Key!="command").ToDictionary(x=>x.Key,x=>x.Value)):Data.Pretty(a);
    var title=plan?"任务计划":Git.IsMatch(cmd)?"Git · "+name:kind=="READ"||kind=="WRITE"?name+" · 命令分类":name;
    if(id!=""){if(!calls.ContainsKey(id))order.Enqueue(id);calls[id]=new Call{Name=title,Kind=kind};while(order.Count>2000)calls.Remove(order.Dequeue());}
    Current=title;CurrentId=id;ActiveCommand=Data.Safe(cmd);var e=Make(t,kind,title,body);e.Command=cmd!=""?Data.Safe(cmd):null;rows.Add(e);if(kind=="READ"||kind=="WRITE"||kind=="PATCH")AddFile(e);
   } else if(k=="function_call_output"||k=="custom_tool_call_output"||k=="local_shell_call_output"){
    Call c;calls.TryGetValue(id,out c);var o=OutputText(Data.First(p,"output","result"));bool bad=Fail.IsMatch(o.Substring(0,Math.Min(o.Length,4000)))||o.StartsWith("Wall time:")&&Fail.IsMatch(o.Substring(0,Math.Min(o.Length,1200)));emit(bad?"ERROR":c!=null?c.Kind:"INFO",(c!=null?c.Name:"工具")+" · 返回",o);if(CurrentId==id){ActiveCommand="";Current=bad?"工具返回错误":"等待下一条记录";CurrentId="";}
   } else if(k=="reasoning") {var s=Data.Content(Data.V(p,"summary"));if(s!="")emit("INFO","已记录的推理摘要",s);}
   else if(k=="message"&&Data.S(p,"role")=="user" && !Data.D(p).ContainsKey("internal_chat_message_metadata_passthrough")){
    var msg=Data.Content(Data.V(p,"content"));if(msg!=""&&!msg.StartsWith("<environment_context>")&&!msg.StartsWith("<permissions")&&!msg.StartsWith("<user_instructions>")&&!msg.StartsWith("# AGENTS.md")&&!msg.StartsWith("<collaboration_mode>")&&!msg.StartsWith("<app-context>")){Task=msg;emit("INFO","用户任务",msg);}
   } else if(k=="web_search_call"){emit("INFO","网页查询 · 已记录",Data.Pretty(Data.V(p,"action")));}
   return rows;
  }
  void Item(DateTime t,object i,bool start,List<Entry> rows){
   var type=Data.S(i,"type").Replace("_","").ToLowerInvariant();var status=Data.Text(Data.V(i,"status"));var flag=start?"开始":"完成";Entry e=null;bool files=false;
   switch(type){
    case "commandexecution":
     var parsed=Data.A(Data.V(i,"parsed_cmd")).ToArray();var cmd=Cmd(Data.First(i,"command","cmd"));var kind=Kind(cmd); var exit=Data.V(i,"exit_code");bool fail=(exit!=null&&Data.N(exit)!=0)||status=="failed"||status=="declined";if(fail)kind="ERROR";
     string body=cmd+"\n\n工作目录: "+Data.Text(Data.V(i,"cwd"))+"\n状态: "+status+(exit!=null?"  ·  退出码: "+Data.S(exit):"");var d=Data.V(i,"duration");if(d!=null)body+="\n耗时: "+(Data.D(d).Count>0?(Data.N(Data.V(d,"secs"))+Data.N(Data.V(d,"nanos"))/1000000000.0).ToString("0.000",CultureInfo.InvariantCulture)+" 秒":Data.Text(d));
     foreach(var pair in new[]{"stdout","stderr","aggregated_output","output"}){var v=Data.V(i,pair);if(v!=null&&Data.S(v)!="")body+="\n\n"+(pair=="aggregated_output"?"合并输出（记录未分流）":pair)+"\n"+OutputText(v);}
     if(parsed.Length>0)body+="\n\n已解析操作\n"+string.Join("\n",parsed.Select(Data.Pretty));
     e=Make(t,kind,(Git.IsMatch(cmd)?"Git 命令":"命令执行")+" · "+flag,body);var argv=Data.A(Data.First(i,"command","cmd")).Select(Data.Text).ToArray();e.Command=argv.Length>=3&&(argv[argv.Length-2].Equals("-Command",StringComparison.OrdinalIgnoreCase)||argv[argv.Length-2]=="-c")?argv.Last():argv.Length>0?string.Join(" ",argv):cmd;files=kind=="READ"||kind=="WRITE";break;
    case "filechange":case "patchapply":
     var ch=Data.V(i,"changes"); var keyed=Data.D(ch);string text=keyed.Count>0?string.Join("\n\n",keyed.Select(x=>Data.Safe(x.Key)+"\n"+Data.Pretty(x.Value))):string.Join("\n\n",Data.A(ch).Select(Data.Pretty));if(text=="")text=Data.Pretty(ch);
     var std=Data.Text(Data.V(i,"stdout"));var stderr=Data.Text(Data.V(i,"stderr"));e=Make(t,status=="failed"?"ERROR":"PATCH","文件变更 · "+flag,status+"\n"+text+(std!=""?"\n\nstdout\n"+std:"")+(stderr!=""?"\n\nstderr\n"+stderr:""));files=true;break;
    case "mcptoolcall":var inv=Data.V(i,"invocation");e=Make(t,status=="failed"||Data.V(Data.V(i,"result"),"Err")!=null?"ERROR":"MCP","MCP · "+Data.Text(Data.First(i,"server")??Data.V(inv,"server"))+" / "+Data.Text(Data.First(i,"tool")??Data.V(inv,"tool"))+" · "+flag,"参数\n"+Data.Pretty(Data.First(i,"arguments")??Data.V(inv,"arguments"))+"\n\n结果\n"+OutputText(Data.V(i,"result")));break;
    case "subagentactivity":case "collabagenttoolcall":
     foreach(var pair in Data.D(Data.V(i,"agents_states"))) if(Agents.Count<500||Agents.ContainsKey(pair.Key)) Agents[Data.Safe(pair.Key)]=Data.Pretty(pair.Value);
     var agent=Data.Text(Data.V(i,"agent_thread_id"));if(agent!=""&&(Agents.Count<500||Agents.ContainsKey(agent)))Agents[agent]=Data.Text(Data.First(i,"kind","status"));
     e=Make(t,"INFO","子代理 · "+Data.Text(Data.First(i,"tool","kind")),Data.Pretty(i));break;
    case "imageview":e=Make(t,"READ","查看图片",Data.Text(Data.V(i,"path")));files=true;break;
    case "reasoning":var summary=Data.Content(Data.V(i,"summary_text"));if(summary!="")e=Make(t,"INFO","已记录的推理摘要",summary);break;
    case "agentmessage":var msg=Data.Content(Data.V(i,"content"));if(msg!="")e=Make(t,"INFO","Codex 消息",msg);break;
    case "usermessage":var user=Data.Content(Data.V(i,"content"));if(user!=""){Task=user;e=Make(t,"INFO","用户任务",Task);}break;
    case "plan":Plan=Data.Content(Data.First(i,"text","plan","content"));if(Plan!="")e=Make(t,"INFO","任务计划",Plan);break;
   }
   if(e!=null){rows.Add(e);if(files)AddFile(e);if(start)Current=e.Title;}
  }
 }
}





