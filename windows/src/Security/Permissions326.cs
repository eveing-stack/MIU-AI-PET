using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Security.Cryptography;
using System.Text.Json;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;

namespace Miu;
internal enum Trust { Cancel, Once, Session, Always, Deny }
internal sealed record GrantScope(string Provider,string Base,string Model,string Kind,string Target="")
{
    public string Id => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new[]{Provider,Base,Model,Kind,Target})));
    public bool Reusable => Kind==ReviewedGroups326.GroupKind && ReviewedGroups326.ValidTarget(Target) || Kind is "memory-review" or "proactive-text" or "chat-text" or "catalog" or "probe-chat" or "probe-tools" or "probe-image" || Kind.StartsWith("local:",StringComparison.Ordinal) && Kind[6..] is "file_search" or "file_size" or "file_hash" or "file_duplicates" or "open_folder" or "launch" or "focus" or "minimize" or "maximize" or "restore" or "controls" or "system" or "disk" or "processes" or "windows" or "active_window" or "codex_status";
    public string Label => Kind switch {ReviewedGroups326.GroupKind=>"已审阅的文件节选与派生预览", "memory-review"=>WorkView.L("智能记忆 · 核对已过滤的候选偏好","Smart memory · review filtered candidates"), "proactive-text"=>"主动问候：短文案和已允许的话题标签", "chat-text"=>"聊天文本、近期对话、人设和相关记忆", "catalog"=>"读取模型目录", "probe-chat"=>"内置文本测试", "probe-tools"=>"内置工具协议测试（不执行工具）", "probe-image"=>"内置色块测试（不读取屏幕）", "audio"=>"上传本次录音", "tts"=>"发送本次朗读文本", _ when Kind.StartsWith("local:")=>(Words.English?"Local action · ":"本机操作 · ")+ToolMenu.Display(Kind[6..]), _=>"发送本次内容 · "+Kind};
    public string Display {
        get{
            string provider=Provider,target=Target;
            if(Words.English&&Kind.StartsWith("local:",StringComparison.Ordinal)){
                provider=Words.T(Provider);
                if(target=="当前 Windows 用户")target="Current Windows user";
                else if(target.Length>=3&&target[2]=='：')target=target[..2] switch{
                    "目录"=>"Folder · "+target[3..],"文件"=>"File · "+target[3..],
                    "程序"=>"App · "+target[3..],"网页"=>"Website · "+target[3..],_=>target
                };
            }
            return string.Join("\n",new[]{provider,Base,Model,Label,target}.Where(x=>!string.IsNullOrEmpty(x)));
        }
    }
}
internal sealed record GrantEntry(GrantScope Scope,Trust Mode,string Revision);
internal sealed record PermissionRequest(GrantScope Scope,string Binding,string Detail);
internal sealed class PermissionTicket
{
    internal readonly PermissionRequest Request; internal readonly string Revision; internal readonly Trust Mode; internal bool Used;
    internal PermissionTicket(PermissionRequest q,string revision,Trust mode){Request=q;Revision=revision;Mode=mode;}
}
// Per-profile, per-user, per-machine. Nothing lives in settings, portable exports, or the legacy grant file.
internal sealed partial class Permissions326
{
    static readonly ConditionalWeakTable<Store,Permissions326> stores=new();
    public static Permissions326 For(Store s)=>stores.GetValue(s,x=>new(x));
    internal sealed class State { public string Generation {get;set;}="0"; public DirectPreferences Direct {get;set;}=new(); public Dictionary<string,GrantEntry> Rows {get;set;}=new(); }
    readonly Dictionary<string,GrantEntry> session=new(); readonly string file,mutexName; readonly byte[] entropy;
    public Func<PermissionRequest,Trust> Prompt {get;set;}
    Permissions326(Store s){owner=s;var profile=Path.GetFullPath(s.Config).TrimEnd('\\').ToUpperInvariant();entropy=SHA256.HashData(Encoding.UTF8.GetBytes("MIU permission v1|"+Environment.MachineName+"|"+profile));mutexName="Local\\MIU-Grant-"+Convert.ToHexString(entropy);file=Path.Combine(s.MachineRoot,"permissions",Convert.ToHexString(entropy),"grants.dpapi");}
    T Locked<T>(Func<State,T> fn){using var m=new Mutex(false,mutexName);try{try{if(!m.WaitOne(5000))throw new IOException("本机授权库忙。");}catch(AbandonedMutexException){}try{var st=File.Exists(file)?JsonSerializer.Deserialize<State>(ProtectedData.Unprotect(File.ReadAllBytes(file),entropy,DataProtectionScope.CurrentUser)):new State();return fn(st??throw new IOException("授权库不可用。"));}finally{m.ReleaseMutex();}}catch(CryptographicException){throw new IOException("无法验证本机授权库，请恢复本机配置。");}}
    void Save(State st){Directory.CreateDirectory(Path.GetDirectoryName(file));var tmp=file+"."+U.Id()+".tmp";File.WriteAllBytes(tmp,ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(st),entropy,DataProtectionScope.CurrentUser));try{File.Move(tmp,file,true);}finally{File.Delete(tmp);}}
    static string Rev(State st,GrantScope s)=>st.Generation+":"+(st.Rows.GetValueOrDefault(s.Id)?.Revision??"0");
    Trust Current(State st,GrantScope s){var row=st.Rows.GetValueOrDefault(s.Id);if(row?.Mode==Trust.Deny)return Trust.Deny;if(row!=null&&row.Mode==Trust.Cancel&&!session.ContainsKey(s.Id))return Trust.Cancel;if(st.Direct!=null&&DirectAllowed(st.Direct,s))return Trust.Always;if(!s.Reusable)return Trust.Cancel;if(row?.Mode==Trust.Always)return Trust.Always;return session.TryGetValue(s.Id,out var g)&&g.Revision==Rev(st,s)?Trust.Session:Trust.Cancel;}
    public GrantEntry[] Entries()=>Locked(st=>st.Rows.Values.Select(x=>new GrantEntry(x.Scope,Current(st,x.Scope),Rev(st,x.Scope))).Where(x=>x.Mode!=Trust.Cancel).OrderBy(x=>x.Scope.Display).ToArray());
    void Set(State st,GrantScope s,Trust mode){if(mode is not (Trust.Cancel or Trust.Session or Trust.Always or Trust.Deny) || (!s.Reusable && mode is Trust.Session or Trust.Always))throw new InvalidOperationException("此项操作仅允许逐次确认。");st.Rows[s.Id]=new(s,mode==Trust.Session?Trust.Cancel:mode,U.Id());Save(st);session.Remove(s.Id);if(mode==Trust.Session)session[s.Id]=new(s,mode,Rev(st,s));}
    public void Change(GrantEntry entry,Trust mode)=>Locked(st=>{if(entry.Revision!=Rev(st,entry.Scope))throw new InvalidOperationException("授权已变化，请刷新。");Set(st,entry.Scope,mode);return 0;});
    public void Clear()=>Locked(st=>{st.Generation=U.Id();st.Direct=new();st.Rows.Clear();Save(st);session.Clear();return 0;});
    public PermissionTicket Authorize(PermissionRequest q,Func<PermissionRequest,Trust> prompt=null){var snap=Locked(st=>(Current(st,q.Scope),Rev(st,q.Scope)));if(snap.Item1==Trust.Deny)throw new OperationCanceledException("此操作已被本机的停用规则阻止。");if(snap.Item1 is Trust.Always or Trust.Session)return new(q,snap.Item2,snap.Item1);
        // A direct action uses one ticket, bound to the current target and revocation revision.
        var mode=(prompt??Prompt)?.Invoke(q)??Trust.Once;
        return Locked(st=>{if(Rev(st,q.Scope)!=snap.Item2)throw new OperationCanceledException("授权范围已变更，请重试。");if(mode==Trust.Cancel)throw new OperationCanceledException("未授权此次请求。");if(mode!=Trust.Once)Set(st,q.Scope,mode);if(mode==Trust.Deny)throw new OperationCanceledException("已拒绝并保存规则。");return new PermissionTicket(q,Rev(st,q.Scope),mode);});}
    // Validation and initiating the effect share the revocation lock. Never hold it across a network await or user prompt.
    public T Dispatch<T>(PermissionTicket ticket,PermissionRequest actual,Func<T> start)=>Locked(st=>{if(ticket==null||ticket.Used||ticket.Request.Scope!=actual.Scope||ticket.Request.Binding!=actual.Binding||Rev(st,actual.Scope)!=ticket.Revision||Current(st,actual.Scope)==Trust.Deny||ticket.Mode!=Trust.Once&&Current(st,actual.Scope)!=ticket.Mode)throw new OperationCanceledException("请求内容、范围或授权已变更。");ticket.Used=true;return start();});
    public static string Digest(params string[] parts)=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(parts)));
}
