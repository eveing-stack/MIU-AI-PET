using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace Miu;

static partial class Release082Checks
{
    static readonly List<string> checks=new();
    internal static void Check(bool ok,string task)
    {
        if(!ok)throw new InvalidOperationException(task);
        checks.Add(task);
    }

    internal static IEnumerable<T> Nodes<T>(DependencyObject host) where T:DependencyObject
    {
        if(host is T match)yield return match;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(host);i++)
            foreach(var child in Nodes<T>(VisualTreeHelper.GetChild(host,i)))yield return child;
    }
    static T Find<T>(DependencyObject host,string name) where T:DependencyObject=>
        Nodes<T>(host).FirstOrDefault(x=>AutomationProperties.GetName(x)==name)??throw new InvalidOperationException("Missing control: "+name);
    internal static void Press(Button button)
    {
        Check(button.IsEnabled,"Enabled: "+AutomationProperties.GetName(button));
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,button));
    }
    static async Task Capture(Desk desk,string dir,string name)
    {
        await Task.Delay(380);
        desk.Snapshot(Path.Combine(dir,name+".png"));
    }
    public static async Task Run(Engine e,string dir)
    {
        Directory.CreateDirectory(dir);
        var items=(Environment.GetEnvironmentVariable("MIU_082_SUITE")??"memory").Split(',').ToHashSet();
        e.S.S["game"]=false;e.S.S["autoBackup"]=false;
        e.Desk.Width=1280;e.Desk.Height=840;e.Open("首页");await Task.Delay(280);
        if(items.Contains("scale"))await Layout082(e,dir);
        if(items.Contains("memory"))await Memory(e,dir);
        if(items.Contains("digest"))await Digest091(e,dir);
        if(items.Contains("everyday"))await Everyday091(e,dir);
        if(items.Contains("smart-memory"))await SmartUi091(e,dir);
        if(items.Contains("chat"))await Chat(e,dir);
        if(items.Contains("pictures"))await Pictures(e,dir);
        if(items.Contains("ai"))await AiTemplate(e,dir);
        if(items.Contains("transfer"))await Task.Run(()=>TransferCore(dir));
        if(items.Contains("entry"))await Entry082(e,dir);
        if(items.Contains("backup-ui"))await Backups(e,dir);
        if(items.Contains("replies"))await RecoverReply082(e,dir);
        if(items.Contains("github"))await CheckFeed082(e,dir);
        if(items.Contains("models"))await ModelUi(e,dir);
        if(items.Contains("pet"))await PetGesture(e,dir);
        File.WriteAllText(Path.Combine(dir,"result.json"),JsonSerializer.Serialize(new{ok=checks.Count>0,checks},U.Opt));
    }

    static async Task Memory(Engine e,string dir)
    {
        string legacy=Path.Combine(dir,"legacy-memory.db");
        using(var d=new Db(legacy)){
            d.Query("create table mem(id integer primary key,body text unique,at text)");
            d.Query("insert into mem values(42,'我的猫叫晚风','2025-03-14T16:22:00+08:00')");
            Books.EnsureMemory(d);Books.EnsureMemory(d);
            Check(d.Query("select * from mem").Single().SequenceEqual(new[]{"42","我的猫叫晚风","2025-03-14T16:22:00+08:00","legacy","0","0"}),"V0.8.1 schema retains old identity and time");
        }
        var b=e.Books;var desk=e.Desk;
        desk.Select("记忆");await Task.Delay(80);Press(Find<Button>(desk,"原始记录"));await Capture(desk,dir,"memory-empty");
        var auto=Find<CheckBox>(desk,"自动保存以「记住：」开头的消息");
        Check(auto.IsChecked==true&&e.S.Bool("autoMemory"),"Prefix memory is enabled for a fresh profile");
        Check(e.S.Bool("smartMemory")&&e.S.Get("smartModelId")=="","Local chat learning is on by default, online review remains off");
        foreach(bool on in new[]{false,true}){
            auto.IsChecked=on;auto.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent,auto));
            Check(new Store(e.S.Root).Bool("autoMemory")==on,"Prefix preference survives reload: "+on);
        }
        using(var db=new Db(b.Mem)){
            db.Query("begin");
            for(int i=0;i<245;i++)db.Query($"insert into mem(body,at) values('测试记录 {i:D3}','2025-01-01T00:00:00Z')");
            db.Query("commit");
        }
        Check(b.MemoryItems().Count==245&&b.MemoryItems("记录 000").Single().Source=="legacy","All 245 older memories remain visible and searchable");
        b.ForgetUnlocked();
        var id=b.SaveMemory("我喜欢清晨的海边，也喜欢听风吹过树梢。").Value;
        b.FlagMemory(id,true,true);b.FlagMemory(id,false,true);
        var active=new Books(e.S).MemoryItems().Single();
        Check(active.Locked&&active.Pinned,"Flags survive restart");
        int prevented=0;
        try{b.SaveMemory("改写",id);}catch(IOException){prevented++;}
        try{b.ForgetMemory(id,active.Body);}catch(IOException){prevented++;}
        b.ForgetUnlocked();Check(prevented==2&&b.MemoryItems().Single()==active,"Locked record survives all edit and removal paths");
        Check(b.SaveMemory(" "+active.Body+" ")==null,"No duplicate insert");
        foreach(var item in new[]{" 密码是example123","API_KEY=sk-"+new string('x',35),"验证码：123456","My password is placeholder-only","access token is fake-example"}){
            bool rejected=false;try{b.SaveMemory(item);}catch(ArgumentException){rejected=true;}
            Check(rejected,"Reject sensitive memory");
        }
        var second=b.SaveMemory("茶叶罐放在书房").Value;
        b.SaveMemory("那只翠绿茶叶罐放在阳台",second,expected:"茶叶罐放在书房");
        Check(b.Relevant("翠绿茶叶罐").Contains("阳台"),"Edited text used in recall");
        b.ForgetMemory(second,"那只翠绿茶叶罐放在阳台");
        Check(!b.Relevant("翠绿茶叶罐").Contains("阳台"),"Deleted text no longer recalled");
        b.SaveMemory("起草插画提示词的时候，请先给中文版本，再给英文版本。",source:"chat");
        b.SaveMemory("小猫的名字叫晚风。",source:"request");
        b.SaveMemory("我喜欢用浅蓝色做界面的强调色。",source:"chat");
        using(var db=new Db(b.Mem))db.Query("insert into mem(body,at) values('周末我喜欢骑车。','2025-06-01T10:00:00Z')");
        desk.Select("首页");desk.Select("记忆");await Task.Delay(80);Press(Find<Button>(desk,"原始记录"));await Capture(desk,dir,"memory-filled");
        var list=Find<ListBox>(desk,"长期记忆");
        Check(list.Items.Count==5&&Find<TextBox>(desk,"记忆内容").IsReadOnly,"Locked card and count");
        var search=Find<TextBox>(desk,"搜索记忆");var filter=Find<ComboBox>(desk,"筛选记忆");
        list.SelectedIndex=1;
        var editor=Find<TextBox>(desk,"记忆内容");
        string saved=editor.Text;string draft=saved+"，这个编辑还没有保存。";
        editor.Text=draft;editor.Select(1,3);
        async Task Cancel(Action change,string name){
            string title=null;
            var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(50)};
            timer.Tick+=(_,_)=>{
                var win=desk.OwnedWindows.OfType<Window>().FirstOrDefault(w=>w.IsVisible);
                if(win==null)return;
                timer.Stop();title=win.Title;win.Close();
            };
            timer.Start();change();
            for(int i=0;i<40&&title==null;i++)await Task.Delay(50);
            timer.Stop();
            Check(title=="放弃修改？"&&editor.IsLoaded&&editor.Text==draft&&editor.SelectionStart==1&&editor.SelectionLength==3,"Cancel retains memory text and selection: "+name);
        }
        await Cancel(()=>filter.SelectedIndex=2,"filter");
        Check(filter.SelectedIndex==0&&list.Items.Count==5,"Filter matches visible rows after cancellation");
        await Cancel(()=>search.Text="浅蓝","search");
        Check(search.Text==""&&list.Items.Count==5,"Search matches visible rows after cancellation");
        await Cancel(()=>Press(Find<Button>(desk,"备份与换机")),"backup link");
        await Cancel(()=>Press(Find<Button>(desk,"清空未锁定记忆")),"bulk clear");
        await Cancel(()=>desk.Select("人设"),"another page");
        editor.Text=saved;
        search.Text="起草";
        await Task.Delay(320);Check(list.Items.Count==1,"Live search");
        desk.Remember082("只用于本次撤销");await Capture(desk,dir,"undo");
        Press(Find<Button>(desk,"撤销"));Check(b.MemoryItems("本次撤销").Count==0,"Toast undo");
        e.S.Prompt=string.Join("\n",Enumerable.Range(1,35).Select(i=>$"第 {i:D2} 行    保持自然、清楚的表达。遇到需要确认的细节，先问我。"));
        desk.Select("人设");await Capture(desk,dir,"persona");
        var box=Find<TextBox>(desk,"系统提示词");
        Check(box.ActualHeight>=220&&box.GetFirstVisibleLineIndex()==0,"System prompt opens on first line at expanded height");
        box.Focus();box.Select(box.Text.Length-18,7);
        Press(Find<Button>(desk,"展开编辑"));await Capture(desk,dir,"persona-large");
        var big=Nodes<TextBox>(desk).Single(x=>x!=box&&AutomationProperties.GetName(x)=="系统提示词");
        Check(big.SelectionLength==7&&big.ActualHeight>box.ActualHeight,"Expanded editor retains selection");
        big.SelectedText="向我确认";var text=big.Text;var caret=big.CaretIndex;
        Press(Find<Button>(desk,"完成"));await Task.Delay(230);
        Check(box.Text==text&&box.CaretIndex==caret,"Inline prompt retains edits and cursor");
        desk.Width=1000;desk.Height=680;Words.English=true;e.S.S["theme"]="深色";e.S.S["language"]="en-US";
        desk.Select("记忆");await Task.Delay(80);Press(Find<Button>(desk,"Saved records"));desk.ApplyThemeTest();await Capture(desk,dir,"memory-en-dark-small");
        desk.Select("人设");await Capture(desk,dir,"persona-en-dark-small");
        Words.English=false;e.S.S["theme"]="跟随系统";e.S.S["language"]="zh-CN";
        desk.Width=1280;desk.Height=840;desk.ApplyThemeTest();
    }
}
