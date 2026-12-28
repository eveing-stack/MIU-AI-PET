using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Miu;

sealed partial class Desk
{
    internal void AttachmentInspector326()
    {
        scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        scroll.Content = new AttachmentWorkbench326(e);
        scroll.ScrollToHome();
    }
}

// The local inspector reads the complete index, independently of the model's retrieval budget.
internal static class InspectorIndex326
{
    static string Q(string x) => Db.Q(x);
    static string[] Words(string q) => Regex.Split(q.Trim(), @"\s+").Where(t => t.Length != 0).Distinct(StringComparer.OrdinalIgnoreCase).Take(16).ToArray();
    static string Match(string field,string word) => "instr(lower("+field+"),lower("+Q(word)+"))>0";
    static string Predicate(string words) => string.Join(" and ",Words(words).Select(w=>Match("(c.source || ' ' || c.text)",w)).Prepend("1"));
    internal static HashSet<string> Hits(Books b,string sid,string words) => b.Read("select distinct c.asset from miu_chunks326 c join miu_media326 m on m.id=c.asset where m.sid="+Q(sid)+" and "+Predicate(words)).Select(r=>r[0]).ToHashSet();
    internal static bool Metadata(MediaAsset326 a,string q) => Words(q).All(t=>("@"+a.Tag+" @"+a.EnglishTag+" "+a.Label+" "+a.Original+" "+a.Role+" "+a.Summary).Contains(t,StringComparison.OrdinalIgnoreCase));
    internal sealed record Slice(int Count,int Page,string Text);
    internal static Slice Read(Books b,MediaAsset326 a,string words,int page)
    {
        string filter=" from miu_chunks326 c where c.asset="+Q(a.Id)+" and "+Predicate(words);
        int count=int.Parse(b.Read("select count(*)"+filter)[0][0]);page=Math.Clamp(page,0,Math.Max(0,(count-1)/6));
        var rows=b.Read("select c.source,c.text"+filter+" order by c.rowid limit 6 offset "+page*6);
        return new(count,page,string.Join("\n\n",rows.Select(r=>"@"+SharedAttachments326.DisplayTag(a)+" · "+a.Label+"  /  "+(r[0]==""?Miu.Words.T("未记录段落位置"):SharedAttachments326.SourceLabel(r[0]))+"\n"+r[1])));
    }
    static void Tx(Engine e,Action<Db> write)
    {
        using var lease=StorageLease.Enter(e.S);using var db=new Db(e.Books.Chat);db.Query("begin immediate");
        try{write(db);db.Query("commit");}catch{db.Query("rollback");throw;}
    }
    static void Fts(Db db,string id){if(db.Query("select 1 from sqlite_master where name='miu_fts326'").Count>0)db.Query("delete from miu_fts326 where asset="+Q(id));}
    // Keep a high-water mark after a removal; an inspector import must never recycle its reference.
    const string Ledger="miu_inspector_num326";
    internal static void LedgerTable(Db db)=>db.Query("create table if not exists "+Ledger+"(sid text,kind text,high integer,primary key(sid,kind))");
    internal static void ReserveAfterImport(Engine e, MediaAsset326 a,bool added)
    {
        if(!added)return;
        Tx(e,db=>{LedgerTable(db);var n=db.Query("select high from "+Ledger+" where sid="+Q(a.Sid)+" and kind="+Q(a.Kind));if(n.Count==0)return;
            int next=Math.Max(int.Parse(n[0][0])+1,int.Parse(db.Query("select max(num) from miu_media326 where sid="+Q(a.Sid)+" and kind="+Q(a.Kind))[0][0])+1);
            if(a.Num<=int.Parse(n[0][0]))db.Query("update miu_media326 set num="+next+" where id="+Q(a.Id));else next=a.Num;
            db.Query("update "+Ledger+" set high="+next+" where sid="+Q(a.Sid)+" and kind="+Q(a.Kind));});
    }
    internal static void SaveTranscript(Engine e,MediaAsset326 a,string source,string text)
    {
        Tx(e,db=>{
            string id=Q(a.Id),src=Q(source);
            if(db.Query("select 1 from miu_media326 where id="+id+" and sid="+Q(a.Sid)).Count==0)throw new OperationCanceledException();
            string where=" where asset="+id+" and source="+src;
            db.Query("delete from miu_chunks326"+where);
            db.Query($"insert into miu_chunks326 values({Q(U.Id())},{id},{src},{Q(text)})");
            if(db.Query("select 1 from sqlite_master where name='miu_fts326'").Count>0){
                db.Query("delete from miu_fts326"+where);
                db.Query($"insert into miu_fts326 values({id},{src},{Q(text)})");
            }
        });
    }
    internal static void SaveRange(Engine e,MediaAsset326 a,LocalResult326 result)
    {
        Tx(e,db=>{
            string id=Q(a.Id),where=" where asset="+id+" and (source='时间轴' or source like '字幕 %')";
            bool fts=db.Query("select 1 from sqlite_master where name='miu_fts326'").Count>0;
            db.Query("delete from miu_chunks326"+where);
            if(fts)db.Query("delete from miu_fts326"+where);
            foreach(var part in result.Chunks){
                string source=Q(part.Source),text=Q(U.Safe(part.Text));
                db.Query($"insert into miu_chunks326 values({Q(U.Id())},{id},{source},{text})");
                if(fts)db.Query($"insert into miu_fts326 values({id},{source},{text})");
            }
            db.Query("update miu_media326 set summary="+Q(result.Summary)+" where id="+id);
        });
    }
    internal static void Remove(Engine e,MediaAsset326 a)
    {
        using var op=StorageOperation326.Enter(e.S,true);
        Tx(e,db=>{if(db.Query("select 1 from miu_media326 where id="+Q(a.Id)+" and sid="+Q(a.Sid)).Count!=1)throw new IOException("此项已不在当前索引。");
            LedgerTable(db);db.Query("insert into "+Ledger+" values("+Q(a.Sid)+","+Q(a.Kind)+","+a.Num+") on conflict(sid,kind) do update set high=max(high,excluded.high)");
            db.Query("delete from miu_chunks326 where asset="+Q(a.Id));Fts(db,a.Id);
            foreach(var row in db.Query("select id,asset from miu_analysis326 where sid="+Q(a.Sid)+" and instr(','||asset||',',"+Q(","+a.Id+",")+")>0"))db.Query("update miu_analysis326 set asset="+Q(string.Join(",",row[1].Split(',').Where(x=>x!=a.Id)))+" where id="+Q(row[0]));
            // Keep an empty slot so retry cannot silently send a different subset.
            foreach(var row in db.Query("select id,asset from miu_message_media326 where sid="+Q(a.Sid)+" and instr(','||asset||',',"+Q(","+a.Id+",")+")>0"))
                db.Query("update miu_message_media326 set asset="+Q(string.Join(",",row[1].Split(',').Select(x=>x==a.Id?"":x)))+" where id="+Q(row[0]));
            db.Query("delete from miu_media326 where id="+Q(a.Id));});
        lock(e.FramesByAsset)e.FramesByAsset.Remove(a.Id);e.Attachments.Choose(a.Id,false);
    }
    internal static string SafeThumb(Engine e,MediaAsset326 a){if(!StorageMedia326.HashName(a.Hash))return null;string f=e.Attachments.Thumb(a);StoragePaths.Plain(f);return f;}
    internal static async Task VerifyOriginal(Engine e, MediaAsset326 a,CancellationToken ct)
    {
        string path=e.Attachments.PathOf(a);if(!File.Exists(path)||!FileTools.OK(path))throw new IOException("原件不可读，请先重新定位。");StoragePaths.Plain(path);
        using var f=File.OpenRead(path);if(!StorageMedia326.HashName(a.Hash)||!Convert.ToHexString(await System.Security.Cryptography.SHA256.HashDataAsync(f,ct)).Equals(a.Hash,StringComparison.OrdinalIgnoreCase))throw new IOException("文件内容已改变，请重新定位同一原件，或将新版作为新附件添加。");
    }
    internal static async Task Retry(Engine e,MediaAsset326 a,CancellationToken ct)
    {
        using var op=e.S.HoldStorage();await VerifyOriginal(e,a,ct);var path=e.Attachments.PathOf(a);var thumb=SafeThumb(e,a);
        var result=a.Kind switch {"文档"=>await Document326.Read(path,ct),"图片"=>await Task.Run(()=>Path.GetExtension(path).ToLowerInvariant() is ".psd" or ".psb"?DesignFormat326.Extract(path,thumb,ct):Image326.Read(path,thumb,ct),ct),_=>await e.Attachments.AV326(path,a,ct)};ct.ThrowIfCancellationRequested();
        Tx(e,db=>{if(db.Query("select 1 from miu_media326 where id="+Q(a.Id)+" and sid="+Q(a.Sid)+" and sha="+Q(a.Hash)).Count!=1)throw new IOException("索引已改变。");
            // A cache rebuild never discards user-produced transcripts, OCR or cached text.
            if(a.State is "失败" or "取消" or "正在解析" || db.Query("select 1 from miu_chunks326 where asset="+Q(a.Id)+" limit 1").Count==0){
                bool fullText=db.Query("select 1 from sqlite_master where name='miu_fts326'").Count>0;
                foreach(var c in result.Chunks){string text=U.Safe(c.Text),src=U.Safe(c.Source);if(db.Query("select 1 from miu_chunks326 where asset="+Q(a.Id)+" and source="+Q(src)+" and text="+Q(text)+" limit 1").Count!=0)continue;
                    db.Query("insert into miu_chunks326 values("+string.Join(",",new[]{U.Id(),a.Id,src,text}.Select(Q))+")");if(fullText)db.Query("insert into miu_fts326 values("+string.Join(",",new[]{a.Id,src,text}.Select(Q))+")");}}
            db.Query("update miu_media326 set state="+Q(result.Limited?"有限解析":"已解析")+",summary="+Q(U.Safe(result.Summary))+" where id="+Q(a.Id));});e.Attachments.Notify();
    }
    // Only producer-owned names in this content hash's preview tree. Never recurse into unknown folders.
    internal static (int Count,long Bytes) ClearPreview(Engine e,MediaAsset326 a)
    {
        using var op=StorageOperation326.Enter(e.S,true);using var lease=StorageLease.Enter(e.S);string thumb=SafeThumb(e,a)??throw new IOException("无效的缓存引用");
        var protectedFiles=e.Books.Read("select path from miu_media326 where path<>''").Select(x=>x[0]).ToHashSet(StringComparer.OrdinalIgnoreCase);
        int n=0;long b=0;void Delete(string f){StoragePaths.Plain(f);if(!File.Exists(f)||protectedFiles.Contains(f))return;long length=new FileInfo(f).Length;File.Delete(f);n++;b+=length;}
        string av=Path.Combine(e.Attachments.Cache("av"),a.Hash);StoragePaths.Plain(av);bool custom=Engine.SavedRange(a)!=null;
        if(!custom)Delete(thumb);
        if(Directory.Exists(av)){if(!custom)foreach(var f in Directory.EnumerateFiles(av))if(Regex.IsMatch(Path.GetFileName(f),@"\A(frames\.json|frame-\d+\.(jpg|png))\z"))Delete(f);
            foreach(var d in Directory.EnumerateDirectories(av)){if(!Regex.IsMatch(Path.GetFileName(d),@"\Aav-[a-f0-9]{32}\z"))continue;StoragePaths.Plain(d);if((custom||File.Exists(Path.Combine(d,"frames.json")))&&Path.GetFileName(d)!="av-"+a.Id)continue;foreach(var f in Directory.EnumerateFiles(d))if(Regex.IsMatch(Path.GetFileName(f),@"\A(frames\.json|frame-\d+\.(jpg|png)|contact-sheet\.jpg|shot-list\.csv|timeline\.srt|audio\.wav)\z"))Delete(f);if(!Directory.EnumerateFileSystemEntries(d).Any())Directory.Delete(d);}if(!Directory.EnumerateFileSystemEntries(av).Any())Directory.Delete(av);}
        lock(e.FramesByAsset)e.FramesByAsset.Remove(a.Id);return(n,b);
    }
}

internal sealed class AttachmentWorkbench326 : StackPanel
{
    readonly Engine e; readonly Attachments326 lib;
    readonly TextBox search=new(){Tag=Words.T("搜索编号、文件名或正文"),MaxLength=180}, excerpt=new(){IsReadOnly=true,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MinHeight=98,MaxHeight=196},role=new(){MaxLength=100,Tag=Words.T("例如：构图、品牌标识、文案")};
    readonly ListBox list=new(){MinHeight=140,MaxHeight=372,BorderThickness=new Thickness(0),HorizontalContentAlignment=HorizontalAlignment.Stretch};
    readonly TextBlock counts=T("",12,"muted"),alert=T("",12,"warn"),title=T("选择素材",17,"ink",true),details=T("",12),counter=T("",12,"muted"),summary=T("",13);
    readonly TextBox path=new(){IsReadOnly=true,TextWrapping=TextWrapping.Wrap,BorderThickness=new Thickness(0),Padding=new Thickness(0),Background=Brushes.Transparent,IsReadOnlyCaretVisible=true};
    readonly Grid panes=new();readonly StackPanel shelf=new(),reader=new();readonly CheckBox failures=new(){Content=Words.T("只看待处理")}, pending=new(){Content=Words.T("加入本次待发送")};
    readonly Image image=new(){MaxHeight=144,Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Left};
    readonly DispatcherTimer debounce=new(){Interval=TimeSpan.FromMilliseconds(135)};
    Button back,next,more,reference;string savedId="",scope="";int page,version,reading;bool repaint,working,disposed;
    MediaAsset326 Current => (list.SelectedItem as ListBoxItem)?.Tag as MediaAsset326;
    const string Idle="可拖入多个文件，或按 Ctrl+V 粘贴图片。";
    static TEl Name<TEl>(TEl x,string id,string name) where TEl:FrameworkElement {AutomationProperties.SetAutomationId(x,"ai326-"+id);AutomationProperties.SetName(x,Words.T(name));return x;}
    static TextBlock T(string t,double size=13,string color="secondary",bool bold=false){var b=new TextBlock{Text=Words.T(t),FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap,TextTrimming=TextTrimming.None};b.SetResourceReference(TextBlock.ForegroundProperty,color);return b;}
    Button B(string t,string id,Action f,bool primary=false){var b=Name(new Button{Content=Words.T(t),Margin=new Thickness(0,2,5,2),Padding=new Thickness(10,5,10,5),MinHeight=30},id,t);b.SetResourceReference(Button.StyleProperty,primary?"primaryBtn":"uiButton");b.Click+=(_,_)=>Try(f);return b;}
    void Try(Action f){try{f();}catch(Exception ex){Say(U.Safe(ex.Message));}}
    async void Job(Func<Task> f){if(working){Say("请等待当前文件操作完成。");return;}working=true;try{await f();}catch(Exception ex){Say(ex is OperationCanceledException?"操作已取消。":U.Safe(ex.Message));}finally{working=false;if(!disposed)Schedule();}}
    void Say(string text){alert.Text=Words.T(text);alert.Visibility=string.IsNullOrWhiteSpace(text)?Visibility.Collapsed:Visibility.Visible;}
    static bool Needs(Engine e,MediaAsset326 a)=>a.State is "失败" or "取消" or "正在解析" || a.State==StorageMedia326.Relocate||!File.Exists(e.Attachments.PathOf(a));
    static string State(Engine e,MediaAsset326 a)=>Words.T(a.State==StorageMedia326.Relocate||!File.Exists(e.Attachments.PathOf(a))?"待重定位":a.State);
    static string Size(long n)=>n>=1048576?$"{n/1048576d:0.#} MB":n>=1024?$"{n/1024d:0.#} KB":$"{n} B";
    static string Dim(MediaAsset326 a){var m=Regex.Match(a.Summary??"",@"\b(\d{1,6})\s*[×x]\s*(\d{1,6})\b");return m.Success?$"{m.Groups[1].Value} × {m.Groups[2].Value}":a.Kind is "图片" or "视频"?Words.T("尺寸未取得"):"";}
    ImageSource Picture(MediaAsset326 a,int width){try{return SharedAttachments326.Picture(InspectorIndex326.SafeThumb(e,a),width);}catch(Exception ex)when(ex is IOException or NotSupportedException or FormatException or System.Runtime.InteropServices.COMException){return null;}}
    internal AttachmentWorkbench326(Engine engine)
    {
        e=engine;lib=e.Attachments;Name(this,"workbench","附件检查器");Margin=new Thickness(3,4,9,12);AllowDrop=true;Background=Brushes.Transparent;Focusable=true;
        var top=new DockPanel();Children.Add(top);var tools=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};DockPanel.SetDock(tools,Dock.Right);top.Children.Add(tools);
        tools.Children.Add(B("添加文件…","add",PickFiles,true));var manage=B("资料管理 ▾","manage",()=>{});manage.Click+=(_,_)=>Try(()=>Manage(manage));tools.Children.Add(manage);top.Children.Add(T("会话素材",19,"ink",true));
        Children.Add(T(Idle,12,"muted"));var query=new DockPanel{Margin=new Thickness(0,9,0,8)};Children.Add(query);Name(failures,"failures","只看待处理");failures.Margin=new Thickness(12,0,0,0);DockPanel.SetDock(failures,Dock.Right);query.Children.Add(failures);Name(search,"search","搜索编号、文件名或正文");query.Children.Add(search);Children.Add(alert);Say("");AutomationProperties.SetLiveSetting(alert,AutomationLiveSetting.Polite);
        panes.ColumnDefinitions.Add(new());panes.ColumnDefinitions.Add(new());panes.RowDefinitions.Add(new(){Height=GridLength.Auto});panes.RowDefinitions.Add(new(){Height=GridLength.Auto});Children.Add(panes);panes.Children.Add(shelf);panes.Children.Add(reader);panes.SizeChanged+=(_,_)=>ArrangePanes();
        shelf.Children.Add(counts);Name(list,"files","会话素材列表");list.SetResourceReference(Control.BackgroundProperty,"content");ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);list.Margin=new Thickness(0,5,0,0);shelf.Children.Add(list);
        reader.Children.Add(title);reader.Children.Add(details);Name(image,"preview","所选素材预览");image.Margin=new Thickness(0,8,0,6);reader.Children.Add(image);Name(path,"path","文件真实路径");path.SetResourceReference(Control.ForegroundProperty,"secondary");path.FontSize=12;reader.Children.Add(path);summary.Margin=new Thickness(0,4,0,6);reader.Children.Add(summary);
        var cmds=new WrapPanel();reader.Children.Add(cmds);Name(pending,"pending","加入本次待发送");pending.Margin=new Thickness(0,0,8,0);cmds.Children.Add(pending);reference=B("引用到聊天","reference",()=>Draft(Current,""));cmds.Children.Add(reference);more=B("文件操作 ▾","actions",()=>{if(Current is {} a)ShowMenu(more,Menu(a));});cmds.Children.Add(more);
        var use=new DockPanel{Margin=new Thickness(0,6,0,5)};var save=B("保存用途","save-role",()=>{if(Current is {} a){lib.SetRole(a,role.Text.Trim());Say("已保存参考用途。");}});DockPanel.SetDock(save,Dock.Right);use.Children.Add(save);Name(role,"role","参考用途");use.Children.Add(role);var extra=new Expander{Header=Words.T("参考用途"),Content=use};reader.Children.Add(extra);
        var heading=new DockPanel{Margin=new Thickness(0,7,0,4)};reader.Children.Add(heading);var paging=new StackPanel{Orientation=Orientation.Horizontal};DockPanel.SetDock(paging,Dock.Right);heading.Children.Add(paging);back=B("上一页","prev",()=>{page--;LoadExcerpt();});next=B("下一页","next",()=>{page++;LoadExcerpt();});paging.Children.Add(back);paging.Children.Add(next);heading.Children.Add(counter);Name(excerpt,"excerpt","本机提取文字与来源");reader.Children.Add(excerpt);
        search.TextChanged+=(_,_)=>{page=0;Schedule();};failures.Checked+=(_,_)=>Schedule();failures.Unchecked+=(_,_)=>Schedule();void TogglePending(object sender,RoutedEventArgs args){Try(()=>{if(!repaint&&Current is {} a&&lib.Pending(a.Sid).Any(x=>x.Id==a.Id)!=(pending.IsChecked==true))lib.Choose(a.Id,pending.IsChecked==true);});}pending.Checked+=TogglePending;pending.Unchecked+=TogglePending;
        list.SelectionChanged+=(_,_)=>{if(!repaint){page=0;PaintDetail();}};list.PreviewMouseRightButtonDown+=(_,k)=>{if(ItemsControl.ContainerFromElement(list,k.OriginalSource as DependencyObject) is ListBoxItem row)row.IsSelected=true;};
        debounce.Tick+=(_,_)=>{debounce.Stop();Refresh();};Loaded+=(_,_)=>{disposed=false;lib.Changed-=Schedule;lib.Changed+=Schedule;ArrangePanes();Refresh();};Unloaded+=(_,_)=>{disposed=true;version++;reading++;debounce.Stop();lib.Changed-=Schedule;};
        PreviewDragOver+=(_,k)=>{if(k.Data.GetDataPresent(DataFormats.FileDrop)){k.Effects=DragDropEffects.Copy;k.Handled=true;}};
        PreviewDrop+=(_,k)=>{if(k.Data.GetDataPresent(DataFormats.FileDrop)){k.Handled=true;Accept(k.Data);}};
        DataObject.AddPastingHandler(this,(_,k)=>{if(IsMedia(k.SourceDataObject)){k.CancelCommand();Accept(k.SourceDataObject);}});
        PreviewKeyDown+=(_,k)=>{if((k.Key==Key.V&&Keyboard.Modifiers==ModifierKeys.Control)||(k.Key==Key.Insert&&Keyboard.Modifiers==ModifierKeys.Shift))Try(()=>{var d=Clipboard.GetDataObject();if(d!=null&&IsMedia(d)){k.Handled=true;Accept(d);}});};
        ArrangePanes();
    }
    void ArrangePanes(){bool split=panes.ActualWidth>=695;panes.ColumnDefinitions[0].Width=new GridLength(split?.96:1,GridUnitType.Star);panes.ColumnDefinitions[1].Width=split?new GridLength(1.15,GridUnitType.Star):new GridLength(0);Grid.SetColumn(reader,split?1:0);Grid.SetRow(reader,split?0:1);reader.Margin=split?new Thickness(17,0,0,0):new Thickness(0,12,0,0);list.MaxHeight=split?356:182;}
    void Schedule(){if(disposed)return;version++;reading++;debounce.Stop();debounce.Start();}
    static bool TagMatches(MediaAsset326 a,string query)=>query=="@"+a.Tag||query.Equals("@"+a.EnglishTag,StringComparison.OrdinalIgnoreCase);
    async void Refresh(){int v=++version;string sid=e.Books.Session,words=search.Text.Trim();bool failed=failures.IsChecked==true;
        try{var result=await Task.Run(()=>{var all=lib.All(sid);var staged=lib.Pending(sid).Select(x=>x.Id).ToHashSet();
            bool exact=Regex.IsMatch(words,@"^@(?:图片|文档|音频|视频|(?:Image|Document|Audio|Video) )[0-9]+$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
            var hits=exact||words==""?null:InspectorIndex326.Hits(e.Books,sid,words);
            bool Matches(MediaAsset326 a)=>exact?TagMatches(a,words)
                :hits==null||hits.Contains(a.Id)||InspectorIndex326.Metadata(a,words);
            return(all.Count,rows:all.Where(a=>(!failed||Needs(e,a))&&Matches(a)).ToArray(),staged);});
            if(v!=version||disposed||sid!=e.Books.Session)return;string keep=scope==sid?(Current?.Id??savedId):"";scope=sid;repaint=true;try{list.Items.Clear();foreach(var a in result.rows){var row=Row(a,result.staged.Contains(a.Id));list.Items.Add(row);if(a.Id==keep)list.SelectedItem=row;}if(list.SelectedIndex<0&&list.Items.Count>0){list.SelectedIndex=0;page=0;}}finally{repaint=false;}
            counts.Text=Words.English?$"{result.rows.Length} / {result.Count} files   ·   {result.staged.Count} queued":$"{result.rows.Length} / {result.Count} 项素材   ·   待发送 {result.staged.Count}";if(!string.IsNullOrWhiteSpace(lib.Processing))counts.Text+="  ·  "+lib.Processing;PaintDetail(result.staged);
        }catch(Exception ex){if(v==version&&!disposed)Say(U.Safe(ex.Message));}}
    ListBoxItem Row(MediaAsset326 a,bool staged){var row=Name(new ListBoxItem{Tag=a,HorizontalContentAlignment=HorizontalAlignment.Stretch,Padding=new Thickness(4,5,4,5)},"row-"+a.Id,"@"+SharedAttachments326.DisplayTag(a)+" "+a.Label+" "+State(e,a));var grid=new DockPanel();row.Content=grid;var pic=Picture(a,82);string ext=Path.GetExtension(a.Label).TrimStart('.').ToUpperInvariant();var box=new Border{Width=54,Height=45,Margin=new Thickness(0,0,8,0),CornerRadius=new CornerRadius(4),Child=pic==null?T(ext,11,"muted",true):new Image{Source=pic,Stretch=Stretch.Uniform}};if(box.Child is TextBlock x)x.HorizontalAlignment=HorizontalAlignment.Center;box.SetResourceReference(Border.BackgroundProperty,"surface2");DockPanel.SetDock(box,Dock.Left);grid.Children.Add(box);
        var text=new StackPanel();grid.Children.Add(text);var label=T("@"+SharedAttachments326.DisplayTag(a)+"   "+a.Label,13,"ink",true);label.TextWrapping=TextWrapping.NoWrap;label.TextTrimming=TextTrimming.CharacterEllipsis;text.Children.Add(label);var meta=T(string.Join("  ·  ",new[]{State(e,a),Dim(a),Size(a.Size),staged?Words.T("待发送"):""}.Where(v=>v!="")),11,Needs(e,a)?"warn":"muted");text.Children.Add(meta);row.ToolTip=a.Original;row.ContextMenu=Menu(a);return row;}
    void PaintDetail(HashSet<string> staged=null){var a=Current;bool active=a!=null;reader.IsEnabled=active;savedId=a?.Id??"";title.Text=active?"@"+SharedAttachments326.DisplayTag(a)+"   "+a.Label:Words.T(list.Items.Count==0&&search.Text.Length>0?"没有匹配的素材":"选择素材查看来源");
        details.Text=active?string.Join("   ·   ",new[]{State(e,a),Dim(a),Size(a.Size)}.Where(x=>x!="")):"";summary.Text=SharedAttachments326.Summary(a?.Summary);path.Text=active?(a.Copied?Words.T("原始位置：")+(a.Original==""?Words.T("未记录"):a.Original)+"\n"+Words.T("本机副本：")+lib.PathOf(a):Words.T("原件：")+(a.Original==""?Words.T("待重新定位"):a.Original)):"";path.ToolTip=path.Text;role.Text=a?.Role??"";pending.IsChecked=active&&(staged?.Contains(a.Id)??lib.Pending(a.Sid).Any(x=>x.Id==a.Id));image.Source=active?Picture(a,440):null;image.Visibility=image.Source==null?Visibility.Collapsed:Visibility.Visible;LoadExcerpt();}
    async void LoadExcerpt(){int v=++reading;var a=Current;string q=search.Text.Trim();if(a==null){counter.Text=Words.T("本机正文");excerpt.Text=Words.T("拖入文件，或调整上方筛选条件。");back.IsEnabled=next.IsEnabled=false;return;}if(TagMatches(a,q))q="";try{int p=page;var s=await Task.Run(()=>InspectorIndex326.Read(e.Books,a,q,p));if(v!=reading||disposed||Current?.Id!=a.Id)return;page=s.Page;counter.Text=Words.T(q==""?"索引全文":"关键词命中")+$" · {s.Count} "+(Words.English?(s.Count==1?"section":"sections"):"段")+(s.Count>6?$"  {page+1}/{(s.Count+5)/6}":"");back.IsEnabled=page>0;next.IsEnabled=(page+1)*6<s.Count;excerpt.Text=s.Count==0?Words.T(q==""?"未提取到正文；可查看上方文件信息。":"正文没有匹配段落。文件信息仍可匹配此查询。"):s.Text;excerpt.ScrollToHome();}catch(Exception ex){if(v==reading)Say(U.Safe(ex.Message));}}
    static bool IsMedia(IDataObject d)=>ClipboardPicture.Format(d)!=null;
    void PickFiles(){var d=new OpenFileDialog{Title=Words.T("加入当前会话"),Multiselect=true,Filter=Words.T("素材文件")+"|*.*"};if(d.ShowDialog(e.Desk)==true)Job(()=>Import(d.FileNames));}
    void Accept(IDataObject data){Try(()=>{if(data.GetDataPresent(DataFormats.FileDrop)&&data.GetData(DataFormats.FileDrop) is string[] paths){Job(()=>Import(paths));return;}if(ClipboardPicture.Read(data) is {} im){Job(async()=>{using var hold=e.S.HoldStorage();var dir=Path.Combine(e.S.Attachments,"captures");StoragePaths.Plain(dir);Directory.CreateDirectory(dir);var f=Path.Combine(dir,"粘贴图片-"+U.Id()+".png");var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(im));using(var w=new FileStream(f,FileMode.CreateNew,FileAccess.Write,FileShare.None))png.Save(w);await Import(new[]{f});});}});}
    async Task Import(string[] files){string sid=e.Books.Session;if(files.Length>24)throw new IOException("单批最多 24 个文件。");var errors=new List<string>();int ok=0;foreach(var f in files){if(Directory.Exists(f)){errors.Add(Path.GetFileName(f)+WorkView.L("：请从资料管理选择文件夹内的项目。"," · Choose individual files from the folder in Manage files."));continue;}var token=e.PC.Stopper.Token;token.ThrowIfCancellationRequested();try{var old=lib.All(sid).Select(x=>x.Id).ToHashSet();var a=await lib.Import(sid,f,e.S.Bool("keepAttachmentCopy"),token);InspectorIndex326.ReserveAfterImport(e,a,!old.Contains(a.Id));ok++;}catch(Exception ex)when(ex is not OperationCanceledException){errors.Add(Path.GetFileName(f)+" · "+Words.T(U.Safe(ex.Message)));}}lib.Notify();Say((Words.English?$"Added or reused {ok} "+(ok==1?"file.":"files."):$"已加入或复用 {ok} 项。")+(errors.Count>0?"\n"+string.Join("\n",errors):""));}
    void Draft(MediaAsset326 a,string instruction){if(a==null||e.Books.Session!=a.Sid)return;if(Needs(e,a))throw new IOException("请先重试或重新定位原件。");lib.Choose(a.Id,true);e.Desk.ComposeV4("@"+SharedAttachments326.DisplayTag(a)+(instruction==""?" ":"  "+instruction));}
    static void ShowMenu(FrameworkElement anchor,ContextMenu menu){menu.PlacementTarget=anchor;menu.Placement=PlacementMode.Bottom;menu.IsOpen=true;}
    ContextMenu NewMenu()=>new(){Resources=e.Desk.Resources,FontFamily=e.Desk.FontFamily};
    void Item(ContextMenu m,string text,string mark,Action action,bool enabled=true){var i=new MenuItem{Header=Words.T(text),InputGestureText=Words.T(mark),IsEnabled=enabled};AutomationProperties.SetName(i,Words.T(text)+" · "+Words.T(mark));i.Click+=(_,_)=>Try(action);m.Items.Add(i);}
    ContextMenu Menu(MediaAsset326 a){var m=NewMenu();bool valid=!Needs(e,a);string file=lib.PathOf(a);void DraftItem(string label,string instruction)=>Item(m,label,WorkView.L("加入对话草稿","Add to draft"),()=>Draft(a,Words.T(instruction)),valid);
        switch(a.Kind){case "图片":Item(m,"识别海报文字","本机 OCR",()=>Job(async()=>{using var hold=e.S.HoldStorage();var text=await MediaTools.Parse("ocr",InspectorIndex326.SafeThumb(e,a),e.PC.Stopper.Token);if(Current?.Id==a.Id){excerpt.Text="@"+SharedAttachments326.DisplayTag(a)+" · "+a.Label+WorkView.L(" / 缩略预览 OCR\n"," / Preview OCR\n")+(string.IsNullOrWhiteSpace(text)?Words.T("未识别到文字。"):text);counter.Text=Words.T("本机 OCR");}}),File.Exists(InspectorIndex326.SafeThumb(e,a)));
            DraftItem("分析图片","分析这张图片的主体、构图、色彩和光影。");
            DraftItem("反推图片提示词","反推这张图片的提示词。");break;
        case "视频":Item(m,"检查关键帧与时间线","本机",()=>e.Desk.OpenStudio(a),valid);
            DraftItem("分析视频","根据关键帧分析视频内容和镜头变化。");
            DraftItem("反推视频提示词","反推这段视频的提示词。");
            DraftItem("编写分镜提示词","按关键帧时间顺序编写分镜提示词。");break;
        case "音频":Item(m,"查看音轨与选区","本机",()=>VideoStudio326.Open(e.Desk,file),valid);if(Path.GetExtension(file).Equals(".wav",StringComparison.OrdinalIgnoreCase))Item(m,"识别 WAV 语音","本机转录",()=>Job(async()=>{using var hold=e.S.HoldStorage();await InspectorIndex326.VerifyOriginal(e,a,e.PC.Stopper.Token);var text=await MediaTools.Parse("stt",file,e.PC.Stopper.Token);if(Current?.Id==a.Id){counter.Text=Words.T("本机转录");excerpt.Text="@"+SharedAttachments326.DisplayTag(a)+" · "+a.Label+WorkView.L(" / 原件音轨\n"," / Original audio\n")+(text==""?Words.T("未识别到语音。"):text);}}),valid);DraftItem("整理已提取的音频信息","根据已提取的音轨信息和已有转录整理要点，未转录的部分请说明。");break;
        default:Item(m,"阅读全文与来源","本机",()=>{search.Clear();page=0;LoadExcerpt();excerpt.Focus();});DraftItem("摘要并标注出处","整理文档要点，逐项注明页码、工作表或文本段。");break;}
        m.Items.Add(new Separator());Item(m,WorkView.L("引用 @"+a.Tag+" 到聊天","Add @"+a.EnglishTag+" to chat"),"仅写入草稿",()=>Draft(a,""),valid);Item(m,"预览文件","本机",()=>SharedAttachments326.Preview(e,a));Item(m,"重新定位同一原件…","校验内容",()=>Job(async()=>{var d=new OpenFileDialog{Title=Words.T("定位同一原件（校验 SHA-256）"),FileName=a.Label};if(d.ShowDialog(e.Desk)==true){await lib.Relocate(a,d.FileName,e.PC.Stopper.Token);Say("已更新原件路径，编号不变。");}}));Item(m,Needs(e,a)?"重试本机解析":"重建本机预览","保留编号",()=>Job(async()=>{await InspectorIndex326.Retry(e,a,e.PC.Stopper.Token);Say(WorkView.L("已重新解析 @","Rebuilt preview for @")+SharedAttachments326.DisplayTag(a));}),File.Exists(file));
        if(a.Kind is "视频" or "图片")Item(m,"清理此素材的派生缓存…","本机",()=>{if(!e.Ask(Words.T("清理预览缓存"),WorkView.L("清理 @"+a.Tag+" 的缩略图与关键帧。其他会话中的相同内容也共用此缓存。原件、成果和正文保留。","Clear thumbnails and keyframes for @"+a.EnglishTag+" across chats? Originals, outputs and indexed text will stay.")))return;var n=InspectorIndex326.ClearPreview(e,a);lib.Notify();Say(Words.English?$"Preview files removed · {n.Count} ({Size(n.Bytes)})":$"已清理 {n.Count} 个派生文件（{Size(n.Bytes)}）。");});
        Item(m,"从会话索引移除…","保留原件",()=>{if(!e.Ask(WorkView.L("从索引移除 @","Remove @")+SharedAttachments326.DisplayTag(a),WorkView.L("移除此文件的会话索引、正文片段和待发送引用。磁盘上的原件和成果不会删除。","Remove the file reference, indexed text and queued attachment from this chat? Originals and outputs will stay.")))return;InspectorIndex326.Remove(e,a);Say("已从索引移除，原件保留。");});return m;}
    void Manage(Button b){var m=NewMenu();Item(m,"从文件夹选择素材…","本机",()=>SharedAttachments326.Folder(e));Item(m,"导出自选原件 / 成果…","本机 ZIP",Export);Item(m,"从附件包选择恢复…","本机校验",()=>Job(Restore));m.Items.Add(new Separator());foreach(var (key,text) in new[]{("attachmentsLocalOnly","仅本机解析，禁止附件外发"),("keepAttachmentCopy","导入时保存原件副本")}){var i=new MenuItem{Header=Words.T(text),IsCheckable=true,IsChecked=e.S.Bool(key)};i.Click+=(_,_)=>Try(()=>{e.S.S[key]=i.IsChecked;e.S.Save();});m.Items.Add(i);}ShowMenu(b,m);}
    Window Dialog(string title,DockPanel panel)=>e.Desk.DetailWindow(title,panel,680,514);
    static void AddDock(DockPanel panel,UIElement element,System.Windows.Controls.Dock side){DockPanel.SetDock(element,side);panel.Children.Add(element);}
    void Export(){
        var picks=new List<MediaMigration326.Pick>();
        var box=new DockPanel{Margin=new Thickness(20,4,20,18)};
        var d=Dialog("导出自选原件与成果",box);
        var list=new ListBox{Background=Brushes.Transparent,BorderThickness=new Thickness(0)};
        AutomationProperties.SetName(list,WorkView.L("打包清单","Files to export"));
        var bar=new WrapPanel{Margin=new Thickness(0,8,0,10)};
        AddDock(box,T("仅打包下方明确选择的文件。可混合原件与成果。",13),Dock.Top);
        AddDock(box,bar,Dock.Top);
        var bottom=new DockPanel{Margin=new Thickness(0,12,0,0)};
        AddDock(box,bottom,Dock.Bottom);
        var count=T("",13);count.VerticalAlignment=VerticalAlignment.Center;
        var save=B("选择新 ZIP 路径…","write",()=>d.DialogResult=true,true);save.Margin=new Thickness(0);
        AddDock(bottom,save,Dock.Right);bottom.Children.Add(count);
        var content=new Grid();content.Children.Add(list);
        var empty=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,IsHitTestVisible=false};
        var icon=WorkView.Icon("\uE8B7",30,"brand");icon.HorizontalAlignment=HorizontalAlignment.Center;
        icon.Margin=new Thickness(0,0,0,10);empty.Children.Add(icon);
        empty.Children.Add(T(WorkView.L("选择原件或成果，加入打包清单","Choose originals or outputs to add them here")));
        content.Children.Add(empty);box.Children.Add(WorkView.Pane(content,9));
        void Update(){
            list.ItemsSource=picks.Select(p=>Words.T(p.Kind=="original"?"原件":"成果")+"   "+p.Path).ToArray();
            empty.Visibility=picks.Count==0?Visibility.Visible:Visibility.Collapsed;
            save.IsEnabled=picks.Count>0;
            count.Text=Words.English?(picks.Count==1?"1 file":picks.Count+" files"):picks.Count+" 个文件";
        }
        void Add(string kind){
            var f=new OpenFileDialog{Multiselect=true,Title=Words.T(kind=="original"?"选择原件":"选择成果")};
            if(kind=="output"&&Directory.Exists(e.S.OutputRoot))f.InitialDirectory=e.S.OutputRoot;
            if(f.ShowDialog(d)!=true)return;
            foreach(var path in f.FileNames)if(!picks.Any(x=>StringComparer.OrdinalIgnoreCase.Equals(x.Path,path)))picks.Add(new(path,kind));
            Update();
        }
        bar.Children.Add(B("选择原件…","originals",()=>Add("original")));
        bar.Children.Add(B("选择成果…","outputs",()=>Add("output")));
        var omit=B("移出清单","omit",()=>{if(list.SelectedIndex>=0){picks.RemoveAt(list.SelectedIndex);Update();}});
        omit.IsEnabled=false;bar.Children.Add(omit);list.SelectionChanged+=(_,_)=>omit.IsEnabled=list.SelectedIndex>=0;
        Update();
        if(d.ShowDialog()!=true||picks.Count==0)return;
        var file=new SaveFileDialog{Title=Words.T("保存到新文件（不覆盖）"),FileName=Words.English?"MIU-Selection.zip":"MIU-自选素材.zip",Filter=Words.T("ZIP 附件包")+"|*.zip"};if(file.ShowDialog(e.Desk)!=true)return;Job(async()=>{using var op=e.S.HoldStorage();await Task.Run(()=>MediaMigration326.Export(picks,file.FileName,e.PC.Stopper.Token));Say(Words.English?$"Exported files · {picks.Count}\n{file.FileName}":"已导出 "+picks.Count+" 项："+file.FileName);});}
    async Task Restore(){var file=new OpenFileDialog{Title=Words.T("选择自选素材 ZIP"),Filter=Words.T("ZIP 附件包")+"|*.zip"};if(file.ShowDialog(e.Desk)!=true)return;string zip=file.FileName;var entries=await Task.Run(()=>MediaMigration326.Inspect(zip));var box=new DockPanel{Margin=new Thickness(16)};var d=Dialog("从附件包恢复选中项",box);AddDock(box,T("勾选需要的项目，在所选目录下新建文件夹恢复。不会自动发送或覆盖文件。"),System.Windows.Controls.Dock.Top);var items=new StackPanel();var checks=entries.Select(x=>new CheckBox{Content=Words.T(x.Kind=="original"?"原件":"成果")+"   "+x.Name+"   ·   "+Size(x.Bytes),Tag=x.Id,ToolTip=x.Name}).ToArray();var restore=B("选择目标父目录…","restore",()=>d.DialogResult=true,true);
        restore.IsEnabled=false;restore.Margin=new Thickness(0,12,0,0);restore.HorizontalAlignment=HorizontalAlignment.Right;
        void Changed(object sender,RoutedEventArgs args)=>restore.IsEnabled=checks.Any(c=>c.IsChecked==true);
        foreach(var c in checks){c.Checked+=Changed;c.Unchecked+=Changed;items.Children.Add(c);}
        AddDock(box,restore,Dock.Bottom);
        var files=WorkView.Pane(new ScrollViewer{Content=items,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},9);
        files.Margin=new Thickness(0,10,0,0);box.Children.Add(files);if(d.ShowDialog()!=true)return;var folder=new OpenFolderDialog{Title=Words.T("选择存放新恢复目录的位置")};if(folder.ShowDialog(e.Desk)!=true)return;var ids=checks.Where(c=>c.IsChecked==true).Select(c=>(string)c.Tag).ToArray();string dest=Path.Combine(folder.FolderName,WorkView.L("MIU-恢复-","MIU-Restored-")+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+U.Id()[..6]);using var hold=e.S.HoldStorage();await Task.Run(()=>MediaMigration326.Restore(zip,ids,dest,e.PC.Stopper.Token));Say(Words.English?$"Restored files · {ids.Length}\n{dest}":"已恢复 "+ids.Length+" 项："+dest);}
}
