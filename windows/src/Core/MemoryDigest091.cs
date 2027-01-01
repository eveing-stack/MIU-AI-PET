using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using static Miu.WorkView;

namespace Miu;

// The document is a projection of active memories. Only explicit edits create a saved section.
internal sealed record MemorySection091(string Title,string Body,MemoryItem Edited,int Originals);
internal sealed record MemoryPart091(MemoryItem Item,string Slot,long Expires,string Title,string Body,bool Edited);
internal static class MemoryDigest091
{
    internal const string Overview="概览",Profile="称呼与基本资料",Style="沟通习惯",Projects="长期计划与活动",
        Design="审美偏好",Tools="常用工具与方法",Daily="日常与兴趣",Other="其他长期记忆";
    static readonly (string Zh,string En)[] Topics={
        (Overview,"Overview"),(Profile,"Personal details"),(Projects,"Plans and activities"),(Design,"Style preferences"),
        (Tools,"Tools and methods"),(Style,"Communication"),(Daily,"Life and interests"),(Other,"Other memories")
    };
    internal static string Label(string title){
        foreach(var (zh,en) in Topics)if(zh==title)return L(zh,en);
        return title;
    }
    internal static string Canonical(string title){
        title=title.Trim().Trim('*',' ','#').TrimEnd('：',':').Trim();
        foreach(var (zh,en) in Topics)if(title.Equals(en,StringComparison.OrdinalIgnoreCase)||title==zh)return zh;
        return title switch{
            "个人资料" or "基本资料" or "姓名与称呼" or "称呼与身份"=>Profile,
            "沟通与协作" or "协作方式" or "沟通与工作习惯" or "沟通偏好"=>Style,
            "长期项目" or "工作与项目" or "项目与品牌" or "品牌与视觉项目" or "Brands and projects"=>Projects,
            "视觉偏好" or "设计偏好" or "海报与设计偏好" or "Poster and design preferences"=>Design,
            "创作工具与工作流程" or "常用工具" or "工具与流程" or "创作工具与流程" or "Tools and workflow"=>Tools,
            "兴趣与习惯" or "日常习惯与兴趣"=>Daily,
            _=>title
        };
    }
    internal static bool KnownHeading(string title)=>Topics.Any(t=>t.Zh==Canonical(title));
    internal static string Headed(string title,string body)=>"## "+title+"\n\n"+body.Trim();
    static bool Match(string text,string pattern)=>Regex.IsMatch(text,pattern,RegexOptions.CultureInvariant|RegexOptions.IgnoreCase,TimeSpan.FromMilliseconds(100));
    const string OwnName=@"(?:^|[，,；;]\s*)(?:(?:我|你|用户|本人)(?:的)?(?:中文名|常用名|英文名|名字|姓名|昵称|网名|称呼)(?:是|为|叫|[：:]|\s)|(?:我|你|用户)(?:叫做?|名叫|姓)(?!什么)|(?:希望|请|以后|平时|可以|你可以|希望你|请你|今后|日常|通常|我希望你)?(?:称呼我|叫我)|(?:我|你|用户)(?:更|一直|平时|通常)?(?:希望|喜欢|习惯|偏好)(?:你|我|被|别人|对方|MIU|大家|被人){0,3}(?:称呼|叫|称为|称作)|(?:常用称呼|首选称呼|称呼|姓名|昵称|名字)\s*(?:[：:]|是|为|叫)|(?:my|your|the user's) (?:nick)?name is\b|(?:please )?call me\b|you go by\b)";
    const string Poster=@"海报|招贴|宣传画|海報|\bposters?\b";
    const string Visual=@"视觉|设计|配色|颜色|排版|构图|字体|画风|风格|审美|质感|主色|色调|留白|画面|极简|design|layout|colou?r|palette|typography";
    const string Workflow=@"常用|软件|工作流|工具|剪辑|建模|渲染|blender|comfyui|photoshop|illustrator|premiere|figma|c4d|octane|ffmpeg|python|workflow|software|\btools?\b";
    const string Food=@"饮食|口味|爱吃|吃|饭|菜|面食|食物|水果|清淡|辛辣|素食|肉类|food|eat\b|meals?\b|diet|vegetarian|spicy|cuisine";
    const string Replies=@"回答|回复|沟通|交流|答复|称谓|先(?:给|说|讲|看|列)?结论|直接说重点|说话|表达方式|回复长度|使用中文|使用英文|用中文|用英文|中文交流|语言偏好|简明扼要|先说重点|\b(?:replies|responses|answers|reply|respond|speak|communicate|communication|concise)\b";
    const string Job=@"职业|从事|工作是|(?:我是|你是|用户是|作为)(?:一名|一位|个)?[\p{L}]{1,12}(?:师|员|导演|创作者|作者)|\b(?:occupation|profession|work as|designer|developer)\b";
    static string Topic(string body,string slot){
        string known=slot.Split(':')[0] switch{
            "name" or "work"=>Profile,"language" or "style"=>Style,"software"=>Tools,
            "design"=>Design,"interest" or "habit"=>Daily,_=>""
        };
        if(known!="")return known;
        if(Match(body,OwnName)||Match(body,Job))return Profile;
        if(Match(body,Poster+"|"+Visual))return Design;
        if(Match(body,Workflow))return Tools;
        if(Match(body,@"计划|目标|长期|正在学习|坚持|社团|活动|项目|品牌|店铺|专栏|节目|频道|project|brand|channel|goal|ongoing"))return Projects;
        if(Match(body,Replies+@"|合作|协作|确认|打扰|方案|先问|任务|解释|建议|步骤|偏好用|偏好说"))return Style;
        if(Match(body,"喜欢|爱好|热爱|兴趣|作息|平时|日常|习惯|运动|生活|interest|habit|hobb"))return Daily;
        return Other;
    }
    internal static MemoryPart091 Part(MemoryItem item,string slot,long expires){
        string body=item.Body,title="";int line=body.IndexOf('\n');
        if(line is >3 and <=83&&body.StartsWith("## ",StringComparison.Ordinal)&&body[(line+1)..].Trim().Length>0){
            title=Canonical(body[3..line]);if(title!="")body=body[(line+1)..].Trim();
        }
        if(slot==""&&item.Source=="nickname")slot="name:general";
        return new(item,slot,expires,title==""?Topic(body,slot):title,body,title!=""&&item.Source=="manual");
    }

    // A hand-written section remains authoritative until explicitly reverted. Original rows are untouched.
    static IEnumerable<MemoryPart091> Effective(IEnumerable<MemoryPart091> parts){
        foreach(var group in parts.GroupBy(x=>x.Title)){
            var edit=group.Where(x=>x.Edited).MaxBy(x=>x.Item.At);
            if(edit!=null)yield return edit;
            else foreach(var p in group)yield return p;
        }
    }
    internal static string Narrative(IEnumerable<string> entries){
        var text=new StringBuilder();bool joinWish=false;int paragraph=0;
        foreach(string value in entries){
            string line=value.Trim();
            if(line.Length==0)continue;
            bool longForm=line.Length>135||line.Contains('\n');
            if(!longForm){
                if(line.StartsWith("以后叫我"))line="你希望被称为"+line[4..];
                else if(line.StartsWith("我")&&!line.StartsWith("我们"))line="你"+line[1..];
                else if(line.StartsWith("职业是"))line="你的"+line;
                else if(line.StartsWith("海报偏好"))line="做海报时，你偏好"+line[4..];
                else if(line.StartsWith("回复先"))line="你希望回复先"+line[3..];
                else if(line.StartsWith("回复用"))line="你希望用"+line[3..]+"回复";
                else if(Match(line,"^(?:喜欢|不喜欢|习惯|常用|希望|偏爱|更喜欢|平时)"))line="你"+line;
                if(!Match(line,@"[。！？.!?…》」”]$"))line+=Match(line,@"[\u3400-\u9fff]")?"。":".";
            }
            if(text.Length>0){
                if(longForm||paragraph+line.Length>210||paragraph==0){
                    text.Append("\n\n");paragraph=0;
                }else if(text[^1]=='.')text.Append(' ');
                else if(joinWish&&line.StartsWith("你希望")){
                    text.Length--;text.Append("，也希望");line=line[3..];
                }
            }
            text.Append(line);
            joinWish=!longForm&&line.StartsWith("你希望")&&line.EndsWith("。");
            paragraph=longForm?0:paragraph+line.Length;
        }
        return text.ToString().Trim();
    }
    internal static List<MemorySection091> Build(List<MemoryPart091> parts){
        // Imported sections keep their original order, including when an edit or a pin is newer.
        var order=parts.Where(p=>p.Item.Source=="ai"&&p.Item.Body.StartsWith("## ",StringComparison.Ordinal))
            .GroupBy(p=>p.Title).ToDictionary(g=>g.Key,g=>g.Min(p=>p.Item.Id));
        var groups=Effective(parts).GroupBy(p=>p.Title)
            .OrderBy(g=>g.Key==Overview?long.MinValue:order.GetValueOrDefault(g.Key,long.MaxValue))
            .ThenBy(g=>Array.FindIndex(Topics,t=>t.Zh==g.Key));
        var result=new List<MemorySection091>();
        foreach(var g in groups){
            var edit=g.First().Edited?g.First().Item:null;
            string body=edit!=null?g.First().Body:Narrative(g.Select(p=>p.Body).Distinct());
            result.Add(new(g.Key,body,edit,parts.Count(x=>x.Title==g.Key&&!x.Edited)));
        }
        if(result.Count>1&&result.All(x=>x.Title!=Overview)){
            var lead=result.Select(x=>Sentences(x.Body).FirstOrDefault(s=>s.Length is >2 and <=100)).Where(s=>s!=null).Take(3);
            string text=Narrative(lead);
            if(text!="")result.Insert(0,new(Overview,text,null,0));
        }
        return result;
    }
    static IEnumerable<string> Sentences(string body)=>Regex.Split(body,@"(?<=[。！？!?])|(?<=\.)\s+|[\r\n]+")
        .Select(x=>x.Trim()).Where(x=>x.Length!=0);
    static readonly string[] Keywords={"周末","平日","早上","晚上","假期","睡前","运动","锻炼","早餐","晚饭","宠物","学习","英语","阅读","读书","旅行","电影","游戏","目标","计划","工作","语言","weekend","weekdays","morning","evening","reading","hobby","travel","goal","study","exercise","海报","招贴","视频","尺寸","规格","比例","配色","排版","构图","文案","字体","音乐","动画","软件","摄影","偏好色","风格","审美","习惯","品牌","工作流","职业","爱好","兴趣","日程","剪辑","渲染","建模"};
    internal static bool AsksName(string query)=>Match(query,@"我(?:的)?(?:叫(?:什[么麼]|啥)|名[字称]|姓名|昵称|称呼|网名|是谁)|怎么(?:叫我|称呼我)|如何称呼我|你叫我什么|你还记得我叫|my (?:nick)?name|who am i|you call me");
    static bool AsksSummary(string query)=>Match(query,@"^(?:(?:请你?|帮我|你|能否|能不能|可以|帮忙|给我|麻烦|先|再|来|让我){0,4}(?:读取?|看看?|查看|回顾|回忆|总结|列出|说说|讲讲|展示|调取|翻看|检索|加载|查查|检查)(?:一下|下|看|一遍|出)?(?:关于我|给我|你保存|你记住|我的|你对我|你|的|保存|已有|长期|全部|所有|个人|本地|已保存|之前|现在|目前){0,5}记忆(?:摘要|里有什么)?(?:吧|吗|呢)?[。!！?？\s]*$|(?:你)?(?:还)?(?:记得我(?:什么|哪些|的什么|吗)|对我(?:有多少|有什么|了解多少)|都记住了什么|记住了我什么|关于我你记得什么)|我的记忆(?:里)?有(?:哪些|什么)|(?:what do you (?:remember|know) about me|(?:show|read|summarize|list) (?:me )?(?:my|your) (?:saved )?memories)\b)");
    // A manual edit may contain a complete article in one row. Filter each paragraph
    // before splitting into sentences, so a sensitive value cannot survive as a short excerpt.
    static IEnumerable<MemoryPart091> Paragraphs(MemoryPart091 part){
        if(part.Title.Length>80||SmartFact.Unsafe(part.Title)||SmartFact.Instruction(part.Title))yield break;
        string title=part.Title;
        foreach(string block in Regex.Split(part.Body,@"(?m)(?=^#{1,6}[ \t]+)|\r?\n(?:[ \t]*\r?\n)+")){
            string body=block.Trim();
            if(Match(body,@"^#{1,6}[ \t]+")){
                int line=body.IndexOf('\n');
                title=Canonical(line<0?body:body[..line]);
                if(title.Length>80||SmartFact.Unsafe(title)||SmartFact.Instruction(title))title="";
                if(line<0)continue;
                body=body[(line+1)..].Trim();
            }
            if(title!=""&&!SmartFact.Unsafe(body))yield return part with{Title=title,Body=body};
        }
    }
    static bool AsksProjects(string query){
        if(Match(query,@"(?:帮|替|给)我(?:做|写|想|设计|创建|规划|介绍|策划)|项目(?:管理|流程|要求|规范|习惯|偏好|建议|怎么|如何)"))return false;
        return Match(query,@"我(?:都|还|过去|以前|之前|曾经?|最近|现在|正在|目前|主要|一共){0,3}(?:的|有|参与|参加|负责|做|制作|开发|创作|策划|推进|主导|完成|经手).{0,12}(?:项目|作品)|(?:哪些|什么)(?:项目|作品).{0,8}我(?:参与|做|负责)")||
            Match(query,@"我(?:之前|曾经|都)?(?:做过|参与过|负责过|制作过)什么[呢吗?？。 ]*$|\b(?:my projects|projects?.{0,20}\bi\b|what (?:have|did) i (?:work on|make|create))\b");
    }
    static int ProjectScore(string text){
        if(Match(text,@"^(?:你|我|用户)?(?:希望|喜欢|要求|想要|倾向|从未|没有|未曾)|如果|假如|假设|举例|示例|例如|[?？]|(?:你|我)的(?:朋友|同事|家人|客户)|\b(?:would|example|want to)\b"))return 0;
        bool action=Match(text,@"(?:你|我|用户)(?:们)?[^，,。；;]{0,16}(?:参与|参加|负责|做过|制作过|策划过|创作过|规划过|设计过|开发过|组织|维护|推进|主导|完成|发起|创办|承接|制作了|开发了|创作了|策划了|正在做|在做)|(?:是|由)(?:你|我|用户).{0,18}(?:作品|项目|创作|开发|制作|运营)|\b(?:you|i|we) (?:have |are )?(?:worked on|created|led|organized|built|developed|managed|working on)\b");
        if(!action&&!Match(text,@"(?:我|你|用户)(?:经常|长期|一直|持续)(?:为|在).{1,24}(?:制作|运营|设计|开发|策划|组织|编写)|(?:我的|你的|用户的)(?:项目|作品)(?:有|包括|是)")&&!Match(text,@"(?:你|我|用户).{0,16}(?:已经|曾|创作|制作|录制).{0,10}《.+》.*(?:作品|系列|创作|制作)"))return 0;
        return Match(text,@"项目|作品|《|\bproject\b")?20:16;
    }
    static IEnumerable<string> Excerpts(string body){
        foreach(string sentence in Sentences(body)){
            if(SmartFact.Instruction(sentence))continue;
            for(int offset=0;offset<sentence.Length;offset+=280){
                int end=Math.Min(sentence.Length,offset+320);
                if(char.IsHighSurrogate(sentence[end-1]))end--;
                int start=char.IsLowSurrogate(sentence[offset])?offset+1:offset;
                if(start<end)yield return sentence[start..end];
                if(end==sentence.Length)break;
            }
        }
    }
    internal static string Recall(List<MemoryPart091> parts,string query,bool noName){
        bool name=AsksName(query),review=AsksSummary(query.Trim());
        bool who=Match(query,@"我是谁|who am i"),projects=AsksProjects(query);
        bool identityOnly=name&&!review&&!who&&!projects&&!Match(query,@"职业|工作|喜好|偏好|喜欢|软件|海报|还有|以及|\band\b");
        if(noName&&identityOnly)return "";
        bool poster=Match(query,Poster), visual=poster||Match(query,Visual),tools=Match(query,Workflow);
        bool interests=Match(query,@"爱好|兴趣|喜好|hobb|interests|^(?:我|你记得我)(?:平时|最|一般)?喜欢(?:什么|做什么|哪些)[呢吗?？\s]*$");
        bool beverage=Match(query,@"喝什么|喜欢喝|饮品|饮料|drink|beverage");
        bool food=Match(query,@"吃什么|喜欢吃|饮食|口味|忌口|饭菜|food|eat\b|meals?\b|diet");
        bool occupation=Match(query,@"职业|做什么工作|做什么的|工作是|occupation|job|what do i do for (?:a )?living");
        bool software=Match(query,@"软件|工具|应用|software|tools|apps\b");
        var terms=Keywords.Where(t=>query.Contains(t,StringComparison.OrdinalIgnoreCase)).ToArray();
        var hits=new List<(string text,string at,string group,string scope,int score,bool temporary)>();
        foreach(var part in Effective(parts).SelectMany(Paragraphs)){
            string slot=part.Slot;
            string kind=slot.Split(':')[0];
            if(noName&&kind=="name")continue;
            bool exactTitle=part.Title.Length>1&&query.Contains(part.Title,StringComparison.OrdinalIgnoreCase);
            bool inTitle=terms.Any(t=>part.Title.Contains(t,StringComparison.OrdinalIgnoreCase));
            bool daily=kind=="interest"||part.Title==Daily||Match(part.Title,@"爱好|兴趣|业余|休闲|闲暇|日常|喜好|生活|周末|hobbies|leisure|interests");
            foreach(string sentence in Excerpts(part.Body)){
                bool personal=kind=="name"||Match(sentence,OwnName);
                if(personal&&noName||identityOnly&&!personal)continue;
                if(!personal&&daily){
                    if(visual&&!Match(sentence,Poster+"|"+Visual))continue;
                    if(food&&!Match(sentence,Food))continue;
                    if(beverage&&!Match(sentence,"饮品|饮料|喝|咖啡|茶|果汁|牛奶|苏打水|coffee|juice|drink|milk|tea"))continue;
                }
                int score=SmartFact.Score(query,sentence,slot);
                if(projects&&!personal&&slot=="")score=ProjectScore(sentence);
                else if(who&&!personal&&Match(sentence,Job))score=16;
                else if(slot!=""){
                    if(kind=="name")score=name?22:review?12:0;
                    if(slot=="design:poster"&&poster)score=15;
                    if(review&&(slot.Contains(":general")||kind is "interest" or "habit" or "design" or "work"))score=Math.Max(score,5);
                }else{
                    bool communication=Match(sentence,Replies)&&sentence.Length<=130;
                    if(communication&&(part.Title is Style or Profile or Overview||Match(sentence,@"^(?:我|你|用户|通常|希望|You |I )")))score=Math.Max(score,3);
                    if(personal)score=name?22:review?12:0;
                    else{
                        if(exactTitle||inTitle)score=Math.Max(score,exactTitle?14:7);
                        if(terms.Any(t=>sentence.Contains(t,StringComparison.OrdinalIgnoreCase)))score=Math.Max(score,10);
                        if(food&&Match(sentence,Food))score=Math.Max(score,11);
                        if(daily&&(interests||beverage))score=Math.Max(score,7);
                        if(interests&&!food&&!visual&&!tools&&!beverage&&!Match(part.Title,@"语气|说话|沟通|交流|回复")&&
                            Match(sentence,@"喜欢|爱好|热爱|兴趣|enjoys?\b|hobb|love\b")&&!communication)score=Math.Max(score,6);
                        if(poster&&(Match(sentence,Poster)||part.Title==Design||Match(part.Title,Poster)))score=Math.Max(score,Match(sentence,Poster)?15:8);
                        else if(visual&&part.Title!=Style&&Match(sentence,Visual))score=Math.Max(score,7);
                        if(tools&&Match(sentence,Workflow))score=Math.Max(score,7);
                        if(occupation&&Match(sentence,Job))score=Math.Max(score,11);
                        if(review)score=Math.Max(score,part.Title switch{Overview=>11,Style=>9,Design=>8,Other=>4,_=>6});
                    }
                }
                // Match the activity or time of day before generic mentions of software or habits.
                bool activity=terms.Any(t=>t is not ("软件" or "习惯")&&sentence.Contains(t,StringComparison.OrdinalIgnoreCase));
                if(!projects&&activity&&kind is ("habit" or "interest"))score=Math.Max(score,14);
                if(software&&!projects&&!personal&&(kind=="software"&&score>0||slot==""&&
                    Match(sentence,@"常用|经常使用|平时使用|习惯用|主要使用|\b(?:usually use|often use|regularly use)\b")&&
                    Match(sentence,@"[a-z]{3,}|软件|应用|浏览器|客户端|笔记|日历|编辑器"))){
                    score=Math.Max(score,activity?20:16);
                }
                if(score<=0)continue;
                if(poster&&Match(sentence,Poster)&&Match(sentence,@"喜欢|希望|偏爱|偏好|倾向|要求|惯用|首选|prefer|like"))score+=4;
                string group=personal?Profile:kind is "style" or "language"?kind:kind==""&&score==3?"style":part.Title;
                string text=sentence;
                if(projects&&slot==""&&!personal&&!KnownHeading(part.Title)&&!Match(part.Title,OwnName)&&
                    part.Title.Length+text.Length+3<=320&&!text.Contains(part.Title))text=part.Title+" · "+text;
                hits.Add((text,part.Item.At,group,slot,score+(part.Item.Pinned?2:0),part.Expires>0));
            }
        }
        var ordered=hits.GroupBy(x=>x.group is "style" or "language"?x.group:x.text)
            .Select(g=>g.OrderByDescending(x=>x.temporary).ThenByDescending(x=>x.scope!=""&&!x.scope.Contains(":general")).ThenByDescending(x=>x.at).First())
            .OrderByDescending(x=>x.score).ThenByDescending(x=>x.temporary).ThenByDescending(x=>x.at);
        var selected=(review?ordered.DistinctBy(x=>x.group):ordered).Select(x=>x.text).Distinct();
        if(!projects)return string.Join("\n",selected.Take(identityOnly?1:3));
        // A project list can include several short entries within the same context budget.
        var list=new StringBuilder();
        foreach(string text in selected.Take(6)){
            if(list.Length+text.Length+1>960)break;
            if(list.Length>0)list.Append('\n');
            list.Append(text);
        }
        return list.ToString();
    }
}

sealed partial class Books
{
    internal List<MemoryPart091> ActiveMemory091(){
        long now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var parts=new List<MemoryPart091>();
        foreach(var r in Read(@"select m.id,m.body,m.at,m.source,m.pinned,m.locked,coalesce(c.slot,''),coalesce(c.expires,0)
            from mem m left join memory_changes c on c.rowid=(select max(rowid) from memory_changes a
            where a.mid=m.id and a.undone=0 and a.kind<>'protected') order by m.pinned desc,m.at desc,m.id desc",Mem)){
            long expiry=r[3]=="learned"?long.Parse(r[7]):0;
            if(expiry!=0&&expiry<=now)continue;
            var item=new MemoryItem(long.Parse(r[0]),r[1],r[2],r[3],r[4]=="1",r[5]=="1");
            parts.Add(MemoryDigest091.Part(item,r[3]=="learned"?r[6]:"",expiry));
        }
        return parts;
    }
    public string Relevant(string q){
        if(string.IsNullOrWhiteSpace(q)||RecallPaused)return "";
        bool noName=bool.TryParse(U.S(s.P,"moodNoNickname"),out var disabled)&&disabled;
        return MemoryDigest091.Recall(ActiveMemory091(),Data.Short(q.Trim(),160),noName);
    }
}
