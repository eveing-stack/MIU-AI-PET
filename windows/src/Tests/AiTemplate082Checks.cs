using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Automation;

namespace Miu;

static partial class Release082Checks
{
    static async Task AiTemplate(Engine e,string dir)
    {
        var b=e.Books;var d=e.Desk;
        var saved=b.SaveMemory("我喜欢拍星空。").Value;b.FlagMemory(saved,false,true);
        const string reply="""
            这是可以带给 MIU 的内容。
            ~~~json
            {"persona":"你是我温和、简洁的桌面伙伴。给设计建议时先用中文讲清重点，再列出可选方案。","memories":["我喜欢拍星空。","我会用 Blender 做三维动画。","我喜欢在清晨整理当天的计划。","我会用 Blender 做三维动画。","我喜欢小猫和蓝色。","密码是一个测试值","mail@example.org"]}
            ~~~
            """;
        var response=AiMemory082.Parse(reply,b,e.S.Prompt);
        var fenced=AiMemory082.Parse("{\"persona\":\"~~~prompt\\n你先说结论。\\n~~~\",\"memories\":[]}",b,e.S.Prompt);
        Check(fenced.Persona=="你先说结论。","Remove a plain prompt fence inside persona");
        Check(response.Blocked==2&&response.Duplicates==2&&response.Memories.Count==3,"Exclude secrets and duplicates without changing locked memory");
        AiMemory082 Read(string json)=>AiMemory082.Parse(json,b,e.S.Prompt);
        var mixed=Read("""
            {"source":"sample","persona":null,"memories":["我用铅笔打草稿。",{"text":"我用蓝色做标记。","source":"chat"},{"content":"我用纸卡写提纲。"},{"body":"我用蓝色做标记。"},{"note":"unknown"},null,3,"无","暂无可靠信息","N/A","[虚构示例] 这不是事实。","mail@example.org"]}
            """);
        Check(mixed.Persona==""&&mixed.Memories.Count==3&&mixed.Duplicates==1&&mixed.Blocked==1&&mixed.Empty==5&&mixed.Unsupported==2,
            "Mixed objects, metadata, null profile and placeholders preserve valid text");
        Check(Read("""{"persona":null,"memories":[]}""").Memories.Count==0,"Null profile and empty memories");
        Check(Read("""{"persona":"先说重点。"}""").Persona=="先说重点。","Profile only");
        Check(Read("""[{"memory":"我爱做手账。"},{"fact":"我喜欢字帖。"}]""").Memories.Count==2,"Object array");
        Check(Read("""{"memories":[{"text":"A","content":"B"},"我用短句。"]}""").Unsupported==1,"Skip ambiguous wrappers");
        var paths=Read("""{"memories":["我的示例路径是 D:\\Demo\\Paper","C:\new\test","我用铅笔。"]}""");
        Check(paths.Paths==1&&paths.Memories.SequenceEqual(new[]{@"我的示例路径是 D:\Demo\Paper","我用铅笔。"}),"Keep escaped paths exactly and flag ambiguous control escapes");
        bool hint=false;
        try{Read("""{"memories":["D:\Projects\Paper"]}""");}catch(InvalidDataException ex){hint=ex.Message.Contains("Windows");}
        Check(hint,"Precise Windows path repair hint");
        foreach(var invalid in new[]{"", "{}", "{broken", """{"memories":["A"],"memories":["B"]}""",new string('x',260000)}){
            bool rejected=false;try{Read(invalid);}catch(InvalidDataException){rejected=true;}
            Check(rejected,"Reject ambiguous or malformed AI response");
        }
        string old=e.S.Prompt;
        d.Select("记忆");await Task.Delay(230);Press(Find<Button>(d,"从 AI 导入"));
        await Capture(d,dir,"ai-import");
        var prior=ChatCopy.Write;string copy="";
        try{ChatCopy.Write=t=>copy=t;Press(Find<Button>(d,"复制模板"));await Task.Delay(80);}
        finally{ChatCopy.Write=prior;}
        Check(copy==AiMemory082.Template&&copy.Contains("## 概览")&&copy.Contains("自然段")&&!copy.Contains("我喜欢拍星空"),"Only static template is copied");
        File.WriteAllText(Path.Combine(dir,"MIU-记忆导入模板.txt"),copy);
        Find<TextBox>(d,"AI 返回的内容").Text="{\"persona\":\"\",\"memories\":[]}";Press(Find<Button>(d,"预览并选择"));
        Check(Nodes<TextBlock>(d).Any(x=>x.Text.Contains("长期保留的偏好"))&&b.MemoryItems().Count==1,"Useful next step for an empty AI answer");
        var input=Find<TextBox>(d,"AI 返回的内容");
        input.Text="""{"memories":["C:\Projects\Demo"]}""";Press(Find<Button>(d,"预览并选择"));
        Check(Nodes<TextBlock>(d).Any(x=>x.Text.Contains("Windows")),"Path warning stays on paste screen");
        await Capture(d,dir,"ai-path");
        input.Text="""{"persona":"先说结论。","memories":["无","暂无可靠信息"]}""";Press(Find<Button>(d,"预览并选择"));
        Check(!Find<Button>(d,"确认导入").IsEnabled&&Nodes<TextBlock>(d).Any(x=>x.Text.Contains("只有人设")),"Persona only is explicit and opt-in");
        await Capture(d,dir,"ai-persona");
        Press(Find<Button>(d,"返回"));
        input.Text=System.Text.Json.JsonSerializer.Serialize(new{memories=Enumerable.Range(1,24).Select(i=>$"测试用的合成偏好，第 {i} 条。")});
        Press(Find<Button>(d,"预览并选择"));await Task.Delay(90);
        var first=Find<TextBox>(d,"编辑记忆 1");
        var list=Nodes<ScrollViewer>(d).Single(x=>x.Content is StackPanel&&Nodes<TextBox>(x).Contains(first));
        var host=Nodes<ScrollViewer>(first).First();
        async Task Wheel(int delta){
            var evt=new MouseWheelEventArgs(Mouse.PrimaryDevice,Environment.TickCount,delta){RoutedEvent=Mouse.PreviewMouseWheelEvent};
            host.RaiseEvent(evt);
            if(!evt.Handled){evt.RoutedEvent=Mouse.MouseWheelEvent;host.RaiseEvent(evt);}
            await Task.Delay(75);
        }
        Check(list.ScrollableHeight>0&&host.ScrollableHeight==0,"Long AI review with a short editor");
        await Wheel(-120);
        Check(list.VerticalOffset>0,"Wheel over a short memory reaches its parent list");
        list.ScrollToTop();first.Text=string.Join("\n",Enumerable.Repeat("多行合成测试",17));first.ScrollToHome();
        await Task.Delay(80);await Wheel(-120);
        Check(first.VerticalOffset>0&&list.VerticalOffset==0,"Multiline memory scrolls internally first");
        first.ScrollToEnd();await Task.Delay(80);await Wheel(-120);
        Check(list.VerticalOffset>0&&b.MemoryItems().Count==1,"Editor boundary passes wheel to list without importing");
        await Capture(d,dir,"ai-scroll");
        Press(Find<Button>(d,"返回"));input.Text=reply;Press(Find<Button>(d,"预览并选择"));
        await Capture(d,dir,"ai-review");
        var profile=Nodes<CheckBox>(d).Single(x=>x.Content?.ToString()=="追加人设提示词");
        Check(profile.IsChecked==false&&b.MemoryItems().Count==1&&e.S.Prompt==old,"Preview changes nothing and persona is opt-in");
        profile.IsChecked=true;Find<CheckBox>(d,"我喜欢小猫和蓝色。").IsChecked=false;
        var editor=Find<TextBox>(d,"编辑记忆 2");
        editor.Text="我更喜欢在清晨写计划。";
        Check(b.MemoryItems().Count==1,"Edits remain local before confirmation");
        Press(Find<Button>(d,"确认导入"));await Capture(d,dir,"ai-done");
        Check(b.MemoryItems("清晨写计划").Count==1&&b.MemoryItems("清晨整理").Count==0,"Only edited text was saved");
        Check(e.S.Prompt==old.TrimEnd()+"\n\n"+response.Persona&&File.ReadAllText(Path.Combine(e.S.Config,"system-prompt.txt"))==e.S.Prompt,"Append profile without losing prior prompt");
        Check(b.MemoryItems().Count(x=>x.Source=="ai")==2&&b.MemoryItems().Single(x=>x.Id==saved).Locked&&b.MemoryItems("小猫").Count==0,"Selective import with provenance");
        var same=AiMemory082.Parse(reply,b,e.S.Prompt);
        Check(same.Persona==""&&same.Memories.Count==2,"Reimport excludes persona and memories");
        var prev=e.S.Prompt;
        try{b.ImportAi082("新内容",new[]{"正常条目","验证码是123456"});}catch(InvalidDataException){}
        Check(b.MemoryItems("正常条目").Count==0&&prev==e.S.Prompt,"No partial commit for sensitive batch");
        Words.English=true;e.S.S["language"]="en-US";e.S.S["theme"]="深色";d.Width=994;d.Height=666;d.ApplyThemeTest();
        await Task.Delay(300);Press(Find<Button>(d,"Import from AI"));await Capture(d,dir,"ai-english");
        File.WriteAllText(Path.Combine(dir,"MIU-memory-template.txt"),AiMemory082.Template);
        Press(Find<Button>(d,"Close"));
        Words.English=false;e.S.S["language"]="zh-CN";e.S.S["theme"]="跟随系统";d.Width=1280;d.Height=840;d.ApplyThemeTest();
    }
}
