using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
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
        foreach(var invalid in new[]{"", "{}", "{broken", "{\"persona\":null,\"memories\":[]}", "{\"persona\":\"\",\"memories\":[{}]}",new string('x',260000)}){
            bool rejected=false;try{AiMemory082.Parse(invalid,b,e.S.Prompt);}catch(InvalidDataException){rejected=true;}
            Check(rejected,"Reject malformed AI response");
        }
        string old=e.S.Prompt;
        d.Select("记忆");await Task.Delay(230);Press(Find<Button>(d,"从 AI 导入"));
        await Capture(d,dir,"ai-import");
        var prior=ChatCopy.Write;string copy="";
        try{ChatCopy.Write=t=>copy=t;Press(Find<Button>(d,"复制模板"));await Task.Delay(80);}
        finally{ChatCopy.Write=prior;}
        Check(copy==AiMemory082.Template&&copy.Contains("memories")&&!copy.Contains("我喜欢拍星空"),"Only static template is copied");
        File.WriteAllText(Path.Combine(dir,"MIU-记忆导入模板.txt"),copy);
        Find<TextBox>(d,"AI 返回的内容").Text="{\"persona\":\"\",\"memories\":[]}";Press(Find<Button>(d,"预览并选择"));
        Check(Nodes<TextBlock>(d).Any(x=>x.Text.Contains("长期保留的偏好"))&&b.MemoryItems().Count==1,"Useful next step for an empty AI answer");
        Find<TextBox>(d,"AI 返回的内容").Text=reply;Press(Find<Button>(d,"预览并选择"));
        await Capture(d,dir,"ai-review");
        var profile=Nodes<CheckBox>(d).Single(x=>x.Content?.ToString()=="追加人设提示词");
        Check(profile.IsChecked==false&&b.MemoryItems().Count==1&&e.S.Prompt==old,"Preview changes nothing and persona is opt-in");
        profile.IsChecked=true;Find<CheckBox>(d,"我喜欢小猫和蓝色。").IsChecked=false;
        Press(Find<Button>(d,"确认导入"));await Capture(d,dir,"ai-done");
        Check(e.S.Prompt==old.TrimEnd()+"\n\n"+response.Persona&&File.ReadAllText(Path.Combine(e.S.Config,"system-prompt.txt"))==e.S.Prompt,"Append profile without losing prior prompt");
        Check(b.MemoryItems().Count(x=>x.Source=="ai")==2&&b.MemoryItems().Single(x=>x.Id==saved).Locked&&b.MemoryItems("小猫").Count==0,"Selective import with provenance");
        var same=AiMemory082.Parse(reply,b,e.S.Prompt);
        Check(same.Persona==""&&same.Memories.Count==1,"Reimport excludes persona and memories");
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
