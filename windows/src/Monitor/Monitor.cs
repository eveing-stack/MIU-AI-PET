using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Runtime.InteropServices;
using System.Diagnostics;
using Microsoft.Win32.SafeHandles;
using System.Text.RegularExpressions;

namespace Miu {
 sealed class Tail : IDisposable {
  const int MaxLine=16*1024*1024; readonly string path; readonly byte[] buffer=new byte[65536]; readonly UTF8Encoding utf=new UTF8Encoding(false,true); readonly MemoryStream pending=new MemoryStream(); FileStream f; ulong stamp; long nextProbe;
  public long LineAt;public int LineSize;public long Offset; public bool Reset; bool discard; public int Oversize,Malformed;
  internal Tail(string p){path=p;}
  [StructLayout(LayoutKind.Sequential)] struct FileInfoNative {public uint attrs,c0,c1,a0,a1,w0,w1,vol,sizeHi,sizeLo,links,idHi,idLo;}
  [DllImport("kernel32.dll",SetLastError=true)] static extern bool GetFileInformationByHandle(SafeFileHandle h,out FileInfoNative m);
  static ulong Id(FileStream s){FileInfoNative m;return GetFileInformationByHandle(s.SafeFileHandle,out m)?((ulong)m.idHi<<32)|m.idLo:0;}
  static FileStream Open(string p){return new FileStream(p,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete,65536,FileOptions.SequentialScan);}
  void OpenIf(){long now=Environment.TickCount&int.MaxValue;if(f==null||now>=nextProbe||nextProbe-now>10000){nextProbe=now+2000;var n=Open(path);var id=Id(n);if(f==null){f=n;stamp=id;}else if(id!=0&&id!=stamp){f.Dispose();f=n;stamp=id;Clear();}else n.Dispose();}if(f.Length<Offset)Clear();}
  void Clear(){Offset=0;discard=false;pending.SetLength(0);Reset=true;}
  internal bool Read(int budget, Action<object> line,Action reset){
   OpenIf();if(Reset){Reset=false;reset();} if(f.Length<=Offset)return false;f.Position=Offset;int got;
   while(budget>0 && (got=f.Read(buffer,0,Math.Min(buffer.Length,budget)))>0){
    Offset+=got;budget-=got;int start=0;
    while(start<got){int end=Array.IndexOf(buffer,(byte)10,start,got-start);int count=(end<0?got:end)-start;
     if(!discard&&pending.Length+count<=MaxLine)pending.Write(buffer,start,count);else if(!discard){discard=true;pending.SetLength(0);Oversize++;}
     if(end<0)break;
     if(!discard&&pending.Length!=0){try{string s=utf.GetString(pending.GetBuffer(),0,(int)pending.Length).TrimStart('\uFEFF');if(!string.IsNullOrWhiteSpace(s)){var x=Data.Parse(s);if(x!=null){LineSize=(int)pending.Length;LineAt=Offset-got+end-LineSize;line(x);}else Malformed++;}}catch(DecoderFallbackException){Malformed++;}}
     discard=false;pending.SetLength(0);if(pending.Capacity>2*1024*1024)pending.Capacity=65536;start=end+1;
    }
   }return f.Length>Offset;
  }
  public void Dispose(){if(f!=null)f.Dispose();pending.Dispose();}
 }
 sealed class Sql : IDisposable {
  IntPtr db;
  const string lib="winsqlite3.dll";
  [DllImport(lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_open_v2(byte[] path,out IntPtr db,int flags,IntPtr vfs);
  [DllImport(lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_close_v2(IntPtr db);
  [DllImport(lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_prepare_v2(IntPtr db,byte[] sql,int len,out IntPtr stmt,IntPtr tail);
  [DllImport(lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_busy_timeout(IntPtr db,int ms);
  [DllImport(lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_step(IntPtr s);
  [DllImport(lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_finalize(IntPtr s);
  [DllImport(lib,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr sqlite3_column_text(IntPtr s,int i);
  [DllImport(lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_column_bytes(IntPtr s,int i);
  [DllImport(lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_column_count(IntPtr s);
  static byte[] Utf(string s){return Encoding.UTF8.GetBytes(s+"\0");}
  internal static string Q(string s){return "'"+(s??"").Replace("'","''")+"'";}
  internal Sql(string path){if(sqlite3_open_v2(Utf(path),out db,1,IntPtr.Zero)!=0){Dispose();throw new IOException("SQLite 无法只读打开");}sqlite3_busy_timeout(db,45);try{Query("PRAGMA query_only=ON");}catch{Dispose();throw;}}
  internal List<string[]> Query(string sql){IntPtr s; var rows=new List<string[]>();if(sqlite3_prepare_v2(db,Utf(sql),-1,out s,IntPtr.Zero)!=0)throw new IOException("SQLite 查询不可用");try{int rc;int c=sqlite3_column_count(s);while((rc=sqlite3_step(s))==100){var row=new string[c];for(int i=0;i<c;i++){var p=sqlite3_column_text(s,i);int n=sqlite3_column_bytes(s,i);if(n!=0&&p!=IntPtr.Zero){var b=new byte[n];Marshal.Copy(p,b,0,n);row[i]=Encoding.UTF8.GetString(b);}else row[i]="";}rows.Add(row);}if(rc!=101)throw new IOException("SQLite 暂不可读");}finally{sqlite3_finalize(s);}return rows;}
  internal bool Supports(string table,params string[] cols){var schema=Query("PRAGMA table_info("+Q(table)+")").Select(x=>x[1]).ToArray();return cols.All(schema.Contains);}
  public void Dispose(){if(db!=IntPtr.Zero){sqlite3_close_v2(db);db=IntPtr.Zero;}}
 }
 static class Paths {
  internal static string Home(string arg){var h=arg;if(string.IsNullOrWhiteSpace(h))h=Environment.GetEnvironmentVariable("CODEX_HOME");if(string.IsNullOrWhiteSpace(h))h=Environment.GetEnvironmentVariable("CODEX_HOME",EnvironmentVariableTarget.User);if(string.IsNullOrWhiteSpace(h))h=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex");var p=Path.GetFullPath(Environment.ExpandEnvironmentVariables(h));if(!Local(p))throw new IOException("CODEX_HOME 必须是本机固定磁盘路径");return p;}
  internal static bool Local(string p){try{var root=Path.GetPathRoot(p);return root!=null&&!root.StartsWith("\\\\",StringComparison.Ordinal)&&new DriveInfo(root).DriveType==DriveType.Fixed;}catch(Exception){return false;}}
  internal static bool PlainAncestors(string p){for(var d=new DirectoryInfo(p);d!=null;d=d.Parent)if(!Plain(d.FullName))return false;return true;}
  internal static bool Plain(string p){try{return (File.GetAttributes(p)&FileAttributes.ReparsePoint)==0;}catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}}
  internal static IEnumerable<string> Files(string root,string glob){var todo=new Stack<string>();if(Directory.Exists(root)&&Plain(root))todo.Push(root);while(todo.Count>0){var d=todo.Pop();string[] f,sub;try{f=Directory.GetFiles(d,glob);sub=Directory.GetDirectories(d);}catch(IOException){continue;}catch(UnauthorizedAccessException){continue;}foreach(var p in f)if(Plain(p))yield return p;foreach(var p in sub)if(Plain(p))todo.Push(p);}}
  internal static IEnumerable<string> Dbs(string root,string kind){if(!Directory.Exists(root)||!Plain(root))return Enumerable.Empty<string>();return Directory.GetFiles(root,kind+"_*.sqlite").Where(p=>Regex.IsMatch(Path.GetFileName(p),"^"+kind+"_\\d+\\.sqlite$",RegexOptions.IgnoreCase)&&Plain(p)).OrderByDescending(p=>Data.N(Path.GetFileNameWithoutExtension(p).Split('_').Last()));}
  internal static string SessionId(string p){var m=Regex.Match(Path.GetFileName(p),@"-([a-f\d]{8}-[a-f\d]{4}-[a-f\d]{4}-[a-f\d]{4}-[a-f\d]{12})\.jsonl$",RegexOptions.IgnoreCase);return m.Success?m.Groups[1].Value:null;}
  internal static Session Meta(string p,bool archived){var fi=new FileInfo(p);return new Session{Id=SessionId(p),Path=p,Seen=fi.LastWriteTimeUtc,Size=fi.Length,Archived=archived};}
  internal static Session ReadMeta(Session s){try{using(var fs=new FileStream(s.Path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){var b=new byte[512*1024];int n=fs.Read(b,0,b.Length), e=Array.IndexOf(b,(byte)10,0,n);if(e<0)return s;var root=Data.Parse(Encoding.UTF8.GetString(b,0,e).TrimStart('\uFEFF'));if(Data.S(root,"type")!="session_meta")return s;var p=Data.V(root,"payload");s.Cwd=Data.Text(Data.V(p,"cwd"));var origin=Data.Text(Data.First(p,"originator","source"));s.Origin=Origin(origin);var parent=Data.S(p,"parent_thread_id");if(parent=="")parent=Data.S(Data.V(Data.V(Data.V(p,"source"),"subagent"),"thread_spawn"),"parent_thread_id");s.Parent=parent==""?null:Data.Safe(parent);}}catch(IOException){}catch(UnauthorizedAccessException){}return s;}
  internal static string Origin(string x){if(string.IsNullOrWhiteSpace(x))return "";if(x.IndexOf("desktop",StringComparison.OrdinalIgnoreCase)>=0||x=="vscode"||x.IndexOf("vscode",StringComparison.OrdinalIgnoreCase)>=0)return "Desktop";if(x=="cli"||x=="exec"||x.IndexOf("codex_cli",StringComparison.OrdinalIgnoreCase)>=0||x.IndexOf("tui",StringComparison.OrdinalIgnoreCase)>=0)return "CLI";return Data.Short(Data.Safe(x),40);}
 }
 sealed class Frame {
  public int Version;public Entry[] Rows,Files; public Session Pick;public string Model,Cwd,Phase,Current,ActiveCommand,Task,Plan,Db,Agents; public long I,O,C,W,T,Offset;public int Omitted;public DateTime Start,End,Last;public bool Tok,IsBackfill;public long Revision;
 }
 sealed class Monitor : IDisposable {
  readonly string home; readonly string initial;readonly AutoResetEvent wake=new AutoResetEvent(false); readonly List<FileSystemWatcher> watchers=new List<FileSystemWatcher>();readonly LinkedList<Entry> ring=new LinkedList<Entry>();readonly object gate=new object(); readonly Thread thread;
  volatile bool stop,rescan=true;string switched; bool hasSwitch; public volatile bool Follow=true;
  public volatile Frame Latest; public volatile Session[] Catalog=new Session[0]; public volatile string Notice="正在识别本机会话…"; public readonly string Home;
  readonly Dictionary<string,(long len,long time,string status)> statusCache=new();
  string StatusOf(Session s){if(s.Archived)return "已归档";if(statusCache.TryGetValue(s.Path,out var hit)&&hit.len==s.Size&&hit.time==s.Seen.Ticks)return hit.status;string status="无结束记录";try{using var f=new FileStream(s.Path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);int n=(int)Math.Min(100000,f.Length);f.Position=f.Length-n;byte[] b=new byte[n];f.ReadExactly(b);var lines=Encoding.UTF8.GetString(b).Split('\n');for(int i=lines.Length-1;i>=0;i--){var l=lines[i];if(!l.Contains("task_started")&&!l.Contains("task_complete")&&!l.Contains("turn_aborted")&&!l.Contains("turn_started")&&!l.Contains("turn_completed")&&!l.Contains("turn_failed"))continue;var x=Data.Parse(l);if(Data.S(x,"type")!="event_msg")continue;var k=Data.S(Data.V(x,"payload"),"type");if(k is "task_complete" or "turn_completed"){status="已结束";break;}if(k is "turn_aborted" or "turn_failed"){status="已中止";break;}if(k is "task_started" or "turn_started"){status=DateTime.UtcNow-s.Seen<TimeSpan.FromMinutes(4)?"运行中":"无结束记录";break;}}}catch(IOException){}catch(UnauthorizedAccessException){}statusCache[s.Path]=(s.Size,s.Seen.Ticks,status);return status;}
  Session active;Decoder dec;Tail tail;Sql log;long logId,rev;int used,omitted,version,lastBad,lastOver;DateTime nextScan,nextSql,nextLogOpen,followAfter,lastFollowSeen;readonly Dictionary<string,Session> meta=new Dictionary<string,Session>(StringComparer.OrdinalIgnoreCase);
  internal Monitor(string h,string id){home=Home=h;initial=id;thread=new Thread(Loop){IsBackground=true,Name="MIU read-only monitor"};thread.Start();}
  internal void Select(string id){lock(gate){switched=id;hasSwitch=true;}wake.Set();}
  internal void Refresh(){rescan=true;wake.Set();}
  void Watch(){foreach(var leaf in new[]{"sessions","archived_sessions"}){var path=Path.Combine(home,leaf);if(watchers.Any(watched=>watched.Path==path)||!Directory.Exists(path)||!Paths.Plain(path))continue;var w=new FileSystemWatcher(path,"rollout-*.jsonl"){IncludeSubdirectories=true,NotifyFilter=NotifyFilters.FileName|NotifyFilters.DirectoryName|NotifyFilters.LastWrite|NotifyFilters.Size};w.Changed+=(s,e)=>{wake.Set();};w.Created+=(s,e)=>Refresh();w.Renamed+=(s,e)=>Refresh();w.Deleted+=(s,e)=>Refresh();w.Error+=(s,e)=>Refresh();watchers.Add(w);w.EnableRaisingEvents=true;}}
  void Scan(DateTime n){
   Watch();var found=new Dictionary<string,Session>(StringComparer.OrdinalIgnoreCase);foreach(var leaf in new[]{"sessions","archived_sessions"})foreach(var p in Paths.Files(Path.Combine(home,leaf),"rollout-*.jsonl")){try{var s=Paths.Meta(p,leaf=="archived_sessions");if(s.Id!=null&&!found.ContainsKey(s.Id))found[s.Id]=s;}catch(IOException){}}
   var sorted=found.Values.OrderByDescending(x=>x.Seen).ToArray();int count=0;
   foreach(var s in sorted){Session m;if(!meta.TryGetValue(s.Path,out m)&&(count++<160||s.Id==initial||active!=null&&s.Id==active.Id)){m=Paths.ReadMeta(s);meta[s.Path]=m;}if(m!=null){s.Cwd=m.Cwd;s.Origin=m.Origin;s.Parent=m.Parent;}}
   var wanted=sorted.ToDictionary(x=>x.Id,StringComparer.OrdinalIgnoreCase);foreach(var file in Paths.Dbs(home,"state")){try{using(var db=new Sql(file)){if(!db.Supports("threads","id","title","source","cwd"))continue;bool model=db.Supports("threads","model"),origin=db.Supports("threads","originator"),parent=db.Supports("threads","attached_thread_parent_id");foreach(var row in db.Query("SELECT id,substr(title,1,1000),substr(source,1,250),substr(cwd,1,600),"+(model?"model":"NULL")+","+(origin?"originator":"NULL")+","+(parent?"attached_thread_parent_id":"NULL")+" FROM threads LIMIT 25000")){Session s;if(wanted.TryGetValue(row[0],out s)){s.Title=Data.Safe(row[1]);if(string.IsNullOrEmpty(s.Origin))s.Origin=Paths.Origin(row[5]==""?row[2]:row[5]);if(string.IsNullOrEmpty(s.Cwd))s.Cwd=Data.Safe(row[3]);s.Model=Data.Safe(row[4]);if(s.Parent==null&&row[6]!="")s.Parent=Data.Safe(row[6]);}}}break;}catch(IOException){}catch(DllNotFoundException){break;}}
   if(meta.Count>Math.Max(1000,sorted.Length*2)){var valid=new HashSet<string>(sorted.Select(z=>z.Path),StringComparer.OrdinalIgnoreCase);foreach(var k in meta.Keys.Where(k=>!valid.Contains(k)).ToArray())meta.Remove(k);}
   foreach(var s in sorted){s.Status=s.Archived?"已归档":StatusOf(s);if(s.Status=="运行中"&&n-s.Seen>TimeSpan.FromMinutes(4))s.Status="无结束记录";if(active!=null&&s.Id==active.Id&&dec!=null&&dec.Phase!="未知"&&(dec.Phase!="运行中"||n-s.Seen<TimeSpan.FromMinutes(4)))s.Status=dec.Phase;}Catalog=sorted;Notice=sorted.Length==0?"未找到 rollout 日志；可用 --home 指定 CODEX_HOME。":"已发现 "+sorted.Length+" 个会话 · 本地只读";
   if(active==null){var pick=sorted.FirstOrDefault(x=>x.Id==initial)??sorted.FirstOrDefault(x=>!x.Archived&&x.Parent==null)??sorted.FirstOrDefault();if(pick!=null){Change(pick);followAfter=n.AddSeconds(8);}}
   else {Session updated;if(wanted.TryGetValue(active.Id,out updated)){if(updated.Path!=active.Path)Change(updated);else active=updated;}}
  }
  void DoFollow(DateTime now){if(!Follow||active==null||now<followAfter)return;var s=Catalog.FirstOrDefault(x=>!x.Archived&&x.Parent==null&&x.Id!=active.Id);if(s==null)return;DateTime a=active.Seen;try{a=File.GetLastWriteTimeUtc(active.Path);}catch(IOException){}if(s.Seen>a.AddSeconds(2)&&s.Seen>lastFollowSeen&&now-s.Seen<TimeSpan.FromSeconds(18)){Change(s);followAfter=now.AddSeconds(12);}}
  void Add(Entry e){ring.AddLast(e);used+=e.Size;while(ring.Count>12000||used>12000000&&ring.Count>1){used-=ring.First.Value.Size;ring.RemoveFirst();omitted++;}rev++;}
  void ResetRows(){dec=new Decoder();ring.Clear();omitted=used=lastBad=lastOver=0;rev++;}
  void Change(Session s){if(tail!=null)tail.Dispose();active=s;tail=new Tail(s.Path);ResetRows();logId=0;nextSql=DateTime.MinValue;lastFollowSeen=s.Seen;version++;}
  void DbPoll(DateTime now){
   if(log==null&&now>=nextLogOpen){nextLogOpen=now.AddSeconds(20);foreach(var p in Paths.Dbs(home,"logs")){Sql candidate=null;try{candidate=new Sql(p);if(candidate.Supports("logs","id","level","ts","thread_id","target","feedback_log_body")){log=candidate;candidate=null;break;}}catch(IOException){}catch(DllNotFoundException){break;}finally{if(candidate!=null)candidate.Dispose();}}}
   if(log==null||active==null||now<nextSql)return;nextSql=now.AddSeconds(2);
   string filter="thread_id="+Sql.Q(active.Id)+" AND (upper(level) IN ('WARN','WARNING','ERROR','FATAL') OR lower(target) LIKE '%retry%' OR lower(target) LIKE '%reconnect%') AND lower(target) NOT LIKE '%auth%' AND lower(target) NOT LIKE '%credential%'";
   try{var rows=log.Query("SELECT id,ts,level,substr(target,1,300),substr(feedback_log_body,1,32768) FROM logs WHERE "+filter+(logId==0?" ORDER BY id DESC LIMIT 100":" AND id>"+logId+" ORDER BY id LIMIT 250"));if(logId==0) rows.Reverse();foreach(var x in rows){logId=Math.Max(logId, Data.N(x[0]));Add(dec.Make(Data.At(x[1]),"ERROR FATAL".Contains(x[2].ToUpperInvariant())?"ERROR":"WARNING", "SQLite · "+x[3],x[4],"SQLite"));}}
   catch(IOException){if(log!=null)log.Dispose();log=null;nextLogOpen=now.AddSeconds(8);}
  }
  void Publish(bool more){var d=dec;var rows=Latest!=null&&Latest.Revision==rev?Latest.Rows:ring.OrderBy(z=>z.At).ToArray(); Latest=new Frame{Version=version,Revision=rev,Rows=rows,Files=d.Files.Reverse().ToArray(),Pick=active,Model=d.Model!=""?d.Model:active.Model,Cwd=d.Cwd!=""?d.Cwd:active.Cwd,Phase=d.Phase,Current=d.Current,ActiveCommand=d.ActiveCommand,Task=d.Task,Plan=d.Plan,Start=d.Started,End=d.Ended,Last=d.Last,I=d.Input,O=d.Output,C=d.Cache,W=d.CacheWrite,T=d.Total,Offset=tail.Offset,Tok=d.KnownTokens,Db=log==null?"SQLite 未接入":"SQLite 只读",Agents=string.Join("\n",d.Agents.Select(x=>x.Key+"  "+x.Value)),Omitted=omitted,IsBackfill=more};}
  void Loop(){try{while(!stop){var n=DateTime.UtcNow;bool more=false;try{if(rescan||n>=nextScan){rescan=false;nextScan=n.AddSeconds(4);Scan(n);DoFollow(n);}string id=null;lock(gate){if(hasSwitch){id=switched;hasSwitch=false;}}if(id!=null){var s=Catalog.FirstOrDefault(x=>x.Id==id);if(s!=null&&(active==null||active.Id!=s.Id)){Change(s);followAfter=n.AddSeconds(10);}}
    if(tail!=null){more=tail.Read(1024*1024,x=>{foreach(var e in dec.Decode(x)){e.FilePath=active.Path;e.Start=tail.LineAt;e.Length=tail.LineSize;Add(e);}},ResetRows);if(tail.Oversize>lastOver||tail.Malformed>lastBad){lastOver=tail.Oversize;lastBad=tail.Malformed;Add(dec.Make(n,"WARNING","部分行未解析", "超限 "+lastOver+"，格式错误 "+lastBad+"；单行上限 16 MiB。"));}if(!more)DbPoll(n);if(Latest==null||Latest.Version!=version||Latest.Revision!=rev||Latest.Offset!=tail.Offset||Latest.IsBackfill!=more||Latest.Pick!=active||Latest.Db!=(log==null?"SQLite 未接入":"SQLite 只读"))Publish(more);}}
    catch(Exception ex){if(ex is OutOfMemoryException||ex is StackOverflowException)throw;Notice="读取暂缓 · "+Data.Safe(ex.GetType().Name);}
    if(!stop)wake.WaitOne(more?10:500);}}finally{foreach(var w in watchers)w.Dispose();if(tail!=null)tail.Dispose();if(log!=null)log.Dispose();}}
  public void Dispose(){stop=true;wake.Set();thread.Join(2200);}
 }
}



