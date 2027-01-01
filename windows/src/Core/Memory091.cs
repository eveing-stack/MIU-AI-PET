using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;

namespace Miu;

internal sealed record SmartChange(string Id,string Batch,string Sid,string Stamp,long Mid,string Slot,string Before,
    string Body,string At,string Kind,long Expires,bool Undone,string Current,bool Locked);
internal sealed record SmartNotice(string Batch,int Added,int Updated,bool Bubble);

sealed partial class Books
{
    // Merging backups can renumber both mem.id and msgs.id. Remap the former by body,
    // and use the same (session, role, original timestamp) as historical appearance.
    const string ChangeFields="cid,batch,sid,stamp,mid,slot,value,at,kind,expires,undone";
    internal static bool HasChanges(Db d,string schema="main")=>
        d.Query($"select 1 from {schema}.sqlite_master where type='table' and name='memory_changes'").Count!=0;
    static void CheckChanges(Db d){
        if(!HasChanges(d)){
            if(d.Query("select 1 from mem where source='learned' limit 1").Count==0)return;
        }else if(d.Query("pragma table_info(memory_changes)").Select(r=>r[1]).SequenceEqual(ChangeFields.Split(','))&&
            d.Query(@"select 1 from memory_changes where length(coalesce(cid,''))<>32 or length(coalesce(batch,''))<>32
             or length(coalesce(sid,'')) not between 1 and 180 or length(coalesce(stamp,'')) not between 1 and 50
             or typeof(mid)<>'integer' or typeof(slot)<>'text' or typeof(value)<>'text' or typeof(undone)<>'integer'
             or length(slot)>100 or length(value)>240 or instr(value,char(0))>0 or kind not in ('add','update','merge','protected')
             or typeof(expires)<>'integer' or expires<0 or expires>253402300799 or undone not in (0,1)
             or (mid<>0 and not exists(select 1 from mem where id=mid)) limit 1").Count==0&&
             d.Query(@"select 1 from mem m where source='learned' and body is not
                (select value from memory_changes c where c.mid=m.id and undone=0 and kind<>'protected' order by rowid desc limit 1) limit 1").Count==0)return;
        throw new IOException(WorkView.L("记忆变更记录不完整。","Memory history is incomplete."));
    }
    static void CreateChanges(Db d){
        d.Query(@"create table if not exists memory_changes(
            cid text primary key,batch text not null,sid text not null,stamp text not null,mid integer not null,slot text not null,
            value text not null,at text not null,kind text not null,expires integer not null,undone integer not null default 0,
            unique(sid,stamp,slot))");
        d.Query("create index if not exists memory_change_item on memory_changes(mid)");
    }
    internal static void MergeChanges(Db d){
        if(!HasChanges(d,"inc"))return;
        d.Query($@"insert or ignore into main.memory_changes({ChangeFields})
            select c.cid,c.batch,c.sid,c.stamp,coalesce(m.id,0),c.slot,c.value,c.at,c.kind,c.expires,c.undone
            from inc.memory_changes c left join inc.mem i on i.id=c.mid left join main.mem m on i.body=m.body
            where c.mid=0 or (m.source=i.source and m.at=i.at) order by c.rowid");
    }
    internal List<SmartChange> SmartChanges(long? mid=null,int offset=0,int limit=100){
        string match=mid==null?"":$"where c.mid={mid}";
        return Read($@"select c.cid,c.batch,c.sid,c.stamp,c.mid,c.slot,
            case when c.kind='protected' then m.body else (select value from memory_changes a where a.mid=c.mid and a.mid<>0
                and a.rowid<c.rowid and a.undone=0 and a.kind<>'protected' order by a.rowid desc limit 1) end,
            c.value,c.at,c.kind,c.expires,c.undone,m.body,m.locked
            from memory_changes c left join mem m on c.mid=m.id {match} order by c.rowid desc limit {limit} offset {offset}",Mem)
            .Select(r=>new SmartChange(r[0],r[1],r[2],r[3],long.Parse(r[4]),r[5],r[6],r[7],r[8],r[9],long.Parse(r[10]),r[11]=="1",r[12],r[13]=="1")).ToList();
    }
    static void Transaction(Db d,Action action){
        d.Query("begin immediate");
        try{action();d.Query("commit");}catch{d.Query("rollback");throw;}
    }
    internal (int undone,int kept) UndoSmart(string id,bool batch){
        using var lease=StorageLease.Enter(s);using var d=new Db(Mem);
        int undone=0,kept=0;
        Transaction(d,()=>{
            foreach(var row in d.Query($@"select rowid,mid,value,kind from memory_changes where {(batch?"batch":"cid")}={Db.Q(id)}
                and undone=0 and kind<>'protected' order by rowid desc")){
                long seq=long.Parse(row[0]),mid=long.Parse(row[1]);
                if(d.Query($@"select 1 from mem where id={mid} and source='learned' and locked=0 and body={Db.Q(row[2])}
                    and not exists(select 1 from memory_changes where mid={mid} and rowid>{seq} and undone=0 and kind<>'protected')").Count==0){kept++;continue;}
                var previous=d.Query($"select value,at from memory_changes where mid={mid} and rowid<{seq} and undone=0 and kind<>'protected' order by rowid desc limit 1").FirstOrDefault();
                if(previous!=null&&d.Query($"select 1 from mem where id<>{mid} and body={Db.Q(previous[0])}").Count>0){kept++;continue;}
                d.Query($"update memory_changes set undone=1 where rowid={seq}");
                if(previous==null){
                    d.Query($"delete from mem where id={mid}");
                    d.Query($"update memory_changes set mid=0 where mid={mid}");
                }else d.Query($"update mem set body={Db.Q(previous[0])},at={Db.Q(previous[1])} where id={mid}");
                undone++;
            }
        });
        // Invalidate queued reviews before a late result can reacquire the storage lease.
        if(undone>0)CancelLearning();
        return (undone,kept);
    }

    // The caller attaches the memory file to the conversation deletion transaction.
    static void DeleteEvidence(Db d,string quotedSid){
        var ids=d.Query($"select distinct mid from memory_changes where sid={quotedSid} and mid<>0");
        d.Query($"delete from memory_changes where sid={quotedSid}");
        foreach(var item in ids){
            long mid=long.Parse(item[0]);
            if(d.Query($"select 1 from mem where id={mid} and source='learned'").Count==0)continue;
            var prior=d.Query($"select value,at from memory_changes where mid={mid} and undone=0 and kind<>'protected' order by rowid desc limit 1").FirstOrDefault();
            if(prior!=null&&d.Query($"select 1 from mem where id<>{mid} and body={Db.Q(prior[0])}").Count==0)
                d.Query($"update mem set body={Db.Q(prior[0])},at={Db.Q(prior[1])} where id={mid}");
            else{
                d.Query($"delete from mem where id={mid}");
                d.Query($"delete from memory_changes where mid={mid}");
            }
        }
    }

    internal bool LearningPaused=>SessionFlag("noLearn:");
    internal bool RecallPaused=>SessionFlag("noRecall:");
    bool SessionFlag(string key)=>Read($"select 1 from miu_chat_view where key={Db.Q(key+Session)}").Count!=0;
    internal void SetSessionPrivacy(bool learning,bool pause){
        if(learning)CancelLearning();
        string key=Db.Q((learning?"noLearn:":"noRecall:")+Session);
        Read(pause?$"insert or replace into miu_chat_view(key,value) values({key},'1')":$"delete from miu_chat_view where key={key}");
        if(!learning&&pause)LastRecall="";
    }
    internal string LastRecall {get;set;}="";
    internal bool Blocked(string category)=>s.Get("smartBlocked").Split(',').Contains(category);
    internal void BlockCategory(string key,bool block){
        CancelLearning();
        var blocked=s.Get("smartBlocked").Split(',',StringSplitOptions.RemoveEmptyEntries).ToHashSet();
        if(block)blocked.Add(key);else blocked.Remove(key);
        s.S["smartBlocked"]=string.Join(",",blocked);s.Save();
    }

    internal event Action<SmartNotice> SmartNoticeReady;
    internal Func<SmartFact[],CancellationToken,Task<int[]>> ReviewFacts;
    sealed record Evidence(string Sid,string Stamp,string Text,bool Bubble,string File,string Model);
    readonly List<Evidence> pending=new();
    // A batch must not close while the next user message is still being committed.
    readonly object messageWrite=new();
    CancellationTokenSource learningToken=new();
    internal Task WhenLearned {get;private set;}=Task.CompletedTask;
    internal void CancelLearning(){
        lock(pending){
            pending.Clear();learningToken.Cancel();learningToken.Dispose();learningToken=new();
        }
    }
    internal void CommitUser091(string text,bool fromChat,bool bubble){
        lock(messageWrite){
            CancellationToken token;
            lock(pending)token=learningToken.Token;
            string sid=Session,stamp=AppendMessage("user",text);
            string note=text.StartsWith("记住：")?text[3..]:text.StartsWith("Remember:",StringComparison.OrdinalIgnoreCase)?text[9..]:null;
            if(note!=null){
                if(s.Bool("autoMemory")){
                    if(SmartFact.Unsafe(note))throw new ArgumentException(WorkView.L("请移除敏感信息后再保存。","Remove sensitive details before saving."));
                    SaveMemory(note,source:"request");
                }
                return;
            }
            if(!fromChat||!s.Bool("smartMemory")||text.Length>460||LearningPaused)return;
            lock(pending){
                if(token.IsCancellationRequested||pending.Count>=12)return;
                pending.Add(new(sid,stamp,text,bubble,Mem,s.Get("smartModelId")));
                if(pending.Count==1){
                    var prior=WhenLearned;
                    WhenLearned=Task.Run(async()=>{await prior.ConfigureAwait(false);await Learn(token);});
                }
            }
        }
    }

    async Task Learn(CancellationToken token){
        try{
            await Task.Delay(320,token);
            Evidence[] queue;
            lock(messageWrite)lock(pending){token.ThrowIfCancellationRequested();queue=pending.ToArray();pending.Clear();}
            foreach(var group in queue.GroupBy(x=>x.Sid)){
                token.ThrowIfCancellationRequested();
                var facts=group.SelectMany(x=>SmartFact.Extract(x.Text,DateTimeOffset.Parse(x.Stamp,CultureInfo.InvariantCulture))
                    .Where(f=>!Blocked(f.Category)&&!SmartFact.Unsafe(f.Body))
                    .GroupBy(f=>f.Slot).Where(g=>g.Distinct().Count()==1).Select(g=>(source:x,fact:g.First()))).Take(12).ToArray();
                if(facts.Length==0)continue;
                var source=facts[0].source;
                if(!Valid(source))continue;
                if(source.Model!=""){
                    if(ReviewFacts==null)continue;
                    using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(6500);
                    var selected=await ReviewFacts(facts.Select(x=>x.fact).ToArray(),timeout.Token).WaitAsync(timeout.Token);
                    if(selected==null||selected.Any(i=>i<0||i>=facts.Length)||selected.Distinct().Count()!=selected.Length)continue;
                    facts=facts.Where((_,i)=>selected.Contains(i)).ToArray();
                }
                using var lease=StorageLease.Enter(s);
                token.ThrowIfCancellationRequested();
                if(!Valid(source))continue;
                using var d=new Db(Mem);
                string batch=U.Id();int added=0,updated=0;
                Transaction(d,()=>{
                    foreach(var (msg,fact) in facts){
                        if(fact.Category=="name"&&(U.S(s.P,"user")!="你"||U.S(s.P,"moodNoNickname").Equals("true",StringComparison.OrdinalIgnoreCase)))continue;
                        if(Blocked(fact.Category)||!SmartFact.CanLearn(msg.Text)||SmartFact.Unsafe(fact.Body)||
                            Read($"select 1 from msgs where sid={Db.Q(msg.Sid)} and at={Db.Q(msg.Stamp)} and role='user' and body={Db.Q(msg.Text)}").Count!=1)continue;
                        string kind=ApplyFact(d,msg,fact,batch);
                        if(kind=="add")added++;if(kind=="update")updated++;
                    }
                    token.ThrowIfCancellationRequested();
                });
                if(added+updated>0&&!token.IsCancellationRequested)SmartNoticeReady?.Invoke(new(batch,added,updated,group.Last().Bubble));
            }
        }catch(Exception ex)when(ex is not OutOfMemoryException){
            // Never put submitted text, a provider response or an exception message in a diagnostic.
            if(!token.IsCancellationRequested)System.Diagnostics.Trace.WriteLine("MIU memory analysis skipped: "+ex.GetType().Name);
        }
    }
    bool Valid(Evidence m)=>s.Bool("smartMemory")&&s.Get("smartModelId")==m.Model&&StoragePaths.Same(m.File,Mem)&&
        Read($"select 1 from miu_chat_view where key={Db.Q("noLearn:"+m.Sid)}").Count==0;

    static string ApplyFact(Db d,Evidence msg,SmartFact fact,string batch){
        string sid=Db.Q(msg.Sid),stamp=Db.Q(msg.Stamp),slot=Db.Q(fact.Slot);
        if(d.Query($"select 1 from memory_changes where sid={sid} and stamp={stamp} and slot={slot}").Count>0)return "";
        string scope=Db.Q(fact.Slot.Split(':')[0]+":"+fact.Slot.Split(':')[1]);
        var candidate=d.Query($@"select m.id,m.body,m.source,m.locked from mem m join memory_changes c on c.mid=m.id
            where c.undone=0 and c.kind<>'protected' and (c.slot={slot} or ((m.locked=1 or m.source<>'learned') and c.slot={scope}))
            order by m.locked desc,m.source='learned',c.rowid desc limit 1").FirstOrDefault();
        // Pre-upgrade records have no slot. Match equivalent manual phrases conservatively.
        if(candidate==null||candidate[2]=="learned"&&candidate[3]=="0"){
            foreach(var row in d.Query("select id,body,source,locked from mem where source<>'learned' and length(body)<=460 order by locked desc,id desc")){
                if(!fact.MightMatch(row[1]))continue;
                if(SmartFact.Key(row[1])==SmartFact.Key(fact.Body)||SmartFact.Extract(row[1],DateTimeOffset.Now).Any(f=>f.Slot==fact.Slot||Db.Q(f.Slot)==scope)){
                    candidate=row;break;
                }
            }
        }
        string value=Db.Q(fact.Body),at=Db.Q(DateTimeOffset.UtcNow.ToString("o")),kind;
        long mid;
        if(candidate==null){
            if(d.Query($"select 1 from mem where body={value}").Count!=0)return "";
            d.Query($"insert into mem(body,at,source) values({value},{at},'learned')");
            mid=long.Parse(d.Query("select last_insert_rowid()")[0][0]);kind="add";
        }else{
            mid=long.Parse(candidate[0]);
            bool same=SmartFact.Key(candidate[1])==SmartFact.Key(fact.Body);
            if(candidate[2]!="learned"||candidate[3]=="1"){
                if(same)return "";
                kind="protected";
            }else{
                if(d.Query($"select 1 from mem where id<>{mid} and body={value}").Count>0)return "";
                kind=same?"merge":"update";
                d.Query($"update mem set body={value},at={at} where id={mid}");
            }
        }
        d.Query($"insert into memory_changes({ChangeFields}) values({Db.Q(U.Id())},{Db.Q(batch)},{sid},{stamp},{mid},{slot},{value},{at},{Db.Q(kind)},{fact.Expires},0)");
        return kind;
    }
}
