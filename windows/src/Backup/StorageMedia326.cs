using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
namespace Miu;

static class StorageMedia326
{
    internal const string Relocate="needs_relocation";
    static readonly (string Name,string Columns,string Definition)[] Tables={
        ("miu_media326","id,sid,kind,num,label,path,sha,size,copied,state,role,summary","id TEXT PRIMARY KEY,sid TEXT,kind TEXT,num INTEGER,label TEXT,path TEXT,sha TEXT,size INTEGER,copied INTEGER,state TEXT,role TEXT,summary TEXT,UNIQUE(sid,kind,num)"),
        ("miu_chunks326","id,asset,source,text","id TEXT PRIMARY KEY,asset TEXT,source TEXT,text TEXT"),
        ("miu_prompts326","id,sid,title,body,at,previous","id TEXT PRIMARY KEY,sid TEXT,title TEXT,body TEXT,at TEXT,previous TEXT"),
        ("miu_message_media326","id,sid,asset","id TEXT PRIMARY KEY,sid TEXT,asset TEXT"),
        ("miu_analysis326","id,sid,asset,body,at","id TEXT PRIMARY KEY,sid TEXT,asset TEXT,body TEXT,at TEXT")};
    internal static void Ensure(Db d){foreach(var t in Tables)d.Query($"create table if not exists {t.Name}({t.Definition})");}
    static bool Exists(Db d,string name,string schema="main")=>d.Query($"select 1 from {schema}.sqlite_master where type='table' and name={Db.Q(name)}").Count>0;
    internal static void Check(Db d){foreach(var t in Tables)if(Exists(d,t.Name)){
        var info=d.Query("pragma table_info("+t.Name+")");if(!info.Select(x=>x[1]).SequenceEqual(t.Columns.Split(','))||info[0][5]!="1")throw new IOException("多模态表不兼容："+t.Name);d.Query("select "+t.Columns+" from "+t.Name+" limit 1");}}
    internal static bool HashName(string s)=>s!=null&&s.Length==64&&s.All(Uri.IsHexDigit);
    internal static void FilterSession(Db d,string sid){var q=Db.Q(sid);foreach(var t in new[]{"miu_chunks326","miu_message_media326","miu_analysis326","miu_prompts326","miu_media326"})if(Exists(d,t)){
        if(t=="miu_chunks326")d.Query(Exists(d,"miu_media326")?$"delete from {t} where not exists(select 1 from miu_media326 m where m.id={t}.asset and m.sid={q})":"delete from "+t);
        else d.Query($"delete from {t} where sid is not {q}");}
        if(Exists(d,"miu_prompts326")&&d.Query("select 1 from miu_prompts326 p where coalesce(previous,'')<>'' and not exists(select 1 from miu_prompts326 a where a.id=p.previous) limit 1").Count!=0)throw new IOException("该提示词版本引用其他会话，请备份全部聊天以保留关联");
        if(Exists(d,"miu_chat_view"))d.Query($"delete from miu_chat_view where key not in ('title:'||{q},'pin:'||{q}) and not(key='active' and value={q}) and not exists(select 1 from msgs m where m.sid={q} and key in ('star:'||{Books.MarkerJoin},'cut:'||{Books.MarkerJoin},'look:'||{Books.MarkerJoin}))");
        if(Exists(d,"miu_inspector_num326"))d.Query("delete from miu_inspector_num326 where sid is not "+q);
        d.Query("delete from msgs where sid is not "+q);d.Query("delete from budget");}
    internal static void Portable(Db d){if(Exists(d,"miu_chat_view"))d.Query("delete from miu_chat_view where substr(key,1,6)='draft:'");if(Exists(d,"miu_media326"))d.Query("update miu_media326 set path='',copied=0,state='"+Relocate+"'");
        if(Exists(d,"miu_chunks326"))foreach(var r in d.Query("select id,source from miu_chunks326 where source is not null and source<>''")){
            if(r[1].Contains('/')||r[1].Contains('\\')||r[1].Contains(':'))d.Query("update miu_chunks326 set source='' where id="+Db.Q(r[0]));}}
    // Only consume app-owned copies; never follow an arbitrary absolute path from a database or archive.
    internal static string ObjectName(string hash,string label){if(!HashName(hash))throw new IOException("附件摘要无效");label=Path.GetFileName(label);if(StoragePaths.ForbiddenLeaf(label))throw new IOException("本机认证或权限文件不能导出");var ext=Path.GetExtension(label).ToLowerInvariant();if(ext.Length>24||ext.Any(c=>c!='.'&&!char.IsLetterOrDigit(c)))throw new IOException("附件扩展名无效");return hash.ToUpperInvariant()+ext;}
    internal static Dictionary<string,string> Originals(Db d,Store s,bool countOnly=false){
        var result=new Dictionary<string,string>(StoragePaths.Compare);
        if(!Exists(d,"miu_media326"))return result;
        var captures=Path.Combine(s.Attachments,"captures");
        foreach(var row in d.Query("select label,sha,copied,path from miu_media326 order by id")){
            bool copied=row[2]=="1";
            if(!copied&&(!Path.IsPathFullyQualified(row[3])||!StoragePaths.Compare.Equals(Path.GetDirectoryName(row[3]),captures)
                ||!Path.GetExtension(row[3]).Equals(".png",StringComparison.OrdinalIgnoreCase)))continue;
            string name=ObjectName(row[1],row[0]);
            string f=copied?Path.Combine(s.Attachments,"objects",name):Path.Combine(captures,Path.GetFileName(row[3]));
            StoragePaths.Plain(f);
            if(!File.Exists(f)){
                if(countOnly||!copied)continue;
                throw new IOException(WorkView.L("缺少已保存的附件，请重新定位或取消包含附件。","A saved attachment is missing. Relink it or exclude attachments."));
            }
            // Create verifies the actual content hash while writing the archive.
            result[name]=f;
        }
        return result;
    }
    internal static void Bind(Db d,string name,string absolute){if(!Exists(d,"miu_media326"))return;var rows=d.Query("select id,label,sha,path from miu_media326 where upper(sha)="+Db.Q(name[..64]));bool matched=false;foreach(var r in rows){if(ObjectName(r[2],r[1])!=name)continue;matched=true;if(r[3]=="")d.Query("update miu_media326 set path="+Db.Q(absolute)+",copied=1,state='已解析' where id="+Db.Q(r[0]));}if(!matched)throw new IOException("原件与附件索引不符");}
    internal static void PortableSchema(Db d,bool memory){var allowed=new HashSet<string>(memory?new[]{"mem","memory_changes"}:Tables.Select(t=>t.Name).Concat(new[]{"msgs","budget","miu_chat_view","miu_inspector_num326"}));if(!memory&&Exists(d,"miu_fts326"))foreach(var name in new[]{"miu_fts326","miu_fts326_data","miu_fts326_idx","miu_fts326_content","miu_fts326_docsize","miu_fts326_config"})allowed.Add(name);
        if(d.Query("select name from sqlite_master where type='table' and name not like 'sqlite!_%' escape '!'").Any(x=>!allowed.Contains(x[0])))throw new IOException("备份数据库含未知表；未导出或导入未声明的资料");}
    internal static void ValidateVirtual(Db d){foreach(var row in d.Query("select name,sql from sqlite_master where upper(ltrim(sql)) like 'CREATE VIRTUAL%'") )if(row[0]!="miu_fts326"||!System.Text.RegularExpressions.Regex.IsMatch(row[1],@"^create\s+virtual\s+table\s+miu_fts326\s+using\s+fts5\(\s*asset\s+unindexed,\s*source\s+unindexed,\s*body,\s*tokenize\s*=\s*'unicode61'\s*\)$",System.Text.RegularExpressions.RegexOptions.IgnoreCase))throw new IOException("不支持的虚拟表");}
    internal static void Reindex(Db d){if(Exists(d,"miu_fts326")){d.Query("delete from miu_fts326");if(Exists(d,"miu_chunks326"))d.Query("insert into miu_fts326 select asset,source,text from miu_chunks326");}}
    // Called on a private snapshot of the destination. ID collisions abort the whole candidate.
    internal static void Merge(Db d,string file,bool memory){d.Query("attach database "+Db.Q(file)+" as inc");d.Query("begin immediate");try{
        if(memory)Books.MergeMemories(d);else{
            void Reject(string sql,string what){if(d.Query("select 1 "+sql+" limit 1").Count!=0)throw new IOException("合并冲突（"+what+"），未改变现有资料");}
            Reject("from inc.msgs i join main.msgs m on i.sid=m.sid and i.at=m.at and i.role=m.role where i.body is not m.body","会话消息");
            d.Query("insert into main.msgs(sid,role,body,at) select i.sid,i.role,i.body,i.at from inc.msgs i where not exists(select 1 from main.msgs m where i.sid is m.sid and i.role is m.role and i.at is m.at and i.body is m.body)");
            if(Exists(d,"miu_chat_view","inc")&&Exists(d,"miu_chat_view"))
                d.Query($@"insert or ignore into main.miu_chat_view(key,value) select v.key,v.value from inc.miu_chat_view v
                    where exists(select 1 from inc.msgs m where v.key in ('title:'||m.sid,'pin:'||m.sid,'star:'||{Books.MarkerJoin},'cut:'||{Books.MarkerJoin},'look:'||{Books.MarkerJoin}))");
            if(Exists(d,"miu_inspector_num326","inc")){
                InspectorIndex326.LedgerTable(d);
                d.Query(@"insert into main.miu_inspector_num326(sid,kind,high) select sid,kind,high from inc.miu_inspector_num326 where high>0
                    on conflict(sid,kind) do update set high=max(high,excluded.high)");
            }
            Ensure(d);foreach(var t in Tables){if(!Exists(d,t.Name,"inc"))continue;var n=t.Name;Reject($"from inc.{n} where id is null or id=''","空 ID");
                var fields=t.Columns.Split(',').Skip(1).Where(x=>!(n=="miu_media326"&&(x=="path"||x=="copied"||x=="state"))).Select(x=>"i."+x+" is not m."+x).ToArray();
                Reject($"from inc.{n} i join main.{n} m on m.id=i.id where "+string.Join(" or ",fields),n+" ID");
                if(n=="miu_media326")Reject($"from inc.{n} i join main.{n} m on i.sid=m.sid and i.kind=m.kind and i.num=m.num where i.id<>m.id","会话附件编号");
                if(n is "miu_analysis326" or "miu_message_media326"){var assets=Exists(d,"miu_media326","inc")?d.Query("select id,sid from inc.miu_media326").ToDictionary(x=>x[0],x=>x[1]):new Dictionary<string,string>();foreach(var a in d.Query($"select sid,asset from inc.{n}"))foreach(var id in a[1].Split(',',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries))if(!assets.TryGetValue(id,out var sid)||sid!=a[0])throw new IOException("合并冲突（分析的附件引用）");}
                if(n=="miu_chunks326") {string pred="i.asset is not null and i.asset<>''";
                    if(Exists(d,"miu_media326","inc"))pred+=" and not exists(select 1 from inc.miu_media326 a where a.id=i.asset"+(n=="miu_analysis326"?" and a.sid=i.sid":"")+")";
                    Reject($"from inc.{n} i where "+pred,"附件引用");}
                if(n=="miu_prompts326")Reject("from inc.miu_prompts326 i where coalesce(i.previous,'')<>'' and not exists(select 1 from inc.miu_prompts326 p where p.id=i.previous)","提示词版本引用");
                d.Query($"insert into main.{n}({t.Columns}) select {t.Columns} from inc.{n} i where not exists(select 1 from main.{n} m where m.id=i.id)");}}
        if(!memory)Reindex(d);d.Query("commit");}catch{d.Query("rollback");throw;}finally{d.Query("detach database inc");}}
}

