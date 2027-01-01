using System;using System.IO;using System.Linq;using System.Collections.Generic;using System.Threading;
namespace Miu;
sealed partial class Books {
 string currentSid; public event Action<string> SessionChanged; public event Action<string> MessagesChanged;
 public string Session {get=>currentSid;set{if(string.IsNullOrWhiteSpace(value)||value.Length>180)throw new ArgumentException("无效会话标识");if(value==currentSid)return;using(var lease=s.HoldStorage())using(var db=new Db(Chat)){SavePointer(db,value);}currentSid=value;LastRecall="";SessionChanged?.Invoke(value);}}
 static void SavePointer(Db db,string id){db.Query("insert or replace into miu_chat_view(key,value) values('active',"+Db.Q(id)+")");}
 internal void ReloadConversation082(){
    CancelLearning();LastRecall="";
    using(var db=new Db(Chat))RestoreConversation(db);
    SessionChanged?.Invoke(currentSid);
    MessagesChanged?.Invoke(currentSid);
 }
 void RestoreConversation(Db db){db.Query("create table if not exists miu_chat_view(key text primary key,value text not null)");var pointer=db.Query("select value from miu_chat_view where key='active'").FirstOrDefault()?[0];var last=db.Query("select sid from msgs where sid<>'' order by id desc limit 1").FirstOrDefault()?[0];bool exists=pointer is {Length:>0 and <=180}&&db.Query("select 1 from msgs where sid="+Db.Q(pointer)+" union all select 1 from miu_chat_view where key="+Db.Q("draft:"+pointer)+" limit 1").Count>0;currentSid=exists?pointer:last??(pointer is {Length:>0 and <=180}?pointer:U.Id());SavePointer(db,currentSid);}
 // Store the label and pin order alongside the active pointer, never in the transcript.
 internal void RenameConversation(string id,string title){
    title=U.Safe(title.ReplaceLineEndings(" ").Trim());
    if(title.Length is 0 or >80)throw new ArgumentException(Words.T("请输入 1 到 80 个字符。"));
    SaveChatValue(id,"title:",title);
 }
 internal void PinConversation(string id,bool pin)=>SaveChatValue(id,"pin:",pin?DateTime.UtcNow.Ticks.ToString():"0");
 void SaveChatValue(string id,string prefix,string value){
    Read($"insert or replace into miu_chat_view(key,value) select {Db.Q(prefix+id)},{Db.Q(value)} where exists(select 1 from msgs where sid={Db.Q(id)} union all select 1 from miu_chat_view where key='draft:'||{Db.Q(id)})");
 }
 internal string ConversationTitle(string id){
    var sid=Db.Q(id);
    var row=Read($"select coalesce((select value from miu_chat_view where key='title:'||{sid}),(select substr(body,1,48) from msgs where sid={sid} and role='user' order by id limit 1),'')")[0][0];
    return string.IsNullOrWhiteSpace(row)?Words.T("新对话"):row.ReplaceLineEndings(" ");
 }
 public List<string[]> History(string query){
    var term=Db.Q(query);
    string filter=string.IsNullOrWhiteSpace(query)?"":$@"where instr(lower(t.value),lower({term}))>0
        or exists(select 1 from msgs m where m.sid=h.sid and instr(lower(m.body),lower({term}))>0)";
    return Read($@"select h.sid,coalesce(t.value,(select substr(body,1,48) from msgs where sid=h.sid and role='user' order by id limit 1),''),h.at,
        coalesce(cast(p.value as integer),0) as rank
        from (select sid,max(id) as recent,max(at) as at from msgs where sid<>'' group by sid
            union all select substr(key,7),9223372036854775807,'' from miu_chat_view d
            where substr(key,1,6)='draft:' and not exists(select 1 from msgs where sid=substr(d.key,7))) h
        left join miu_chat_view t on t.key='title:'||h.sid
        left join miu_chat_view p on p.key='pin:'||h.sid
        {filter} order by rank desc,h.recent desc");
 }
 // Backups may renumber msgs.id. The conversation and original timestamp survive a merge.
 internal const string LookColumn="(select value from miu_chat_view where key='look:'||msgs.sid||':'||msgs.role||':'||msgs.at)";
 internal void RecordLook(Db db,string role,string at,string body){
    if(body==null||!body.Contains("[[sticker:miu-",StringComparison.Ordinal))return;
    try{
        string hash=s.Appearance.Remember();
        db.Query($"insert or ignore into miu_chat_view(key,value) values({Db.Q("look:"+Session+":"+role+":"+at)},{Db.Q(hash)})");
    }catch(Exception ex)when(MiuStudio.LookBook.IsInputError(ex)){
        // A missing snapshot must not lose a sent message. The player labels the fallback.
    }
 }
 internal const string MediaColumn="(select coalesce(nullif(asset,''),'removed') from miu_message_media326 a where a.id=msgs.sid||':'||msgs.at and a.sid=msgs.sid and msgs.role='user')";
 internal void AddMediaMessage(string text,string ids){
    using var lease=s.HoldStorage();using var db=new Db(Chat);
    var at=DateTimeOffset.Now.ToString("o");
    db.Query("begin immediate");
    try {
        db.Query($"insert into msgs(sid,role,body,at) values({Db.Q(Session)},'user',{Db.Q(U.Safe(text))},{Db.Q(at)})");
        RecordLook(db,"user",at,text);
        db.Query($"insert into miu_message_media326(id,sid,asset) values({Db.Q(Session+":"+at)},{Db.Q(Session)},{Db.Q(ids)})");
        db.Query("commit");
    }catch{db.Query("rollback");throw;}
    AnnounceMessage();
 }
 internal void AnnounceMessage()=>MessagesChanged?.Invoke(Session);
 internal List<string[]> TailRows(string sid,int limit=30,long below=0,long above=0)=>Read("select id,role,body,at,"+MediaColumn+","+LookColumn+" from msgs where sid="+Db.Q(sid)+(below>0?" and id<"+below:"")+(above>0?" and id>"+above:"")+" order by id "+(above>0?"asc":"desc")+" limit "+Math.Clamp(limit,1,100));
 internal string DeleteConversation(string sid){if(string.IsNullOrEmpty(sid))throw new ArgumentException();string next=currentSid;using(var lease=s.HoldStorage())using(var d=new Db(Chat)){string match=Db.Q(sid);CancelLearning();LastRecall="";
    d.Query("attach database "+Db.Q(Mem)+" as remembered");d.Query("pragma secure_delete=on");d.Query("begin immediate");try{if(d.Query("select 1 from msgs where sid="+match+" union all select 1 from miu_chat_view where key='draft:'||"+match+" limit 1").Count==0)throw new IOException("会话已不存在");DeleteEvidence(d,match);string ids="(select id from miu_media326 where sid="+match+")";if(d.Query("select 1 from sqlite_master where type='table' and name='miu_fts326'").Count>0)d.Query("delete from miu_fts326 where asset in "+ids);d.Query("delete from miu_chunks326 where asset in "+ids);d.Query($"delete from miu_chat_view where key in (select 'star:'||{MarkerJoin} from msgs m where sid={match} union all select 'cut:'||{MarkerJoin} from msgs m where sid={match} union all select 'look:'||{MarkerJoin} from msgs m where sid={match})");foreach(var t in new[]{"miu_message_media326","miu_analysis326","miu_media326","msgs"})d.Query("delete from "+t+" where sid="+match);d.Query($"delete from miu_chat_view where key in ('title:'||{match},'pin:'||{match},'draft:'||{match},'noRecall:'||{match},'noLearn:'||{match})");
    if(d.Query("select 1 from sqlite_master where type='table' and name='miu_inspector_num326'").Count>0)d.Query("delete from miu_inspector_num326 where sid="+match);
    if(currentSid==sid){next=d.Query("select sid from msgs where sid<>'' order by id desc limit 1").FirstOrDefault()?[0]??U.Id();SavePointer(d,next);}d.Query("commit");}catch{d.Query("rollback");throw;}}if(currentSid!=next){currentSid=next;SessionChanged?.Invoke(next);}return next;}
}

