using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Miu;

public sealed record Msg328(string Text, string Emotion, string StickerIntent, string VoiceText);

// Store and Books are assembly-internal host types. Keep the entry points strongly typed.
static partial class Persona328
{
    internal sealed record Dial(string Key, string Label, string Low, string High);
    internal static readonly Dial[] Dials = {
        new("warmth328","亲切感","直接回应","温暖地回应"), new("energy328","活力","平静","轻快"),
        new("humor328","幽默","平实","轻松风趣"), new("empathy328","共情","就事论事","先倾听感受"),
        new("curiosity328","好奇心","少追问","可问一个相关问题"), new("detail328","详略","简短","展开说明"),
        new("continuity328","情绪延续","立即平复","缓慢平复"), new("emoji328","Emoji 频率","关闭","每次闲聊"),
        new("sticker328","贴纸频率","关闭","每次闲聊"),new("natural328","自然口语","清晰正式","随和自然"),new("care328","主动关心","轻触即止","细心关照"),new("play328","俏皮","平直","轻盈俏皮"),new("tsun328","傲娇","直率","偶尔嘴硬"),new("affection328","亲昵","保持距离","亲近"),new("temper328","小脾气","沉静","轻微嘟囔"),new("wit328","犀利","委婉","幽默吐槽"),new("independence328","主见","提供选择","给出明确判断"),new("voiceEmotion328","语音表现","平和","更有节奏") };
    internal const string PresetKey="companionPreset328", TemplateKey="localTemplate328";
    internal const string DefaultTemplate="{preferred}，{period}好。{pet}在这里。";
    internal sealed record Profile(string Name, int[] Values, bool Work=false);
    internal static readonly Profile[] Profiles = {
        new("自然伙伴",[65,55,35,65,40,40,50,25,10]), new("轻微傲娇",[72,18, 8,80,15,20,70,10, 5]),
        new("活泼俏皮",[80,92,65,60,70,45,62,65,40]), new("温柔陪伴",[92,30,12,96,35,50,82,20,10]),
        new("幽默毒舌",[35,35,82,45,20,18,30,10, 5]), new("成熟稳重",[72,80,70,65,92,72,55,45,25]),
        new("专业工作",[42,35, 5,45,40,55,15, 0, 0],true), new("用户自定义",[32,25, 0,35,60,85, 5, 0, 0],true) };
    internal static Profile Selected(JsonObject p) => Profiles.FirstOrDefault(x=>x.Name==StringValue(p,PresetKey))??Profiles[0];
    internal static string StringValue(JsonObject p,string key,string fallback="") =>
        p?[key] is JsonValue v && v.TryGetValue<string>(out var text) ? text : fallback;
    internal static int Value(JsonObject p,int i) => p?[Dials[i].Key] is JsonValue v && v.TryGetValue<int>(out int n)
        ? Math.Clamp(n,0,100) : (i<Selected(p).Values.Length?Selected(p).Values[i]:50);

    static readonly Regex Nick = new(@"\A(?:(?:请|麻烦你)?(?:以后|今后|从现在起|接下来)?(?:请|就)?(?:称呼我(?:为)?|叫我)|(?:please\s+)?call me\s+)[\s:：]*(?<name>.+?)(?:[。！!.])?\z", RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    static readonly Regex NameForm = new(@"\A[\p{L}\p{N}][\p{L}\p{M}\p{N} ·'’_-]{0,31}\z",RegexOptions.CultureInvariant);
    internal static bool ValidName(string value) => value!=null && NameForm.IsMatch(value) && U.Safe(value)==value;
    static string NickFrom(string input)
    {
        if(input==null || input.Length>100 || input.Any(char.IsControl)) return null;
        var m=Nick.Match(input.Trim()); if(!m.Success)return null;
        var n=m.Groups["name"].Value.Trim();
        if(n.Length>=2 && ((n[0],n[^1]) is ('“','”') or ('「','」') or ('"','"') or ('\'','\''))) n=n[1..^1];
        if(!ValidName(n)||Regex.IsMatch(n,@"开会|起床|帮忙|一下|做什么|为什么|的时候|不要|可以吗|好不好|记得|^(when|if|to)\b|\b(when|instead of|tomorrow)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))return null;
        return n;
    }
    internal static string MemoryName(Books books)
    {
        if(books==null)return "";
        // A manual profile replaces its original sources for both recall and the persona.
        var heading=Db.Q("## "+MemoryDigest091.Profile+"\n%");
        var profile=books.Read($"select body from mem where source='manual' and body like {heading} order by at desc,id desc limit 1",books.Mem);
        if(profile.Count>0)return NickFrom(profile[0][0].Split('\n',2)[1].Trim())??"";
        // Deliberately consider only explicit standalone naming requests in saved memory, never chat history.
        var rows=books.Read("select body from mem where body like '%叫我%' or body like '%称呼我%' or lower(body) like '%call me %' order by id desc limit 32",books.Mem);
        foreach(var row in rows){var n=NickFrom(row[0]);if(n!=null)return n;}return "";
    }
    internal static string Preferred(JsonObject p,Func<string> memory)
    {
        var n=StringValue(p,"user").Trim();if(n!="你"&&ValidName(n))return n;
        if(p["moodNoNickname"]?.ToString()=="true"||p["moodNoNickname"]?.ToString()=="True")return "";var saved=memory();return ValidName(saved)?saved:"";
    }
    public static string Preferred(Store s, Books books) => Preferred(s.P,()=>MemoryName(books));
    public static bool TryNickname(string user, Store s, Books books, out string acknowledgement)
    {
        acknowledgement="";if(SmartFact.Unsafe(user))return false;if(Regex.IsMatch(user.Trim(),@"^(?:请)?(?:不要|别)(?:再)?叫我(?:这个称呼|这个名字|这个昵称|.{1,32})[。！!.]?$")){s.P["user"]="";s.P["moodNoNickname"]=true;s.Save();acknowledgement="好，我不再用这个称呼。";return true;}var n=NickFrom(user);if(n==null)return false;
        using var lease=s.HoldStorage();var old=s.P["user"]?.DeepClone();s.P["user"]=n;s.P["moodNoNickname"]=false;
        try{s.Save();books.SaveMemory("以后叫我"+n,source:"nickname");}catch{s.P["user"]=old;throw;}
        acknowledgement=$"好，以后就叫你{n}。";return true;
    }

    // Only short topic labels are suitable for local reminders on a shared screen.
    internal static string RecentTopic(Books b)
    {
        if(b==null)return "";
        foreach(var row in b.Messages(8).AsEnumerable().Reverse()){
            if(row[0]!="user"||row[1].StartsWith('/')||Models.HasFile(row[1])||row[1].Contains('`'))continue;
            foreach(var tag in new[]{"海报","运镜","设计稿","界面","摄影","软件","动画","视频","代码","素材"})if(row[1].Contains(tag))return tag;
        }return "";
    }
    static readonly Regex Tokens=new(@"(?<!\{)(?:\{\{(?<id>[\w]+)\}\}|\{(?<id>[\w]+)\})(?!\})",RegexOptions.CultureInvariant);
    public static string Render(string template, Store s, Books books, string status="") =>
        Expand(template,s.P,()=>Preferred(s,books),status,DateTimeOffset.Now,()=>CurrentEmotion(s),()=>RecentTopic(books));
    internal static string Expand(string template,JsonObject p,Func<string> preferred,string status,DateTimeOffset now,Func<string> emotion,Func<string> recent=null)
    {
        string nick=null, mood=null, topic=null;
        return Tokens.Replace(template??"",m=>m.Groups["id"].Value switch {
            "user_nickname" or "user_preferred_name" or "preferred" or "preferred_name" or "nickname" or "user" or "user_name" or "称呼" => nick??=preferred(),
            "assistant_name" or "miu_name" or "name" or "pet" or "pet_name" or "角色名" => StringValue(p,"name","MIU"),
            "current_task_status" or "codex_status" or "current_status" or "status" or "状态" => status??"", "emotion" or "情绪"=>mood??=emotion(),
            "current_date" or "date" or "日期"=>now.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),"current_local_time" or "current_time" or "time" or "时间"=>now.ToString("HH:mm",CultureInfo.InvariantCulture),
            "weekday" or "星期"=>"星期"+"日一二三四五六"[(int)now.DayOfWeek],
            "period" or "time_of_day" or "时段"=>now.Hour switch{<5=>"凌晨",<9=>"早上",<12=>"上午",<14=>"中午",<18=>"下午",_=>"晚上"},
            "relationship_style"=>StringValue(p,"relationship"),"user_preferences"=>StringValue(p,"tone"),"recent_conversation"=>topic??=recent?.Invoke()??"", _=>"" });
    }
    static readonly Regex WorkWords=new(@"代码|编程|调试|报错|排查|审查|工作报告|专业模式|正式(?:回答|回复|模式)|设计(?:方案|稿|海报)|分析(?:数据|文件|报告)|总结(?:文档|会议)|翻译|原样|逐字|只(?:输出|返回)|不要.{0,4}(?:表情|贴纸|emoji)|\b(?:json|xml|sql|csv|code|debug|api|codex|powershell|python|typescript|markdown|translate|verbatim|professional|no emoji)\b|```|~~~", RegexOptions.IgnoreCase|RegexOptions.CultureInvariant|RegexOptions.NonBacktracking);
    public static bool IsProfessional(string user,string role) =>
        !(string.IsNullOrWhiteSpace(role)||role.Equals("chat",StringComparison.OrdinalIgnoreCase)||role=="闲聊"||role=="日常聊天") || WorkWords.IsMatch(user??"");
    public static string Context(Store s,Books books,string user,string role)
    {
        var p=s.P;bool work=Selected(p).Work||IsProfessional(user,role);
        string traits=string.Join('；',Dials.Select((d,i)=>(d,i)).Where(x=>x.i!=7&&x.i!=8).Select(x=>$"{x.d.Label}：{(Value(p,x.i)<35?x.d.Low:Value(p,x.i)>65?x.d.High:"适中")}"));
        return $"陪伴补充：称呼数据={JsonSerializer.Serialize(books?.RecallPaused==true?"":Preferred(s,books),U.Opt)}。{traits}。默认如实回答；不确定就说明，未执行的事不说已完成。只模拟情绪，不索取关注、不制造内疚、不要求排他。"+
            (work?"专业交流：先结论与依据；保持原格式，不添加 emoji、贴纸或情绪标记。":"日常聊天通常1–3句，语气随上下文，不用客服套话。可用简短自然正文，或仅在适合时用 JSON 信封 type=miu.message.v1，text、emotion、stickerIntent、voiceText 均为短字符串；不得指定文件路径。装饰由客户端按频率处理。当前模拟语气："+CurrentEmotion(s)) ;
    }
}

