using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Miu;

sealed partial class Books
{
    // Unsent text is local to this Windows user. Portable snapshots drop these keys.
    internal void SaveDraft(string sid,string text)
    {
        string key=Db.Q("draft:"+sid);
        if(string.IsNullOrEmpty(text)){Read("delete from miu_chat_view where key="+key);return;}
        var data=ProtectedData.Protect(Encoding.UTF8.GetBytes(text),Encoding.UTF8.GetBytes(sid),DataProtectionScope.CurrentUser);
        Read($"insert or replace into miu_chat_view(key,value) values({key},{Db.Q(Convert.ToBase64String(data))})");
    }
    internal string LoadDraft(string sid)
    {
        var val=Read("select value from miu_chat_view where key="+Db.Q("draft:"+sid)).FirstOrDefault()?[0];
        if(string.IsNullOrEmpty(val)||val.Length>300000)return "";
        try{return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(val),Encoding.UTF8.GetBytes(sid),DataProtectionScope.CurrentUser));}
        catch(Exception ex) when(ex is CryptographicException or FormatException){return "";}
    }

    internal const string MarkerJoin="m.sid||':'||m.role||':'||m.at";
    internal bool Starred(string sid,string role,string at)=>
        Read("select 1 from miu_chat_view where key="+Db.Q("star:"+sid+":"+role+":"+at)).Count>0;
    internal void Star(string sid,string role,string at,bool on)
    {
        var key=Db.Q("star:"+sid+":"+role+":"+at);
        Read(on?$"insert or ignore into miu_chat_view(key,value) select {key},'1' where exists(select 1 from msgs where sid={Db.Q(sid)} and role={Db.Q(role)} and at={Db.Q(at)})":
            "delete from miu_chat_view where key="+key);
    }
    internal record Match(long Id,string Sid,string At,string Role,string Body,string Title,bool Starred);
    internal List<Match> FindMessages(string query,bool favorites,int offset)
    {
        string term=Db.Q(query.Trim());
        return Read($@"select m.id,m.sid,m.at,m.role,m.body,coalesce(t.value,
            (select substr(first.body,1,48) from msgs first where first.sid=m.sid and first.role='user' order by id limit 1),''),
            a.key is not null from msgs m
            left join miu_chat_view t on t.key='title:'||m.sid
            left join miu_chat_view a on a.key='star:'||{MarkerJoin}
            where {(favorites?"a.key is not null and ":"")}instr(lower(m.body),lower({term}))>0
            order by m.id desc limit 41 offset {Math.Max(0,offset)}")
            .Select(r=>new Match(long.Parse(r[0]),r[1],r[2],r[3],r[4],r[5],r[6]=="1")).ToList();
    }

    internal void SaveInterrupted(string text)
    {
        string at=DateTimeOffset.Now.ToString("o");
        using var lease=s.HoldStorage();using var db=new Db(Chat);
        db.Query("begin immediate");
        try{
            db.Query($"insert into msgs(sid,role,body,at) values({Db.Q(Session)},'assistant',{Db.Q(U.Safe(text))},{Db.Q(at)})");
            RecordLook(db,"assistant",at,text);
            db.Query($"insert into miu_chat_view(key,value) values({Db.Q("cut:"+Session+":assistant:"+at)},'1')");
            db.Query("commit");
        }catch{db.Query("rollback");throw;}
        AnnounceMessage();
    }
    internal bool Incomplete(string sid,string at)=>Read("select 1 from miu_chat_view where key="+Db.Q("cut:"+sid+":assistant:"+at)).Count>0;
}
