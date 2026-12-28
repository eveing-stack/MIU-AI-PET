using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
namespace Miu;

sealed partial class Engine {
    internal void IsolateIdleTest(){
        Keys.Dispose();tray.Visible=false;Desk.Hide();
    }
}

static class GlassChecks {
    static IEnumerable<T> Find<T>(DependencyObject node) where T:DependencyObject {
        if(node is T obj)yield return obj;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)
            foreach(var child in Find<T>(VisualTreeHelper.GetChild(node,i)))yield return child;
    }
    internal static async Task SleepCycle(Engine e,string dir){
        e.Care.SetEnabled(false);e.S.S["mute"]=true;e.S.S["top"]=false;e.S.S["game"]=false;e.S.S["followPointer"]=false;
        e.IsolateIdleTest();e.Visibility.SetMode(false);e.Visibility.Show(false);
        var pet=e.Pet;pet.IsHitTestVisible=false;pet.Through(true);
        await Task.Delay(500);pet.Interact();
        void Log(string stage)=>File.AppendAllText(Path.Combine(dir,"clock.txt"),$"{DateTimeOffset.Now:O}  {pet.IdleSeconds:F3} s  {pet.State}  {stage}\n");
        if(e.S.Int("sleep",0)!=10)throw new InvalidOperationException("expected 10 minutes");
        Log("begin");
        for(int i=1;i<=9;i++){
            await Task.Delay(TimeSpan.FromSeconds(60));
            Log("minute "+i);
            if(pet.IdleSeconds<i*60-1||e.Pet!=pet||!pet.IsVisible||pet.State=="Sleep")throw new InvalidOperationException("unexpected input, sleep or window change");
        }
        while(pet.IdleSeconds<599.6){
            if(pet.IdleSeconds<539||e.Pet!=pet||!pet.IsVisible)throw new InvalidOperationException("unexpected input or window change");
            await Task.Delay(50);
        }
        Log("just before threshold");
        if(pet.State=="Sleep"||e.Pet!=pet)throw new InvalidOperationException("early sleep or window replaced");
        while(pet.State!="Sleep"&&pet.IdleSeconds<604)await Task.Delay(8);
        Log("transition");
        if(pet.State!="Sleep"||pet.IdleSeconds<600)throw new InvalidOperationException("sleep threshold");
        await Task.Delay(2400);pet.Interact();await Task.Delay(350);Log("input");
        if(pet.State!="WakeUp")throw new InvalidOperationException("wake");
        await Task.Delay(1550);Log("settled");
        if(pet.State!="Idle")throw new InvalidOperationException("idle");
        File.WriteAllText(Path.Combine(dir,"pass.txt"),"PASS");
    }
    static async Task LargePet(Engine e,string dir,Action<bool,string> check){
        var pet=e.Pet;
        int size=e.S.Int("size",100);
        bool pass=pet.Pass,top=pet.Topmost;
        double x=pet.Left,y=pet.Top;
        var screen=System.Windows.Forms.Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(pet).Handle);
        try {
            pet.Through(true);pet.Topmost=false;
            e.S.S["size"]=500;pet.ApplySize();
            await Task.Delay(850);
            var scale=VisualTreeHelper.GetDpi(pet);
            var point=pet.PointToScreen(new Point(0,0));
            var width=pet.ActualWidth*scale.DpiScaleX;
            var height=pet.ActualHeight*scale.DpiScaleY;
            var area=screen.WorkingArea;
            check(Math.Abs(width-Math.Min(area.Width,1100*scale.DpiScaleX))<3&&Math.Abs(height-Math.Min(area.Height,1200*scale.DpiScaleY))<3,"500 percent physical window "+width+" x "+height);
            check(point.X>=area.Left-2&&point.Y>=area.Top-2&&point.X+width<=area.Right+2&&point.Y+height<=area.Bottom+2,$"large window remains inside work area ({point.X:F0},{point.Y:F0}) {area}");
            for(int i=0;i<4;i++){
                await Task.Delay(1050);
                check(pet.Accelerated&&pet.PoseFPS>0,"sustained 500 percent "+pet.Mode+" "+pet.PoseFPS.ToString("F1")+" frames/s, tier "+(RenderCapability.Tier>>16));
            }
            foreach(string mood in new[]{"Idle","Curious","Happy","Sleep"}){
                pet.Set("sample",mood,25,5);
                await Task.Delay(mood=="Sleep"?2750:680);
                var bitmap=pet.LiveFrame;
                check(pet.Accelerated&&bitmap.PixelWidth>=Math.Min(width,height)-1,"500 percent "+mood+" "+bitmap.PixelWidth+" px D3D11, "+pet.PoseFPS.ToString("F1")+" fps");
                var enc=new System.Windows.Media.Imaging.PngBitmapEncoder();
                enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
                using var dest=File.Create(Path.Combine(dir,"500-"+mood+".png"));enc.Save(dest);
            }
            pet.Interact();pet.Set("sample","Idle",25,0);await Task.Delay(420);
            check(pet.State=="WakeUp","sleeping pet responds to input");
        }finally{
            e.S.S["size"]=size;pet.ApplySize();pet.Left=x;pet.Top=y;pet.Through(pass);pet.Topmost=top;
        }
    }
    static async Task ChoiceChecks(Desk desk,string dir,Action<bool,string> check) {
        var light=Find<GlassLight>(desk).Single();
        check(System.Windows.Shell.WindowChrome.GetWindowChrome(desk)?.CaptionHeight>0&&desk.WindowStyle==WindowStyle.None,
            "integrated title area with resizable window chrome");
        if(BubbleMotion.Enabled){
            var before=light.Elapsed;
            light.FollowAt(new Point(280,245));await Task.Delay(215);
            check(light.Running&&light.Elapsed>before&&light.Glow>0,"ambient gradient and pointer response");
            light.FollowAt(null);
            desk.Hide();await Task.Delay(80);
            check(!light.Running&&light.Glow==0,"hidden window releases background rendering");
            desk.Show();await Task.Delay(180);
            check(light.Running,"glass resumes after opening");
        }
        var tracks=Find<ChoiceTrack>(desk).ToList();
        var rail=tracks[0];
        var tabs=tracks[1];
        bool Aligned(ChoiceTrack track){
            var b=track.Current;
            if(b==null)return false;
            var p=b.TranslatePoint(new Point(),track);
            var rect=track.Bounds;
            return Math.Abs(p.X-rect.X)<.6&&Math.Abs(p.Y-rect.Y)<.6&&Math.Abs(b.ActualWidth-rect.Width)<.6;
        }
        Button Named(string text)=>Find<Button>(desk).First(x=>System.Windows.Automation.AutomationProperties.GetName(x)==text);
        void Click(Button b)=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        void Hover(Button b,RoutedEvent type)=>b.RaiseEvent(new System.Windows.Input.MouseEventArgs(
            System.Windows.Input.Mouse.PrimaryDevice,Environment.TickCount){RoutedEvent=type});
        await Task.Delay(180);
        var close=Named("关闭到托盘");
        var scene=(FrameworkElement)desk.Content;
        var center=close.TranslatePoint(new Point(close.ActualWidth/2,close.ActualHeight/2),scene);
        check(Math.Abs(center.Y-24)<1&&Math.Abs(scene.ActualWidth-center.X-center.Y)<1,
            "caption close button has matching top and right insets");
        check(Aligned(rail)&&Aligned(tabs)&&rail.Current==Named("角色"),"settled highlight matches selected section and tab");
        var mood=Named("思考");var activity=Named("活动");
        Hover(activity,UIElement.MouseEnterEvent);Hover(mood,UIElement.MouseEnterEvent);
        await Task.Delay(205);
        var veil=(Border)activity.Template.FindName("veil",activity);
        check(veil.Opacity>.98&&rail.Current==Named("角色")&&activity.FocusVisualStyle==mood.FocusVisualStyle,
            "hover leaves active section intact, keyboard focus style shared");
        Click(mood);await Task.Delay(460);
        check(System.Windows.Automation.AutomationProperties.GetItemStatus(mood)=="已选中"&&
            string.IsNullOrEmpty(System.Windows.Automation.AutomationProperties.GetItemStatus(Named("待机"))),
            "expression selection follows click");
        desk.Snapshot(Path.Combine(dir,"selection.png"));
        Hover(activity,UIElement.MouseLeaveEvent);Hover(mood,UIElement.MouseLeaveEvent);
        Click(Named("记忆"));await Task.Delay(50);
        if(BubbleMotion.Enabled)check(!Aligned(tabs),"tab highlight travels between targets");
        Click(Named("形态与动画"));await Task.Delay(360);
        check(Aligned(tabs)&&veil.Opacity<.01,"rapid tab reversal settles and hover fades");
        Click(activity);await Task.Delay(48);
        if(BubbleMotion.Enabled)check(!Aligned(rail),"sidebar highlight moves independently of labels");
        desk.Select("动画");await Task.Delay(370);
        check(Aligned(rail)&&Aligned(tabs),"rapid sidebar reversal settles exactly");
    }
    static async Task ShellChecks(Engine e,string dir,Action<bool,string> check){
        var desk=e.Desk;
        T Named<T>(string label) where T:UIElement=>Find<T>(desk).First(x=>x.IsVisible&&AutomationProperties.GetName(x)==label);
        void Hit(Button b)=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        void Press(UIElement target,Key key)=>target.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,
            PresentationSource.FromVisual(target),Environment.TickCount,key){RoutedEvent=Keyboard.PreviewKeyDownEvent});
        var plate=Find<CloudView>(desk).Single();
        if(e.Pet.Accelerated&&!SystemParameters.HighContrast){
            await Task.Delay(260);
            var frame=Find<Image>(plate).Select(i=>i.Source).OfType<System.Windows.Media.Imaging.WriteableBitmap>().Last();
            check(plate.Live&&frame.PixelWidth>=plate.ActualWidth*VisualTreeHelper.GetDpi(plate).DpiScaleX*1.49&&
                frame.PixelWidth>frame.PixelHeight,"full quality D3D11 observatory "+plate.Resolution);
            var viewport=Find<ScrollViewer>(desk).First(x=>x.IsAncestorOf(plate));
            var priorHeight=desk.Height;desk.Height=640;await Task.Delay(170);
            viewport.ScrollToEnd();await Task.Delay(260);
            if(plate.TranslatePoint(new Point(0,plate.ActualHeight),viewport).Y<0)
                check(!plate.Live,"offscreen scene stops");
            desk.Height=priorHeight;viewport.ScrollToHome();await Task.Delay(390);
            check(plate.Live,"visible scene resumes");
            e.S.S["realtime3d"]=false;e.Pet.RendererPreference();await Task.Delay(300);
            check(!plate.Live&&Find<PreviewStage>(plate).Single().IsVisible,"preview switches to HD when 3D disabled");
            e.S.S["realtime3d"]=true;e.Pet.RendererPreference();await Task.Delay(450);
            check(plate.Live,"preview switches back to full quality");
        }
        desk.Select("首页");await Task.Delay(270);
        check(!plate.Live,"leaving page releases stage");
        var editor=Named<TextBox>("写消息");var hint=editor.Tag;
        var draft=new string('S',460)+string.Concat(Enumerable.Range(1,23).Select(i=>"\r\n第 "+i+" 行 · MIU"));
        editor.Text=draft;editor.CaretIndex=draft.Length;editor.ScrollToEnd();await Task.Delay(140);
        check(editor.LineCount>23&&editor.GetLastVisibleLineIndex()==editor.LineCount-1&&editor.ViewportHeight<editor.ExtentHeight,
            "long draft wraps, scrolls and shows the last line");
        double height=desk.Height;desk.Height=640;await Task.Delay(170);
        check(editor.GetLastVisibleLineIndex()==editor.LineCount-1&&editor.MaxLines==6&&Equals(hint,editor.Tag),
            "resize keeps final line and hint stable");
        desk.Height=height;editor.Select(4,12);
        Hit(Named<Button>("查找功能"));await Task.Delay(135);
        var search=Named<TextBox>("查找功能");var results=Named<ListBox>("搜索结果");
        Press(search,Key.Down);check(results.SelectedIndex==1,"search key down");
        Press(search,Key.Up);check(results.SelectedIndex==0,"search key up");
        foreach(string term in new[]{"GitHub","检查更新","Check for updates"}){
            search.Text=term;
            check(results.Items.Count==1&&results.SelectedItem is ListBoxItem {Tag:"关于"},"update search route "+term);
        }
        search.Text="__unknown__";check(results.Items.Count==0,"search no results");
        Press(search,Key.Escape);
        check(desk.IsVisible&&editor.IsEnabled&&editor.Text==draft,"Escape closes search only");
        Hit(Named<Button>("查找功能"));await Task.Delay(120);
        search=Named<TextBox>("查找功能");search.Text="fps";Press(search,Key.Enter);await Task.Delay(230);
        check(Find<CloudView>(desk).Any(),"search alias and Enter route to preview");
        desk.Select("首页");await Task.Delay(200);
        editor=Named<TextBox>("写消息");
        check(!Equals(hint,editor.Tag)&&editor.Text==draft&&editor.SelectionStart==4&&editor.SelectionLength==12,
            "new home hint, draft and selection survive navigation");
        editor.Clear();
        var attachment=Named<Button>("选择附件并预览");
        check(attachment.IsEnabled&&Named<Button>("开始对话").IsEnabled,"attachment and send actions");
        string path=Path.Combine(dir,"miu-home.txt");File.WriteAllText(path,"Attachment test");
        await SharedAttachments326.Import(e,new[]{path});await Task.Delay(125);
        check(SharedAttachments326.Has(e),"home attachment added");
        Hit(Find<Button>(desk).First(b=>AutomationProperties.GetName(b).StartsWith("移出 ")));
        check(!SharedAttachments326.Has(e)&&File.Exists(path),"home attachment removed without deleting original");
        async Task Insert(){
            await Task.Delay(240);
            var picker=Application.Current.Windows.OfType<StickerPicker>().Single();
            try{Hit(Find<Button>(picker).First(b=>Equals(b.Content,"插入草稿")));}
            finally{if(picker.IsVisible)picker.Close();}
        }
        var insert=Insert();Hit(Named<Button>("表情与贴纸"));await insert;
        check(editor.Text.StartsWith("[[sticker:miu-")&&!e.Busy,"sticker shortcut inserts into home draft only");
        editor.Clear();
        var more=Named<Button>("页面操作");Hit(more);await Task.Delay(160);
        var item=Named<Button>("打开聊天气泡");
        var pos=item.TranslatePoint(new Point(item.ActualWidth,0),more);
        check(Math.Abs(pos.X-more.ActualWidth)<11&&pos.Y>=more.ActualHeight,"anchored themed page menu");
        Hit(Named<Button>("备份与迁移"));await Task.Delay(140);
        check(more.IsEnabled&&!item.IsVisible,"page action restores input before navigation");
        check(U.Brand("root")==Path.Combine("root","MIU","AI PET")&&
            U.Local!=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MIU AI","MIU AI PET"),
            "independent product storage");
        var pose=new float[48];
        WelcomeMotion.Sample(pose,26,1920,1080,false,.25,.61,.2);
        check(pose[47]==0&&pose[45]==0,"landing starts at 26s");
        WelcomeMotion.Sample(pose,27.45,1920,1080,false,.25,.61,.2);
        check(pose[47]==1&&pose[45]==1&&Math.Abs(pose[36]-.25)<.0001&&Math.Abs(pose[37]-.61)<.0001&&
            Math.Abs(pose[35]-5)<.0001,"handoff to the actual portrait within 1.45s");
        foreach(var english in new[]{false,true}){
            var names=new FilmTitles(desk,english);
            names.Measure(new Size(960,915));names.Arrange(new Rect(0,0,960,915));names.Sample(24);
            var left=Find<TextBlock>(names).Single(x=>x.Text=="Copyright©EVEING 2026");
            var right=Find<TextBlock>(names).Single(x=>x.Text=="MIU AI PET V"+Program.Version);
            var a=left.TranslatePoint(new Point(0,0),names);
            var b=right.TranslatePoint(new Point(right.ActualWidth,0),names);
            check(Math.Abs(left.Opacity-.7)<.001&&Math.Abs(right.Opacity-.7)<.001&&
                Math.Abs(a.Y-b.Y)<1&&a.Y>820&&a.X>10&&Math.Abs(960-b.X-a.X)<1,
                "version and copyright, 70 percent opacity, "+(english?"en":"zh"));
        }
        const string installed=@"C:\MIU\app\MIU-AI-PET.exe";
        check(WelcomeStart.Matches(@"C:\MIU",installed,1)&&!WelcomeStart.Matches(@"C:\MIU",installed,null)&&
            !WelcomeStart.Matches(@"C:\MIU",installed,0)&&!WelcomeStart.Matches(@"D:\MIU",installed,1)&&
            !WelcomeStart.Pending&&!WelcomeStart.Claim(),"welcome requires pending install and matching executable, never QA");
        if(!e.Pet.Accelerated)return;
        desk.Select("关于");await Task.Delay(220);
        var replay=Named<Button>("重播欢迎动画");
        Hit(replay);desk.PlayWelcome();
        var film=Find<WelcomeFilm>(desk).Single();
        for(int i=0;i<100&&film.IsVisible&&film.Frames<4;i++)await Task.Delay(50);
        check(film.Frames>=4&&film.IsVisible,"welcome replay starts once and renders frames");
        var beforeSwitch=film.Elapsed;
        Hit(Named<Button>("English"));await Task.Delay(340);
        check(Named<Button>("Skip intro").IsVisible&&!Words.English&&film.Elapsed>beforeSwitch,
            "live English titles keep the playhead and app language");
        Hit(Named<Button>("简体中文"));await Task.Delay(240);
        check(Named<Button>("跳过动画").IsVisible&&Named<Button>("开启动画声音").IsVisible,
            "Chinese titles and inherited mute");
        if(film.AudioTime>0)check(Math.Abs(film.AudioTime-film.Elapsed)<.18,"local soundtrack follows film clock");
        desk.WindowState=WindowState.Minimized;await Task.Delay(130);
        var paused=film.Frames;var quiet=film.AudioTime;await Task.Delay(190);
        check(film.IsVisible&&film.Frames==paused&&Math.Abs(film.AudioTime-quiet)<.05,"minimized welcome pauses media and camera");
        desk.WindowState=WindowState.Normal;await Task.Delay(350);
        check(film.Frames>paused,"restored welcome resumes");
        Press(film,Key.Escape);await Task.Delay(430);
        check(!film.IsVisible&&desk.IsVisible&&replay.IsVisible&&replay.IsHitTestVisible,"Escape returns to About");
        Hit(replay);desk.Hide();await Task.Delay(150);desk.Show();await Task.Delay(160);
        check(!Find<WelcomeFilm>(desk).Any()&&replay.IsHitTestVisible,"hide during startup cancels welcome");
    }
    static async Task WorkspaceChecks(Engine e,Action<bool,string> check){
        string language=Words.English?"en":"zh";
        var menu=ToolMenu.All;
        check(menu.Select(x=>x.Id).OrderBy(x=>x).SequenceEqual(Computer.Names)&&
            menu.All(x=>!string.IsNullOrEmpty(x.Name)&&x.Name!=x.Id&&Computer.Required(x.Id)>=0)&&
            menu.Select(x=>x.Name).Distinct().Count()==menu.Length,"one localized action per computer tool "+language);
        var d=e.Desk;
        d.Select("电脑操作");await Task.Delay(180);d.UpdateLayout();
        var tools=Find<ComboBox>(d).Single(x=>x.Items.Contains(menu[0].Name));
        check(tools.Items.Cast<string>().SequenceEqual(menu.Where(t=>t.Group==0).Select(t=>t.Name)),"friendly action selector "+language);
        var b=new Browser(e){ShowActivated=false,ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.Manual,Left=-4000};
        try{
            b.Show();await Task.Delay(140);b.UpdateLayout();
            check(b.Background is SolidColorBrush brush&&brush.Color.A==255&&Find<TextBox>(b).Any(x=>x.IsVisible&&
                Equals(x.Tag,Words.English?"Search or enter an address":"输入网址或搜索内容")),"browser starts on an opaque search page "+language);
        }finally{b.Close();}
        if(Words.English)return;
        check(Browser.Resolve("miu.test/p?q=3").AbsoluteUri=="https://miu.test/p?q=3"&&
            Browser.Resolve("星空 湖面").Query=="?q="+Uri.EscapeDataString("星空 湖面"),"browser address and search");
        foreach(string value in new[]{"https://","file:///C:/local","javascript:alert(0)","https://user:password@miu.test"}){
            try{Browser.Resolve(value);throw new InvalidOperationException("invalid address accepted");}catch(IOException){}
        }
        check(true,"invalid and non-web addresses rejected");
        var range=new VideoOptions326(2.5,6,3);
        check(!Engine.MatchesRange("转录 00:00:00.000–00:00:03.000",range)&&Engine.MatchesRange("转录 00:00:02.500–00:00:05.000",range)
            &&!Engine.MatchesRange("转录 00:00:03.000–00:00:06.001",range),"transcripts respect the current clip");
        var cues=new List<MediaCue326>{new(.54,3.12,"MIU")};
        check(Desk.Transcript(cues,".srt").Contains("00:00:00,540 --> 00:00:03,120")&&
            Desk.Transcript(cues,".vtt").StartsWith("WEBVTT\n\n1\n00:00:00.540"),"SRT and WebVTT timestamps");
    }

    static void AttachmentChecks(string dir,Action<bool,string> check){
        var store=new Store(Path.Combine(dir,"prompt-settings"));
        var photo=new ModelFileGroup("image","海报.png");
        var clip=new ModelFileGroup("keyframes","动作.mp4");
        ReverseInstructions.Save(store,false,"图片指令\r\n第二行");
        ReverseInstructions.Save(store,true,"视频指令");
        store.Reload();
        string Request(string user,params ModelFileGroup[] groups)=>
            ReverseInstructions.Compose(store,user,ReverseInstructions.Target(user,groups));
        check(Request("反推一下",photo)=="图片指令\n第二行\n\n反推一下"&&
            Request("反推一下",clip)=="视频指令\n\n反推一下","image and video instructions independent after reload");
        check(Request("Write a storyboard",photo).StartsWith("视频指令")&&
            Request("写分镜",clip).StartsWith("视频指令")&&Request("图片提示词",photo,clip).StartsWith("图片指令"),
            "explicit storyboard and image requests override the media default");
        foreach(var user in new[]{"分析这张图片","这个视频的运镜和转场怎么样？","只分析，不要反推提示词","Reply promptly.","Describe this video without a prompt."})
            check(Request(user,photo,clip)==user,"ordinary question unchanged: "+user);
        check(Request("给我提示词",new ModelFileGroup("document","video.pdf"))=="给我提示词","no visual template on documents");
        string review="专业设计审查。目标：通用图像提示词。";
        check(Request(review,photo)==review,"workspace review ignores the name of the output adapter");
        ReverseInstructions.Save(store,false,null);store.Reload();
        check(ReverseInstructions.Current(store,false)==ReverseInstructions.Default(false)&&
            ReverseInstructions.Current(store,true)=="视频指令","reset only the selected instruction");

        var bmp=System.Windows.Media.Imaging.BitmapSource.Create(2,1,96,96,PixelFormats.Bgra32,null,
            new byte[]{30,20,210,0,240,90,50,0},8);
        var data=new DataObject(DataFormats.Bitmap,bmp);
        var fixedImage=ClipboardPicture.Read(data);
        var copy=new byte[8];
        new System.Windows.Media.Imaging.FormatConvertedBitmap(fixedImage,PixelFormats.Bgra32,null,0).CopyPixels(copy,8,0);
        check(copy.SequenceEqual(new byte[]{30,20,210,255,240,90,50,255}),"Win32 BGRX capture preserves color and gains opaque alpha");
        using var stream=new MemoryStream();
        var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));encoder.Save(stream);
        data.SetData("PNG",stream,false);
        ClipboardPicture.Read(data).CopyPixels(copy,8,0);
        check(copy[3]==0&&copy[7]==0,"explicit PNG keeps transparency even with an alternate bitmap");
        var reader=new MessageReader("",_=>{},false,true);
        string marked="# 标题\n\n**图像**\n\n---\n\n| 项 | 值 |\n|---|---|\n| 色 | 蓝 |";
        reader.SetContent(marked);var head=reader.Document.Blocks.FirstBlock;
        reader.SetContent(marked+"\n\n~~~prompt\n一轮月亮\n~~~");
        var shown=new System.Windows.Documents.TextRange(reader.Document.ContentStart,reader.Document.ContentEnd).Text;
        check(ReferenceEquals(head,reader.Document.Blocks.FirstBlock)&&reader.Document.Blocks.OfType<System.Windows.Documents.Table>().Count()==1&&
            shown.Contains("一轮月亮")&&!shown.Contains("---")&&!shown.Contains("**")&&!shown.Contains("~~~"),"live Markdown renders headings, tables and prompt text");
    }

    public static async Task Run(Engine e,string dir) {
        void Check(bool ok,string name){
            if(!ok)throw new InvalidOperationException(name);
            File.AppendAllText(Path.Combine(dir,"checks.txt"),"OK "+name+"\n");
        }
        AttachmentChecks(dir,Check);
        string copied="";
        var reader=new MessageReader("",s=>copied=s,false,true,e.Stickers);
        var win=new Window{Width=360,Height=300,Content=reader};
        win.Show();
        await Task.Delay(150);
        for(int i=0;i<100;i++){
            reader.SetContent("Text 🙂 [[sticker:miu-wink]] "+i);
            reader.UpdateLayout();
            if(i==0){
                await Task.Delay(250);
                reader.SelectAll();reader.CopySelection();
                Check(copied.Contains("Text")&&copied.Contains("miu-wink"),"copy selection with embedded sticker");
            }
            reader.SetContent("Next response");
        }
        win.Close();
        Check(!reader.CanUndo,"100 rendered sticker resets without serialization");
        Check(e.S.Bool("realtime3d"),"3D enabled on first run");
        Check(Desk.ResolveDark("跟随系统",0)&&!Desk.ResolveDark("跟随系统",1)&&Desk.ResolveDark("深色",1)&&!Desk.ResolveDark("浅色",0),"theme preference and both system modes");
        string path=@"C:\Program Files\我的宠物\MIU-AI-PET.exe";
        Check(LoginStart.Matches(LoginStart.Command(path),path)&&LoginStart.Matches("\""+path+"\"",path)&&!LoginStart.Matches(LoginStart.Command(path+"2"),path),"quoted Windows login command, migration and wrong executable");
        foreach(string suffix in new[]{"","/","/chat/completions","/responses","/models/"})
            Check(Models.Normalize("https://example.org/gateway/v1"+suffix).AbsoluteUri=="https://example.org/gateway/v1/","base path "+suffix);
        foreach(string invalid in new[]{"http://example.org","file:///x","https://key@example.com","https://example.com/?key=x","bad"}){
            bool rejected=false;
            try{Models.Normalize(invalid);}catch(InvalidOperationException){rejected=true;}
            Check(rejected,"reject "+invalid);
        }
        e.S.S["mute"]=true;e.S.S["game"]=false;
        var d=e.Desk;
        e.Visibility.SetMode(false);e.Visibility.Show(true);
        await Task.Delay(1600);
        Check(e.Pet.LiveFrame!=null,"rendering "+e.Pet.Mode+"  "+e.Pet.FPS.ToString("F1")+" Hz, "+e.Pet.PoseFPS.ToString("F1")+" poses/s");
        if(e.Pet.Accelerated){
            foreach(var pose in U.States){
                e.Pet.Set("sample",pose,25,1);
                await Task.Delay(490);
                var frame=e.Pet.LiveFrame;
                var enc=new System.Windows.Media.Imaging.PngBitmapEncoder();
                enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(frame));
                using var dest=File.Create(Path.Combine(dir,pose+".png"));enc.Save(dest);
            }
            Check(e.Pet.LiveFrame.PixelWidth>=256&&e.Pet.DisplayHz>0,"supersampling and live refresh detection "+e.Pet.LiveFrame.PixelWidth+" px, "+e.Pet.DisplayHz+" Hz, target "+e.S.Get("fps"));
            await LargePet(e,dir,Check);
            e.S.S["realtime3d"]=false;e.Pet.RendererPreference();await Task.Delay(420);
            Check(!e.Pet.Accelerated&&e.Pet.LiveFrame?.IsFrozen==true,"HD fallback");
            e.S.S["realtime3d"]=true;e.Pet.RendererPreference();await Task.Delay(400);
            Check(e.Pet.Accelerated&&!e.Pet.LiveFrame.IsFrozen,"restore GPU");
        }
        
        Check(e.AI.Access.Prompt==null&&!string.IsNullOrWhiteSpace(await e.PC.Run("system",new()))&&
            !string.IsNullOrWhiteSpace(await e.PC.Run("system",new())),"repeat computer checks without an approval window");
        int asks=0;e.AI.Access.Prompt=q=>{asks++;return Trust.Cancel;};
        e.Open("首页");
        async Task Snap(string page,string name){
            d.Select(page);await Task.Delay(310);d.UpdateLayout();
            d.Snapshot(Path.Combine(dir,name+".png"));
            var untranslated=Find<TextBlock>(d).Where(t=>t.IsVisible&&t.Text.Any(ch=>ch>0x4e00&&ch<0x9fff)).Select(t=>t.Text).Distinct();
            if(Words.English)File.AppendAllLines(Path.Combine(dir,"strings.txt"),untranslated);
        }
        async Task Toggle(string theme,string language){
            d.Select("设置");await Task.Delay(90);
            Find<Button>(d).First(x=>System.Windows.Automation.AutomationProperties.GetName(x)==Words.T(theme)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(100);
            Find<ComboBox>(d).First(c=>c.Items.Contains("English")).SelectedItem=language;
            await Task.Delay(140);
        }
        await Toggle("浅色","简体中文");
        await WorkspaceChecks(e,Check);
        d.Select("动画");await Task.Delay(180);
        await ChoiceChecks(d,dir,Check);
        var rates=Find<ComboBox>(d).Single(x=>x.Items.Contains("144")&&x.Items.Contains("160"));
        Check(rates.SelectedItem?.ToString()=="144"&&e.S.Int("sleep",0)==10,"defaults 144 fps and 10 minute idle timer");
        d.Snapshot(Path.Combine(dir,"animation.png"));
        var sizeField=Find<TextBox>(d).First(c=>System.Windows.Automation.AutomationProperties.GetName(c)=="尺寸百分比（40–500）");
        var apply=Find<Button>(d).First(c=>Equals(c.Content,"应用偏好"));
        int savedSize=e.S.Int("size",100);
        sizeField.Text="500%";
        apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Task.Delay(300);
        Check(e.S.Int("size",0)==500,"apply 500% from settings");
        sizeField.Text="abc";
        apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(e.S.Int("size",0)==500,"invalid size leaves preferences intact");
        sizeField.Text=savedSize.ToString();apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Task.Delay(300);
        await ShellChecks(e,dir,Check);
        await Snap("首页","home");
        if(e.Pet.Accelerated)Check(e.Pet.Portrait?.Source is System.Windows.Media.Imaging.BitmapSource live&&live.PixelWidth>=256,"live home portrait independent of desktop surface");
        await Snap("设置","settings");
        await Snap("关于","about");
        Check(Find<TextBlock>(d).Any(t=>t.Text=="0399199@gmail.com")&&Find<TextBlock>(d).Any(t=>t.Text=="© 2026 EVEING"),"EVEING credit and public email");
        var checkRelease=Find<Button>(d).First(b=>Equals(b.Content,"检查更新"));
        var realQuery=d.QueryRelease;
        try{
            Check(Find<TextBlock>(d).Any(t=>t.Text=="github.com/"+GitHubRelease.Repo),"official GitHub repository visible");
            var pending=new TaskCompletionSource<GitHubRelease>();
            int queries=0;
            d.QueryRelease=()=>{queries++;return pending.Task;};
            checkRelease.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            checkRelease.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(!checkRelease.IsEnabled&&queries==1,"only one update request in flight");
            pending.SetResult(GitHubRelease.Parse("{\"schema\":1,\"platform\":\"windows\",\"stable\":null}"));
            await Task.Delay(60);d.UpdateLayout();
            Check(checkRelease.IsEnabled&&Find<TextBlock>(d).Any(t=>t.IsVisible&&t.Text.StartsWith("检查于 ")),"check completion time visible");
            Check(Find<TextBlock>(d).Any(t=>t.IsVisible&&t.Text.Contains("暂未发布 Windows 正式版")),"empty public update channel");
            d.QueryRelease=()=>Task.FromResult(new GitHubRelease(Version.Parse(Program.Version),"",""));
            checkRelease.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));d.UpdateLayout();
            Check(Find<TextBlock>(d).Any(t=>t.IsVisible&&t.Text=="当前已是最新版本。"),"same version is current");
            var next=GitHubRelease.Parse("{\"schema\":1,\"platform\":\"windows\",\"stable\":{\"version\":\"0.10.0\"}}");
            Check(next.IsNewer&&next.DownloadUrl(false).EndsWith("windows-v0.10.0/MIU-AI-PET-V0.10.0-Setup-x64.exe")&&
                next.DownloadUrl(true).EndsWith("windows-v0.10.0/MIU-AI-PET-V0.10.0-Portable-x64.zip"),"numeric update order and Windows package links");
            d.QueryRelease=()=>Task.FromResult(new GitHubRelease(new Version(0,8,2),"改进桌面动画","Smooth desktop animations"));
            checkRelease.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));d.UpdateLayout();
            Check(Find<TextBlock>(d).Any(t=>t.IsVisible&&t.Text.Contains("发现新版本")),"newer Windows stable release");
            d.QueryRelease=()=>Task.FromException<GitHubRelease>(new System.Text.Json.JsonException());
            checkRelease.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));d.UpdateLayout();
            Check(Find<TextBlock>(d).Any(t=>t.IsVisible&&t.Text.Contains("更新信息格式异常"))&&
                !Find<TextBlock>(d).Any(t=>t.IsVisible&&t.Text.StartsWith("检查于 ")),"invalid update removes previous success");
            d.QueryRelease=()=>Task.FromException<GitHubRelease>(new System.Net.Http.HttpRequestException());
            checkRelease.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));d.UpdateLayout();
            Check(Find<TextBlock>(d).Any(t=>t.IsVisible&&t.Text.Contains("暂时无法连接 GitHub")),"offline does not claim up to date");
        }finally{d.QueryRelease=realQuery;}
        d.Snapshot(Path.Combine(dir,"about-update.png"));
        await Snap("模型","provider");
        var provider=Find<ComboBox>(d).First(c=>c.Items.Contains("自定义"));provider.SelectedItem="APINebula";
        var url=Find<TextBox>(d).First(c=>System.Windows.Automation.AutomationProperties.GetName(c)=="API Base URL");
        Check(url.Text=="https://api.apinebula.org/v1","APINebula preset");
        provider.SelectedItem="自定义";url.Text="http://127.0.0.1:18765/custom/v1/chat/completions";
        Find<Button>(d).First(b=>Equals(b.Content,"保存本机配置")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(e.S.Get("base")=="http://127.0.0.1:18765/custom/v1"&&e.S.Get("provider")=="自定义","custom URL saved");
        e.Books.Add("user","今天的拍摄安排好了吗？");
        e.Books.Add("assistant","已经准备好了。先拍清晨的街道，再去江边等日落。 ✨\n[[sticker:miu-wink]]");
        e.Dispatch("bubble");await Task.Delay(450);
        bool animated=BubbleMotion.Enabled;
        var chat=e.bubble;chat.Dismiss();
        await Task.Delay(260);
        Check(!chat.IsVisible,"animated dismissal reaches hidden state");
        chat.ShowNear();
        Check(!animated||chat.ShellScale.HasAnimatedProperties,"spring animation attached on reopen");
        await Task.Delay(85);chat.Dismiss();await Task.Delay(55);chat.ShowNear();await Task.Delay(560);
        Check(chat.IsVisible&&!chat.Dismissing&&chat.ShellScale.ScaleX==1&&chat.ShellScale.ScaleY==1,"rapid reversal keeps conversation visible and settles exactly");
        if(e.Pet.Accelerated)Check(e.Pet.Portrait?.Source is System.Windows.Media.Imaging.BitmapSource,"live chat portrait");
        e.bubble.SavePreview(Path.Combine(dir,"bubble.png"));e.bubble.Draft.Text="Keep me";
        await Snap("聊天","chat");
        Check(Find<MessageReader>(d).Any(x=>x.IsVisible&&x.Parent is Border {ActualWidth:>70 and <250}),"short user message fits its bubble");
        Find<Button>(d).First(b=>AutomationProperties.GetName(b)=="思考强度").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Task.Delay(270);d.UpdateLayout();
        var effort=Find<EffortSlider>(d).Single(x=>x.IsVisible);
        Check(effort.Value==4,"new chat starts at maximum reasoning");
        effort.Value=2;
        await Snap("模型","reasoning-settings");
        var settingsEffort=Find<EffortSlider>(d).Single(x=>x.IsVisible);
        Check(settingsEffort.Value==2&&e.S.Get("effort")=="medium","chat and settings share the same effort");
        settingsEffort.Value=4;
        var saved=System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(e.S.Config,"settings.json")));
        Check(saved?["effort"]?.ToString()=="max","settings slider persists the chosen level");
        await Toggle("深色","English");
        Check(Words.English&&e.S.Get("language")=="en-US"&&e.S.Get("theme")=="深色"&&e.bubble.Draft.Text=="Keep me","language, theme, bubble draft");
        e.bubble.SavePreview(Path.Combine(dir,"bubble-dark.png"));e.bubble.Draft.Clear();e.bubble.Hide();
        d.Width=960;d.Height=640;
        await WorkspaceChecks(e,Check);
        await Snap("首页","home-dark");
        await Snap("关于","about-dark");
        await Snap("设置","settings-dark");
        await Snap("模型","provider-dark");
        await Snap("聊天","chat-dark");
        await Snap("执行日志","logs-dark");
        Check(Find<TextBox>(d).Any(b=>Equals(b.Tag,"Find chats")),"English log search placeholder");
        foreach(string n in new[]{"人设","记忆","动画","声音","表情包","人格调节","主动互动","活动","快捷键","存储","迁移","高级","关于","用量与预算","文件","附件分析","创作与提示词","视频分析","屏幕视觉","电脑操作","Codex"}){
            d.Select(n);await Task.Delay(90);d.UpdateLayout();
            File.AppendAllLines(Path.Combine(dir,"strings.txt"),Find<TextBlock>(d).Where(t=>t.IsVisible&&t.Text.Any(ch=>ch>0x4e00&&ch<0x9fff)).Select(t=>t.Text).Distinct());
        }
        var dummy=new TextBox();
        var stickers=new StickerPicker(e.Stickers,d,dummy);stickers.Show();await Task.Delay(240);
        var pickerFind=Find<TextBox>(stickers).First();
        pickerFind.Text="wink";await Task.Delay(90);
        Check(Find<TextBlock>(stickers).Any(b=>b.Text=="Wink"),"English sticker search");
        Find<Button>(stickers).First(b=>Equals(b.Content,"Emoji")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        pickerFind.Text="coffee";await Task.Delay(90);
        Check(Find<Button>(stickers).Any(b=>b.IsVisible&&Equals(b.ToolTip,"Coffee break")),"English emoji search");
        stickers.Close();
        var menu=new CompanionMenu327(e,false);menu.Show();await Task.Delay(140);
        if(menu.IsVisible)menu.Snap(Path.Combine(dir,"menu-dark.png"));
        menu.Close();
        Check(asks==0,"no permission windows on navigation");
        await Toggle("跟随系统","简体中文");
        Check(!Words.English&&e.S.Get("theme")=="跟随系统","restore system theme and Chinese");
        await CopyChecks(e,dir,Check);
        await Network(e,dir,Check);
        Check(asks==0,"zero chat authorization prompts including retry and fallback");
        File.WriteAllText(Path.Combine(dir,"pass.txt"),"PASS");
    }
    static async Task CopyChecks(Engine e,string dir,Action<bool,string> check){
        string prev=e.Books.Session,session=U.Id(),clip="";
        var sink=ChatCopy.Write;
        var d=e.Desk;
        var bubble=e.bubble;
        const string prompt="清晨的海边，银白色机器人悬在浪花上方。\n镜头缓慢推进，柔和的逆光，浅景深。";
        const string question="帮我写一段海边日出的拍摄提示词。";
        const string raw="## 海边日出\n\n```prompt\n"+prompt+"\n```";
        const string md="# 分镜\n\n- 日出\n- 近景\n\n```txt\n镜头 01\n```";
        Button Copy(DependencyObject scope,string label)=>Find<Button>(scope).LastOrDefault(b=>b.IsVisible&&Equals(b.Content,label))??throw new InvalidOperationException("Missing "+label+" in "+scope.GetType().Name);
        void Click(DependencyObject scope,string label)=>Copy(scope,label).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        try {
            ChatCopy.Write=text=>clip=text;
            d.Select("关于");await Task.Delay(200);
            Find<Button>(d).First(b=>Equals(b.Content,"复制邮箱")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            check(clip=="0399199@gmail.com","copy public studio email");
            e.Books.Session=session;
            e.Books.Add("user",question);e.Books.Add("assistant",raw);
            d.Width=1080;d.Height=750;
            d.Select("首页");await Task.Delay(175);
            var invitation=d.ComposerHint;
            d.Select("聊天");bubble.ShowNear();await Task.Delay(550);
            d.UpdateLayout();bubble.UpdateLayout();
            var draft=Find<TextBox>(d).Single(x=>AutomationProperties.GetName(x)=="消息草稿");
            check(Equals(draft.Tag,invitation)&&Equals(bubble.Draft.Tag,invitation),"home, chat and floating composer share a prompt");
            check(draft.ContextMenu?.Items.OfType<MenuItem>().Count(i=>i.CommandTarget==draft&&i.Icon!=null)==6,"six routed editor menu actions");
            var pair=Find<DewBubble>(d).Where(x=>x.IsVisible).ToArray();
            check(pair.Length==2&&pair.All(x=>x.Child is MessageReader)&&pair[0].ActualWidth<pair[1].ActualWidth,"glass bubbles adapt to prompt and Markdown reply");
            e.Books.RenameConversation(session,"海边分镜 · MIU");
            e.Books.PinConversation(session,true);
            var reopened=new Books(e.S);
            check(reopened.History("海边分镜").First()[0]==session&&reopened.History("").First()[3]!="0"&&
                reopened.Messages().Any(x=>x[1]==question),"persistent pin and searchable name leave transcript intact");
            e.Books.PinConversation(session,false);
            check(e.Books.History("海边分镜").First()[3]=="0","unpin restores chronological ordering");
            if(!bubble.Expanded)bubble.ExpandButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(450);
            d.Snapshot(Path.Combine(dir,"copy-chat.png"));
            bubble.SavePreview(Path.Combine(dir,"copy-bubble.png"));
            foreach(var window in new Window[]{d,bubble}){
                Click(window,"复制");check(clip==question,window.GetType().Name+" copy my message");
                Click(window,"复制回复");check(clip==raw,window.GetType().Name+" copy original Markdown");
                Click(window,"复制提示词");check(clip==prompt,window.GetType().Name+" copy prompt without fences or heading");
                var reader=Find<MessageReader>(window).Single(x=>x.IsVisible&&x.Document.Blocks.OfType<System.Windows.Documents.BlockUIContainer>().Any());
                var run=(System.Windows.Documents.Run)((System.Windows.Documents.Paragraph)reader.Document.Blocks.LastBlock).Inlines.FirstInline;
                reader.Selection.Select(run.ContentStart.GetPositionAtOffset(3),run.ContentStart.GetPositionAtOffset(5));
                System.Windows.Input.ApplicationCommands.Copy.Execute(null,reader);
                check(clip=="海边",window.GetType().Name+" selection via Copy command");
                check(reader.ContextMenu.Items.OfType<MenuItem>().Any(i=>Equals(i.Header,"另存为 Markdown…")),"single reply .md menu");
            }
            if(bubble.Expanded)bubble.ExpandButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            bubble.Hide();
            e.Books.Add("user","再给我一个 Markdown 文件。");
            e.Books.Add("assistant","~~~~markdown\n"+md+"\n~~~~");
            d.Select("聊天");await Task.Delay(380);d.UpdateLayout();
            Click(d,"复制 Markdown");check(clip==md,"nested Markdown, inner fence preserved");
            d.Snapshot(Path.Combine(dir,"copy-md.png"));
            check(MarkdownV4.DocumentText("~~~~markdown\n"+md+"\n~~~~")==md&&MarkdownV4.DocumentText(raw)==raw,"Markdown file strips only a standalone md wrapper");
            string longPrompt=new string('光',MarkdownV4.DisplayLimit+12)+"·END";
            var longReader=new MessageReader("~~~prompt\n"+longPrompt+"\n~~~",text=>clip=text);
            var header=(System.Windows.Documents.BlockUIContainer)longReader.Document.Blocks.FirstBlock;
            var panel=(DockPanel)((Border)header.Child).Child;
            panel.Children.OfType<Button>().First().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            check(clip==longPrompt,"long prompt copies its complete text past the preview limit");
            for(int n=0;n<101;n++)e.Books.Add(n%2==0?"user":"assistant","round-"+n);
            Click(d,"复制会话");
            for(int i=0;i<60&&!clip.Contains("round-100");i++)await Task.Delay(30);
            check(clip.Contains(question)&&clip.Contains(raw)&&clip.Contains(md)&&clip.Contains("round-100")&&!clip.Contains("今天的拍摄安排")&&!clip.Contains("stream 1"),"whole conversation, 105 messages, isolated across sessions");
            string path=Path.Combine(dir,"conversation.md");
            Desk.ExportSession(e.Books,session,path);
            check(File.ReadAllText(path)==clip,"Markdown export matches conversation copy");
            int retries=0;
            ChatCopy.Write=t=>{
                if(retries++==0)throw new System.Runtime.InteropServices.COMException("busy",unchecked((int)0x800401D0));
                clip=t;
            };
            ChatCopy.Text("old",_=>{});ChatCopy.Text("new",_=>{});await Task.Delay(180);
            check(clip=="new"&&retries==2,"a delayed clipboard write cannot replace a newer copy");
        }finally{
            ChatCopy.Write=sink;bubble.Hide();e.Books.Session=prev;
        }
    }
    static async Task Network(Engine e,string dir,Action<bool,string> check){
        using var server=new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback,0);server.Start();
        using var timeout=new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(60));
        var token=timeout.Token;
        e.S.S["base"]="http://127.0.0.1:"+((System.Net.IPEndPoint)server.LocalEndpoint).Port+"/gateway/v1";
        e.S.S["chat"]="test";e.S.S["api"]="自动";e.S.S["retry"]=1;e.S.S["timeout"]=Environment.GetEnvironmentVariable("MIU_QA_PREVIEW")=="1"?25:6;
        var paths=new List<string>();
        var first=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cut=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var worker=Task.Run(async ()=>{
            for(int i=0;i<29;i++){
                using var c=await server.AcceptTcpClientAsync(token);using var stream=c.GetStream();
                using var read=new StreamReader(stream,System.Text.Encoding.ASCII,leaveOpen:true);
                string line=await read.ReadLineAsync(token);paths.Add(line.Split(' ')[1]);
                int length=0;
                while((line=await read.ReadLineAsync(token))?.Length>0)
                    if(line.StartsWith("Content-Length:",StringComparison.OrdinalIgnoreCase))length=int.Parse(line.Split(':')[1]);
                if(length>0)await read.ReadBlockAsync(new char[length],token);
                if(i==0)await first.Task.WaitAsync(token);
                if(i==24||i==25){
                    string partial=i==24?"":"data: {\"choices\":[{\"delta\":{\"content\":\"partial\"}}]}\n\n";
                    await stream.WriteAsync(System.Text.Encoding.UTF8.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/event-stream\r\nConnection: close\r\n\r\n"+partial),token);
                    if(i==24)cut.SetResult();
                    try{await stream.ReadAsync(new byte[1],token);}catch(IOException){}
                    continue;
                }
                if(i==27){
                    await stream.WriteAsync(System.Text.Encoding.UTF8.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nConnection: close\r\n\r\n{\"data\":[{\"id\":\"test\"}]}"),token);
                    continue;
                }
                string status=i==0?"404 Not Found":i==1?"429 Too Many Requests":"200 OK";
                string data=i==3?"data: {invalid}\n\n":i==4?"":paths.Last().EndsWith("responses")?
                    "data: {\"type\":\"response.output_text.delta\",\"delta\":\"OK 🙂 [[sticker:miu-wink]]\"}\n\ndata: {\"type\":\"response.completed\"}\n\n":
                    "data: {\"choices\":[{\"delta\":{\"content\":\"OK 🙂 [[sticker:miu-wink]]\"}}]}\n\ndata: [DONE]\n\n";
                if(i==2)data=data.Replace("OK 🙂 [[sticker:miu-wink]]","试试把晚霞装进玻璃杯里。");
                byte[] bytes=System.Text.Encoding.UTF8.GetBytes("HTTP/1.1 "+status+"\r\nContent-Type: text/event-stream\r\nConnection: close\r\n\r\n"+data);
                await stream.WriteAsync(bytes,token);
            }
        },token);
        e.S.S["theme"]="浅色";e.Desk.ApplyThemeTest();
        e.Books.Session=U.Id();e.Open("聊天");e.Dispatch("bubble");await Task.Delay(200);
        var dotCounts=new List<int>();
        var chip=Find<ThinkingIndicator>(e.bubble).Single();
        var slots=Find<TextBlock>(chip).Where(t=>t.Text=="·").ToArray();
        double chipWidth=0;
        bool preview=Environment.GetEnvironmentVariable("MIU_QA_PREVIEW")=="1";
        async Task Capture(string name,int frames){
            var clock=System.Diagnostics.Stopwatch.StartNew();
            for(int j=0;j<frames;j++){
                int delay=(int)Math.Round(j*1000/30d-clock.Elapsed.TotalMilliseconds);
                if(delay>0)await Task.Delay(delay);
                if(name is "light" or "night"){
                    int count=slots.Count(t=>t.Opacity>.5);
                    if(count!=dotCounts.LastOrDefault(-1))dotCounts.Add(count);
                    if(!chip.IsVisible||!e.WaitingForReply)throw new InvalidOperationException("Response ended before capture");
                    if(Math.Abs(chip.ActualWidth-chipWidth)>.1)throw new InvalidOperationException($"Thinking changed width {chipWidth} to {chip.ActualWidth}");
                }
                e.bubble.SavePreview(Path.Combine(dir,$"{name}-{j:000}.png"));
            }
        }
        if(preview){
            e.bubble.Hide();e.bubble.SetReply("我在。想聊聊，还是一起看看正在做的项目？",true);await Task.Delay(180);e.bubble.ShowNear();await Capture("open",29);
        }
        for(int i=0;i<22;i++){
            var request=e.Chat(i==0?"今天有什么拍摄灵感？":"stream "+i,composerSend:true);
            if(i==0){
                if(preview)await Capture("send",19);else await Task.Delay(350);
                var matrix=Find<ThinkingIndicator>(e.Desk).Single();
                check(matrix.IsVisible&&Find<ThinkingIndicator>(e.bubble).Single().IsVisible,"both thinking indicators visible before first token");
                e.Desk.Snapshot(Path.Combine(dir,"thinking-chat.png"));
                e.bubble.SavePreview(Path.Combine(dir,"thinking-bubble.png"));
                chipWidth=chip.ActualWidth;
                bool EnglishIndicator(ThinkingIndicator x)=>Find<TextBlock>(x).Any(t=>t.Text=="Thinking")&&Find<TextBlock>(x).Count(t=>t.Text=="·")==4;
                check(EnglishIndicator(matrix)&&EnglishIndicator(chip),"English Thinking and four middle dots in Chinese UI");
                var light=chip.Background;
                var primary=Find<Button>(e.bubble).Single(b=>b.Style==e.bubble.FindResource("primaryBtn"));
                var day=primary.Background;
                bool Seamless()=>Find<Border>(primary).All(b=>b.BorderThickness==new Thickness(0))&&
                    (SystemParameters.HighContrast||primary.Background is LinearGradientBrush);
                check(primary.IsEnabled&&Seamless(),"stop button uses borderless glass");
                if(preview)await Capture("light",84);
                e.S.S["theme"]="深色";e.Desk.ApplyThemeTest();await Task.Delay(620);
                var night=Find<ThinkingIndicator>(e.Desk).Single();
                check(!matrix.Running&&night.IsVisible&&chip.IsVisible&&EnglishIndicator(night)&&
                      light!=chip.Background&&night.Background==chip.Background,"live theme change, both Thinking surfaces follow, stale loop stopped");
                e.Desk.Snapshot(Path.Combine(dir,"thinking-chat-dark.png"));
                e.bubble.SavePreview(Path.Combine(dir,"thinking-bubble-dark.png"));
                check(Seamless()&&(SystemParameters.HighContrast||day!=primary.Background),"stop button follows live theme without a seam");
                if(preview){
                    await Capture("night",72);
                    File.WriteAllText(Path.Combine(dir,"dots.txt"),string.Join(",",dotCounts));
                    check(!BubbleMotion.Enabled||string.Join(",",dotCounts).Contains("0,1,2,3,4,0"),"four dot loop in order, fixed chip width");
                }
                e.S.S["theme"]="浅色";e.Desk.ApplyThemeTest();await Task.Delay(250);
                first.SetResult();
                check(!BubbleMotion.Enabled||matrix.Frames>1,"thinking matrix renders multiple frames");
            }
            await request.WaitAsync(token);
            if(i==0&&preview){
                await Capture("receive",45);
                e.bubble.Dismiss();await Capture("exit",5);await Task.Delay(200);e.bubble.ShowNear();
            }
            if(i is 1 or 2)check(e.Partial.Length>0&&!e.Busy,"invalid or empty stream recovered "+i);
            else if(!e.Books.Messages(1).Last()[1].Contains(i==0?"晚霞":"OK"))throw new Exception("stream "+i+" "+e.Partial);
            await Task.Delay(85);
            if(Find<ThinkingIndicator>(e.Desk).Concat(Find<ThinkingIndicator>(e.bubble)).Any(x=>x.Running||x.IsVisible))throw new Exception("thinking animation still active");
        }
        e.S.S["api"]="Chat Completions";
        for(int i=0;i<2;i++){
            var hanging=e.Chat("stop "+i,composerSend:true);
            if(i==0)await cut.Task.WaitAsync(token);
            else while(!e.Partial.Contains("partial")&&!hanging.IsCompleted)await Task.Delay(15,token);
            check(e.Busy&&e.WaitingForReply==(i==0),"active before cancellation "+i);
            e.ChatCancel.Cancel();await hanging.WaitAsync(token);
            check(!e.Busy&&!e.WaitingForReply&&!Find<ThinkingIndicator>(e.Desk).Any(x=>x.Running),"cancel releases composer "+i);
        }
        await e.Chat("recovery",composerSend:true).WaitAsync(token);
        check(e.Books.Messages(1).Last()[1].Contains("OK"),"immediate next reply after cancellation");
        var ids=await e.AI.List(token);
        check(ids.SequenceEqual(new[]{"test"})&&paths.Last().EndsWith("/models"),"custom catalog");
        string probe=await e.AI.Talk(Models.ProbeText,"chat",null,token,null,true);
        check(probe.Contains("OK"),"built-in probe");
        await worker;
        check(paths.Count==29&&paths[0]!=paths[1]&&paths[1]==paths[2]&&paths.All(x=>x.StartsWith("/gateway/v1/")),"29 loopback HTTP requests, preserved prefix, 404 switch, 429 retry, 20 successful streams");
    }
}
