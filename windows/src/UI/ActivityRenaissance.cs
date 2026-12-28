using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;

namespace Miu;

sealed partial class Desk
{
    WeakReference<SliceActivity> activityViewR;

    internal void ActivityR()
    {
        var view = new SliceActivity(this);
        activityViewR = new(view);
        canvas.Children.Add(view.Root);
        view.Tick();
    }

    internal void RefreshActivityR()
    {
        if (activityViewR != null && activityViewR.TryGetTarget(out var view) && view.Root.Parent == canvas) view.Tick();
    }

    sealed record SliceEvent(DateTime At, string Channel, string Origin, string Kind, string Title, string Body, string SessionId, object Key)
    {
        public string Clock => At == DateTime.MinValue ? Words.T("时间未知") : At.ToLocalTime().ToString("MM-dd HH:mm:ss");
        public string Meta => Clock + "    " + Words.T(Channel) + "  /  " + Kind;
        public string ShortBody => Data.Short(Body,100);
        internal string Detail => (At == DateTime.MinValue ? Words.T("时间未知") : new DateTimeOffset(At).ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss.fff zzz")) + "\n" +
            Words.T(Channel) + " / " + Origin + " / " + Kind + (string.IsNullOrEmpty(SessionId) ? "" : (Words.English?"\nSession  ":"\n会话  ") + SessionId) + "\n\n" + Title + "\n" + Body;
        public override string ToString() => Meta + "  " + Title;
        internal bool Matches(string term) => new[]{Title,Body,Kind,Origin,Channel,Words.T(Channel),SessionId,Clock}.Any(x => x?.Contains(term,StringComparison.OrdinalIgnoreCase)==true);
    }

    // Store.Audit writes newline-terminated JSON and rotates to .old. Observe both using shared read
    // handles; no new DB, writes, schema, or subscriptions to another module's event pipeline.
    sealed class SliceAuditTail
    {
        readonly string path;
        (long length,long written,long created)? stamp;
        internal SliceEvent[] Rows=Array.Empty<SliceEvent>();
        internal string Notice="";
        internal SliceAuditTail(string name) { path=name; }

        internal bool Poll()
        {
            var previous=Notice;
            try
            {
                var info=new FileInfo(path);
                if (!info.Exists)
                {
                    bool changed=stamp.HasValue || Rows.Length!=0 || Notice!="";
                    stamp=null; Rows=Array.Empty<SliceEvent>(); Notice=""; return changed;
                }
                var next=(info.Length,info.LastWriteTimeUtc.Ticks,info.CreationTimeUtc.Ticks);
                if (next == stamp) return false;
                using var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
                long end=f.Length; const int maxBytes=4*1024*1024;
                long start=Math.Max(0,end-maxBytes); f.Position=start;
                byte[] bytes=new byte[(int)(end-start)]; f.ReadExactly(bytes);
                var rows=new List<SliceEvent>(); int bad=0;
                int p=start==0 ? 0 : Array.IndexOf(bytes,(byte)'\n')+1;
                if (start>0 && p==0) p=bytes.Length;
                while (p<bytes.Length)
                {
                    int nl=Array.IndexOf(bytes,(byte)'\n',p); if(nl<0) break; // Don't consume an in-flight append.
                    int first=p; p=nl+1; if(nl<=first)continue;
                    if(first==0 && start==0 && nl>=3 && bytes[0]==0xef && bytes[1]==0xbb && bytes[2]==0xbf)first+=3;
                    try
                    {
                        using var doc=JsonDocument.Parse(bytes.AsMemory(first,nl-first)); var root=doc.RootElement;
                        string Text(string key)=>root.TryGetProperty(key,out var v) && v.ValueKind==JsonValueKind.String ? U.Safe(v.GetString()) : "";
                        if(root.ValueKind!=JsonValueKind.Object || !DateTimeOffset.TryParse(Text("at"),CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out var time)){bad++;continue;}
                        string tool=Text("tool"),scope=Text("scope"),result=Text("result");
                        if(tool==""){bad++;continue;}
                        string duration=root.TryGetProperty("ms",out var ms)&&ms.ValueKind==JsonValueKind.Number&&ms.TryGetInt64(out var elapsed)?(Words.English?"\nDuration  ":"\n耗时  ")+elapsed+" ms":"";
                        string kind=result.StartsWith("未完成",StringComparison.Ordinal)?"ERROR":result.StartsWith("成功",StringComparison.Ordinal)?"SUCCESS":"INFO";
                        var at=time.UtcDateTime;
                        // Offset is stable under append and also after rename to .old.
                        rows.Add(new(at,"本机审计","activity.jsonl",kind,ToolMenu.Display(tool),(Words.English?"Target  ":"对象  ")+scope+(Words.English?"\nResult  ":"\n结果  ")+Words.T(result)+duration,"",(at,tool,start+first)));
                    }
                    catch(JsonException){bad++;}
                }
                Rows=rows.ToArray(); stamp=next;
                Notice=string.Join("；",new[]{bad==0?"":$"跳过 {bad} 条无效审计",start==0?"":"大日志仅加载末尾 4 MiB"}.Where(x=>x!=""));
                return true;
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException)
            { stamp=null; Notice="审计读取暂缓，稍后重试"; return previous!=Notice; }
        }
    }

    sealed class SliceActivity
    {
        readonly Desk d;
        internal readonly StackPanel Root=new();
        readonly TextBox search=new(){Width=234,Tag=Words.T("搜索标题、工具或详情…"),Margin=new Thickness(0,2,8,2)};
        readonly ComboBox sources=new(), kinds=new();
        readonly CheckBox hold=new(){Content=Words.T("暂停滚动"),Margin=new Thickness(8,3,5,3)};
        readonly ListBox list=new(){MinHeight=170};
        readonly Expander details=new(){Header=Words.T("事件详情"),IsExpanded=true}, runtime=new(){Header=Words.T("本次运行消息")};
        readonly TextBox detail=Readout(270), messages=Readout(140);
        readonly TextBlock counts,empty,scope;
        readonly Button copy,export;
        readonly DispatcherTimer debounce=new(){Interval=TimeSpan.FromMilliseconds(180)};
        readonly SliceAuditTail current,old;
        static readonly JsonSerializerOptions json=new(){Encoder=JavaScriptEncoder.UnsafeRelaxedJsonEscaping};
        SliceEvent[] merged=Array.Empty<SliceEvent>(),shown=Array.Empty<SliceEvent>();
        Frame frame; string context="", auditNotice=""; DateTime nextPoll; bool polling,dirty=true,replacing;
        string lastMessages="";
        static TextBox Readout(int height)=>new(){IsReadOnly=true,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,MinHeight=60,MaxHeight=height,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        static void Name(UIElement el,string name)=>AutomationProperties.SetName(el,Words.T(name));
        static readonly DataTemplate row=(DataTemplate)XamlReader.Parse("""
          <DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
            <StackPanel Margin="1,2"><TextBlock Text="{Binding Meta}" FontSize="11" Foreground="{DynamicResource muted}"/>
              <TextBlock Text="{Binding Title}" FontWeight="SemiBold" Foreground="{DynamicResource ink}" TextTrimming="CharacterEllipsis"/>
              <TextBlock Text="{Binding ShortBody}" FontSize="12" Foreground="{DynamicResource secondary}" TextTrimming="CharacterEllipsis"/></StackPanel>
          </DataTemplate>
          """);

        internal SliceActivity(Desk desk)
        {
            d=desk; var dir=d.s.LogRoot; current=new(Path.Combine(dir,"activity.jsonl")); old=new(Path.Combine(dir,"activity.jsonl.old"));
            var bar=new WrapPanel{Margin=new Thickness(0,2,0,7)}; Root.Children.Add(bar);
            Name(search,"搜索活动"); bar.Children.Add(search);
            void Filter(ComboBox box,string name,string[] choices,int width)
            {if(Words.English)box.ItemTemplate=Words.Options();box.ItemsSource=choices;box.SelectedIndex=0;box.Width=width;box.Margin=new Thickness(0,2,8,2);box.ToolTip=Words.T(name);Name(box,Words.T(name));bar.Children.Add(box);}
            Filter(sources,"筛选来源",new[]{"全部来源","Codex","本机审计"},111);
            Filter(kinds,"筛选类别",new[]{"全部类别","错误 / 警告","工具操作","完成","信息 / 系统"},120);
            bar.Children.Add(hold);
            var actions=new WrapPanel(); Root.Children.Add(actions);
            export=d.Btn("导出筛选结果…",Export); actions.Children.Add(export);
            counts=d.Ink("",12,"muted");counts.Margin=new Thickness(8,0,0,0);actions.Children.Add(counts);
            var main=new StackPanel();var body=d.SegmentR(main,"事件时间线");
            scope=d.Ink("",12,"muted"); body.Children.Add(scope);
            var rows=new Grid();body.Children.Add(rows); list.ItemTemplate=row;Name(list,"按时间倒序排列的活动");
            VirtualizingPanel.SetIsVirtualizing(list,true);VirtualizingPanel.SetVirtualizationMode(list,VirtualizationMode.Recycling);
            ScrollViewer.SetCanContentScroll(list,true);ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
            rows.Children.Add(list);empty=d.Ink("",13,"muted");empty.Margin=new Thickness(6,18,5,0);empty.VerticalAlignment=VerticalAlignment.Top;
            empty.IsHitTestVisible=false;rows.Children.Add(empty);
            var inspector=new StackPanel();var expanded=new StackPanel();details.Content=expanded;inspector.Children.Add(details);
            Name(detail,"所选事件的完整详情");expanded.Children.Add(detail);
            copy=d.Btn("复制此条",()=>{if(list.SelectedItem is SliceEvent item)Clipboard.SetText(item.Detail);});copy.HorizontalAlignment=HorizontalAlignment.Left;expanded.Children.Add(copy);
            Root.Children.Add(d.SliceSplit(main,inspector,1.6,760));
            runtime.Content=messages;Name(messages,"本次启动以来的运行消息");Root.Children.Add(runtime);
            void SizeList()=>list.Height=Math.Clamp(d.scroll.ViewportHeight-145,205,620);
            SizeList(); ScrollChangedEventHandler onSize=(_,a)=>{if(a.OriginalSource==d.scroll&&a.ViewportHeightChange!=0)SizeList();};
            Root.Loaded+=(_,_)=>{d.scroll.ScrollChanged+=onSize;SizeList();};
            Root.Unloaded+=(_,_)=>{d.scroll.ScrollChanged-=onSize;debounce.Stop();};
            debounce.Tick+=(_,_)=>{debounce.Stop();Apply(false);};
            search.TextChanged+=(_,_)=>{debounce.Stop();debounce.Start();};
            sources.SelectionChanged+=(_,_)=>Apply(false);kinds.SelectionChanged+=(_,_)=>Apply(false);
            list.SelectionChanged+=(_,_)=>{if(!replacing){details.IsExpanded=true;ShowDetail();}};
            list.MouseDoubleClick+=(_,_)=>details.IsExpanded=true;
            hold.Checked+=(_,_)=>UpdateStatus(); hold.Unchecked+=(_,_)=>{dirty=true;Tick();};
            runtime.Expanded+=(_,_)=>RuntimeMessages(); ShowDetail();
        }

        void RuntimeMessages()
        {
            if(!runtime.IsExpanded)return;
            var text=string.Join("\n\n",d.e.Events.AsEnumerable().Reverse());
            if(text=="")text="本次启动尚无运行消息。";
            if(text!=lastMessages){lastMessages=text;messages.Text=text;}
        }

        internal void Tick()
        {
            RuntimeMessages(); var f=d.e.Monitor.Latest;
            if(frame?.Rows!=f?.Rows || frame?.Pick?.Id!=f?.Pick?.Id || frame?.Omitted!=f?.Omitted || frame?.Pick?.Name!=f?.Pick?.Name)dirty=true;
            if(dirty && hold.IsChecked!=true && !polling) Merge(f);
            if(!polling && DateTime.UtcNow>=nextPoll) Poll();
        }

        async void Poll()
        {
            polling=true; nextPoll=DateTime.UtcNow.AddSeconds(1);
            try
            {
                // Both cache objects belong to this one view. Do not touch their arrays until the worker returns.
                bool changed=await Task.Run(()=>old.Poll() | current.Poll());
                if(Root.Parent!=d.canvas)return;
                auditNotice=string.Join("；",new[]{old.Notice,current.Notice}.Where(x=>x!="").Distinct());
                dirty|=changed;
            }
            finally {polling=false;}
            if(dirty && hold.IsChecked!=true)Merge(d.e.Monitor.Latest); else UpdateStatus();
        }

        void Merge(Frame f)
        {
            frame=f; dirty=false; string id=f?.Pick?.Id??"";
            var events=(f?.Rows??Array.Empty<Entry>()).Select(x=>new SliceEvent(x.At,"Codex",x.Source??"JSONL",x.Kind??"INFO",x.Title??"",x.Body??"",id,x));
            merged=events.Concat(old.Rows).Concat(current.Rows).Reverse().OrderByDescending(x=>x.At).ToArray();
            context=f?.Pick==null?"未绑定 Codex 会话":"当前会话  ·  "+f.Pick.Name;
            if(f?.Omitted>0)context+=$"  ·  更早 {f.Omitted} 条已移出监视窗口";
            scope.Text=Words.T(context);Apply(true);
        }

        static bool Category(string filter,SliceEvent item)=> filter switch
        {"错误 / 警告"=>item.Kind is "ERROR" or "WARNING", "完成"=>item.Kind=="SUCCESS", "信息 / 系统"=>item.Kind is "INFO" or "SYSTEM", "工具操作"=>item.Channel=="本机审计" || item.Kind is not ("INFO" or "SYSTEM" or "ERROR" or "WARNING" or "SUCCESS"), _=>true};
        void Apply(bool follow)
        {
            string channel=sources.SelectedItem as string,kind=kinds.SelectedItem as string,q=search.Text.Trim();
            var key=(list.SelectedItem as SliceEvent)?.Key;
            var filtered=merged.Where(x=>(channel=="全部来源"||channel==x.Channel)&&Category(kind,x)&&(q.Length==0||x.Matches(q))).ToArray();
            shown=filtered;replacing=true;
            try {list.ItemsSource=shown;if(key!=null)list.SelectedItem=shown.FirstOrDefault(x=>Equals(x.Key,key));}
            finally {replacing=false;}
            if(follow && hold.IsChecked!=true && shown.Length>0)list.ScrollIntoView(shown[0]);
            empty.Text=Words.T(merged.Length==0?"还没有活动。绑定 Codex 会话或运行一次本机工具后，记录会出现在这里。":"没有匹配的事件。可更改关键词或筛选条件。");
            empty.Visibility=shown.Length==0?Visibility.Visible:Visibility.Collapsed;
            export.IsEnabled=shown.Length!=0;ShowDetail();UpdateStatus();
        }
        void UpdateStatus()=>counts.Text=Words.English?$"{shown.Length:N0} / {merged.Length:N0} events · {(hold.IsChecked==true?"Paused":"Newest first")}":$"{shown.Length:N0} / {merged.Length:N0} 条"+(hold.IsChecked==true?"  ·  已暂停，恢复后显示最新记录":"  ·  最新在前")+(auditNotice==""?"":"  ·  "+auditNotice);
        void ShowDetail()
        {
            var item=list.SelectedItem as SliceEvent;string text=item?.Detail??Words.T("选择一条记录以查看来源、时间与完整内容。");
            if(detail.Text!=text){detail.Text=text;detail.ScrollToHome();}copy.IsEnabled=item!=null;
        }
        void Export()
        {
            var data=shown; if(data.Length==0)return;
            string path=d.Save("MIU-活动-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".jsonl","JSON Lines|*.jsonl");if(path==null)return;
            d.Run(async()=>{await Task.Run(()=>{using var writer=new StreamWriter(path,false,new UTF8Encoding(false));foreach(var x in data)writer.WriteLine(JsonSerializer.Serialize(new{at=x.At==DateTime.MinValue?null:x.At.ToUniversalTime().ToString("o"),source=x.Channel,origin=x.Origin,session=x.SessionId,kind=x.Kind,title=x.Title,detail=x.Body},json));});d.Note($"已导出 {data.Length:N0} 条活动");});
        }
    }
}
