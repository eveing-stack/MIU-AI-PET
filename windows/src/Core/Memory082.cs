using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Miu;

internal sealed record MemoryItem(long Id, string Body, string At, string Source, bool Pinned, bool Locked)
{
    public string SourceLabel => Source switch {
        "ai" => WorkView.L("其他 AI 导入","Imported from another AI"),
        "manual" => WorkView.L("手动添加", "Added by you"),
        "chat" => WorkView.L("来自聊天", "From a message"),
        "request" => WorkView.L("对话指令", "Chat request"),
        "nickname" => WorkView.L("称呼偏好", "Name preference"),
        _ => WorkView.L("早期记录", "Earlier record")
    };
    public string Created => DateTimeOffset.TryParse(At, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var stamp)
        ? stamp.ToLocalTime().ToString("yyyy-MM-dd  HH:mm") : WorkView.L("时间未知", "Date unknown");
}

sealed partial class Books
{
    // Keep the legacy table and IDs. Old ZIPs have exactly the first three fields.
    static readonly string[] MemoryColumns = {"id","body","at","source","pinned","locked"};
    internal static bool CheckMemory(Db db)
    {
        var columns=db.Query("pragma table_info(mem)");
        var keys=columns.Select(c=>c[1]).ToArray();
        bool old=keys.SequenceEqual(MemoryColumns.Take(3));
        if ((!old && !keys.SequenceEqual(MemoryColumns)) || columns[0][5]!="1" ||
            db.Query("select 1 from mem where body is null or typeof(body)<>'text' or length(body)>6000 or instr(body,char(0))>0 limit 1").Count>0 ||
            (!old && db.Query("select 1 from mem where coalesce(source,'') not in ('legacy','manual','chat','request','nickname','ai') or coalesce(pinned,-1) not in (0,1) or coalesce(locked,-1) not in (0,1) limit 1").Count>0))
            throw new IOException(WorkView.L("记忆数据格式不兼容。","Unsupported memory data."));
        return old;
    }

    internal static void EnsureMemory(Db db)
    {
        if (!CheckMemory(db)) return;
        db.Query("begin immediate");
        try {
            db.Query("alter table mem add column source text not null default 'legacy'");
            db.Query("alter table mem add column pinned integer not null default 0");
            db.Query("alter table mem add column locked integer not null default 0");
            db.Query("commit");
        } catch { db.Query("rollback"); throw; }
    }

    internal static void MergeMemories(Db db)
    {
        // An existing lock or pin is never lost. An explicit local source wins.
        bool old=db.Query("pragma inc.table_info(mem)").Count==3;
        string fields=old?"'legacy',0,0":"source,pinned,locked";
        db.Query("insert into main.mem(body,at,source,pinned,locked) select body,at,"+fields+@" from inc.mem where 1
            on conflict(body) do update set pinned=max(mem.pinned,excluded.pinned),
            locked=max(mem.locked,excluded.locked),source=case when mem.source='legacy' then excluded.source else mem.source end");
    }

    internal List<MemoryItem> MemoryItems(string query="",int filter=0)
    {
        string condition=filter==1?" and pinned=1":filter==2?" and locked=1":"";
        return Read("select id,body,at,source,pinned,locked from mem where instr(lower(body),lower("+Db.Q(query.Trim())+"))>0"+
            condition+" order by pinned desc,at desc,id desc",Mem)
            .Select(r=>new MemoryItem(long.Parse(r[0]),r[1],r[2],r[3],r[4]=="1",r[5]=="1")).ToList();
    }
    public List<string[]> Memories(string q="")=>MemoryItems(q).Select(m=>new[]{m.Id.ToString(),m.Body}).ToList();
    public void Remember(string text,string id=null)=>SaveMemory(text,id==null?null:long.Parse(id),"manual");

    internal static bool SensitiveMemory(string text)=>text==null || text.Contains('\0') || U.Safe(text)!=text ||
        text.Contains("[已遮蔽]") || text.Contains("[内容过于复杂，已隐藏]") ||
        Regex.IsMatch(text,@"(?i)(?:密码|密钥|口令|验证码|令牌|私钥|授权码)\s*(?:是|为|[:：=])\s*\S+|\b(?:password|api[_ -]?key|secret|access token|passcode|verification code)\s*(?:is\b|[:：=])\s*\S+",RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(150));

    // Null denotes a duplicate. A toast can undo only its own unmodified insert.
    internal long? SaveMemory(string text,long? id=null,string source="manual",string expected=null)
    {
        var body=(text??"").Trim();
        if(body.Length==0||body.Length>6000)throw new ArgumentException(WorkView.L("请输入 1 到 6000 个字符。","Enter 1 to 6,000 characters."));
        if(SensitiveMemory(body))throw new ArgumentException(WorkView.L("这句话可能包含密码或密钥，请移除敏感信息。","This may contain a password or key. Remove sensitive information first."));
        if(source is not ("manual" or "chat" or "request" or "nickname"))throw new ArgumentException(nameof(source));
        using var lease=StorageLease.Enter(s);using var db=new Db(Mem);
        var value=Db.Q(body);
        if(db.Query($"select 1 from mem where body={value} and id<>{id??-1}").Count>0)return null;
        if(id==null){
            db.Query($"insert into mem(body,at,source) values({value},{Db.Q(DateTimeOffset.UtcNow.ToString("o"))},{Db.Q(source)})");
            return long.Parse(db.Query("select last_insert_rowid()")[0][0]);
        }
        var prior=EditableMemory(db,id.Value,expected);
        db.Query($"update mem set body={value} where id={id} and locked=0");
        if(prior!=body)ForgetName(prior);
        return id;
    }

    static string EditableMemory(Db db,long id,string expected)
    {
        var r=db.Query($"select body,locked from mem where id={id}").FirstOrDefault();
        if(r==null||expected!=null&&expected!=r[0])throw new IOException(WorkView.L("该记忆已变更，请刷新后重试。","This memory changed. Refresh and retry."));
        if(r[1]!="0")throw new IOException(WorkView.L("请先解锁这条记忆。","Unlock this memory first."));
        return r[0];
    }
    internal void FlagMemory(long id,bool pin,bool on)=>Read($"update mem set {(pin?"pinned":"locked")}={(on?1:0)} where id={id}",Mem);
    internal void ForgetMemory(long id,string expected)
    {
        using var lease=StorageLease.Enter(s);using var db=new Db(Mem);
        var prior=EditableMemory(db,id,expected);
        db.Query($"delete from mem where id={id} and locked=0");
        ForgetName(prior);
    }
    internal void ForgetUnlocked()
    {
        using var lease=StorageLease.Enter(s);using var db=new Db(Mem);
        var name="以后叫我"+U.S(s.P,"user");
        bool forget=db.Query("select 1 from mem where locked=0 and body="+Db.Q(name)).Count>0;
        db.Query("delete from mem where locked=0");
        if(forget)ForgetName(name);
    }
    void ForgetName(string previous)
    {
        if(previous!="以后叫我"+U.S(s.P,"user"))return;
        s.P["user"]="你";s.P["moodNoNickname"]=true;s.Save();
    }

    public string Relevant(string q)
    {
        var chars=q.ToLowerInvariant().Where(char.IsLetterOrDigit).Distinct().Take(128).ToHashSet();
        if(chars.Count<2)return "";
        return string.Join("\n",MemoryItems().Select(m=>(item:m,score:m.Body.ToLowerInvariant().Where(chars.Contains).Distinct().Count()))
            .Where(v=>v.score>=2&&!SensitiveMemory(v.item.Body)).OrderByDescending(v=>v.item.Pinned).ThenByDescending(v=>v.score)
            .Take(3).Select(v=>Data.Short(v.item.Body,400)));
    }
}
