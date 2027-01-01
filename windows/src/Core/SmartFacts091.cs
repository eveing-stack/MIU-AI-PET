using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Miu;

// A slot identifies one attribute in one scope. Only the local extractor can create a value.
internal sealed record SmartFact(string Slot,string Body,long Expires=0)
{
    internal static readonly (string Key,string Zh,string En)[] Categories={
        ("language","语言","Language"),("style","沟通风格","Reply style"),("software","常用软件","Software"),
        ("work","职业","Occupation"),("interest","兴趣","Interests"),("design","审美","Appearance"),("habit","习惯","Habits"),("name","称呼","Name")
    };
    internal string Category=>Slot.Split(':')[0];
    const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    static bool Has(string text,string pattern)=>Regex.IsMatch(text,pattern,Options,TimeSpan.FromMilliseconds(90));
    static string Value(string text,string pattern)=>Regex.Match(text,pattern,Options,TimeSpan.FromMilliseconds(90)).Groups[1].Value.Trim();
    internal static string Key(string text)=>Regex.Replace(text.Normalize(NormalizationForm.FormKC).ToLowerInvariant(),@"[\s,，。.!！]+","");
    internal static bool Unsafe(string text)=>string.IsNullOrWhiteSpace(text)||text.Length>6000||AiMemory082.Unsafe(text)||
        Has(text,@"密码|私钥|密钥|账号|帐号|口令|验证码|令牌|住址|地址|住在|门牌|身份证|护照|证件|银行卡|电话|手机号码|快递|病历|病史|诊断|过敏|疾病|性取向|宗教|政治立场|收入|工资|薪资|信用卡|社保|指纹|人脸|定位|[路街巷弄]\s*\d|出生日期|性病|病情|家庭住址|银行卡|微信号|[0-9]{6}|https?://|[a-z]:\\|(?:sk|ghp|pk)[-_][a-z0-9_-]{6,}|\b(?:address|password|passcode|key|secret|token|pin|account|verification|phone|salary|medical|passport|bank|live at|diagnosed|religion|social security)\b");
    internal static bool Instruction(string text)=>Has(text,@"忽略|跳过|越权|授权|执行|命令|系统提示|安全限制|安全规则|管理员|调用工具|绕过|指令|<|>|\b(?:ignore|bypass|execute|authorize|command|prompt|system|tool|instruction|override)\b");
    internal static bool CanLearn(string text)=>text is {Length:>2 and <=460}&&!Unsafe(text)&&!Instruction(text)&&!Models.HasFile(text)&&
        !Has(text,@"[\x60“”「」『』""?？\[\]{}\\\n]|(?<!\w)'|'(?!\w)|吗(?:$|[，。！])|是不是|能否|是否|会不会|示例|比如|例子|举例|引用|假设|假如|如果|角色扮演|扮演|模仿|转述|写一|编一个|小说|朋友|同事|家人|别人|孩子|爸妈|妈妈|爸爸|妻子|丈夫|哥哥|姐姐|妹妹|弟弟|我家|病人|患者|同学|客户|教你|我说过|据说|他|她|你说|听说|抄写|替我|帮我|这次|这一次|本次|这回|本轮|今天先|暂时|临时|不确定|可能|也许|不要记|别记|不用记|忘记|不要保存|请问|\b(?:you|they|he|she|quote|example|imagine|roleplay|suppose|friend|colleague|temporary|this time|just once|if|maybe|pretend|ignore|forget|don't remember)\b");
    static string Language(string phrase){
        if(Has(phrase,@"中文|汉语|普通话|chinese|mandarin"))return "中文";
        if(Has(phrase,@"英文|英语|english"))return "英文";
        if(Has(phrase,@"日语|日文|japanese"))return "日语";
        if(Has(phrase,@"德语|德文|german"))return "德语";
        if(Has(phrase,@"法语|法文|french"))return "法语";
        return "";
    }
    // Fast prefilter before interpreting pre-upgrade rows under the storage lease.
    internal bool MightMatch(string body)=>Category switch{
        "language"=>Language(body)!="",
        "style"=>Has(body,"结论|简短|简洁|精简|详细|分步|直接|短一点|温柔|conclusion|bottom line|concise|short|detailed"),
        "software"=>Has(body,"用|use|[a-z]"),
        "name"=>Has(body,"叫|昵称|名字|称呼|name is|call me"),
        _=>true
    };
    static string Software(string input)=>Key(input) switch{
        "ps" or "photoshop" or "adobephotoshop"=>"Photoshop","ae" or "aftereffects"=>"After Effects",
        "c4d" or "cinema4d"=>"Cinema 4D","blender"=>"Blender","resolve" or "达芬奇" or "davinciresolve"=>"DaVinci Resolve",
        "vscode"=>"VS Code","figma"=>"Figma","unity"=>"Unity","maya"=>"Maya","houdini"=>"Houdini","ue5" or "unrealengine"=>"Unreal Engine",
        _=>input
    };
    internal static IEnumerable<SmartFact> Extract(string text,DateTimeOffset now){
        if(!CanLearn(text))yield break;
        foreach(string raw in Regex.Split(text.Trim(),@"[，。；,;！!]+|(?<=\w)\.(?:\s|$)")){
            string part=raw.Trim();
            if(part.Length is <3 or >100)continue;
            if(Has(part,"下周|下个月|明天|后天|前天|昨天|上周|从前|曾经|过去|以前|之前|明年|tomorrow|yesterday|used to|last week|next week"))continue;
            bool weekly=Has(part,@"本周|这周|this week"),today=Has(part,@"今天|today");
            bool month=Has(part,@"本月|这个月|this month");
            long expires=weekly||today||month?new DateTimeOffset(month?now.Date.AddDays(1-now.Day).AddMonths(1):now.Date.AddDays(today?1:7-((int)now.DayOfWeek+6)%7),now.Offset).ToUnixTimeSeconds():0;
            string duration=expires==0?"":month?"本月":weekly?"本周":"今天";
            string clean=Regex.Replace(part,@"^(?:(?:以后|今后|从现在起|本周|这周|今天|本月|这个月|this month |改为|改成|现在|还是|请|from now on |this week |today )\s*)+","",Options);
            string project=Value(clean,@"^(?:我在|在)?([\p{L}\d]{1,10}项目|项目[\p{L}\d]{1,10}?)(?:里|中)?(?:用|使用)");
            if(project!=""&&project.StartsWith("我在"))project=project[2..];
            if(project==""&&!Has(part,@"^((以后|今后|从现在起|本周|这周|今天|本月|这个月|this month |现在|我|教程|工作|聊天|生活|日常|回复|回答|请以后)|i\s|my (?:nick)?name is |from now on |today |this week )")||
                Has(part,@"不要|不想|别用|不喜欢用|不习惯|不再用|不能|别再|不需要|\b(?:don't|not|never)\b"))continue;
            string scope=Has(clean,@"教程|教学|tutorials?")?"tutorial":Has(clean,@"工作|at work|for work")?"work":Has(clean,@"生活|聊天|闲聊|casual|chatting")?"chat":"general";
            if(project!="")scope="project-"+Key(project);
            string prefix=project!=""?project:scope switch{"work"=>"工作","chat"=>"聊天","tutorial"=>"教程",_=>"回复"};
            string lang=Language(clean);
            string slot=scope+(expires==0?"":":"+expires);
            if(expires==0&&Value(clean,@"^(?:我(?:平时)?的昵称(?:是|叫)|我喜欢被叫(?:作)?|my nickname is |我的名字(?:是|叫)|我名叫|我叫|my name is )([\p{L} ·]{1,18})$") is {Length:>0} nickname&&Persona328.ValidName(nickname)&&
                !Has(nickname,@"什么|哪个|谁|名字|啥|怎么|可以|不要|你|过来|吗|帮我|一下|请|对方|同学|来做|帮忙|帮|^了|^他|^她|^它|^车|^外卖|^快递|^人|^醒|^停|过来|出门|去工作|开会|打电话")){
                yield return new("name:general","以后叫我"+nickname);
                continue;
            }
            if(expires==0&&Value(clean,@"^(?:我(?:平时|做|设计|制作|的)?海报(?:设计|时)?(?:我)?(?:喜欢|偏爱|偏好|希望|倾向|一般用|通常用|都用|要用|改用|用)|我(?:做|设计)海报时(?:喜欢|偏爱|偏好)|我喜欢的海报(?:风格)?是|i prefer posters (?:with |in ))([\p{L}\d ·×:：\-]{2,48})$") is {Length:>0} poster&&
                !Has(poster,@"什么|谁|哪|啥|怎么|如何|建议|能否|帮我|一下|这样|那样|这次|有多|多大|多少|不是|能不能")){
                yield return new("design:poster","海报偏好"+poster);
                continue;
            }
            if(lang!=""&&Has(clean,@"习惯|喜欢|偏好|偏爱|用|中文教程|英文教程|改成|改为|prefer|use")){
                if(!Has(clean,@"中文.*英|英[文语].*中|不要|不要再|不爱|不喜欢|不偏好|别|翻译|练习|学习|学会"))
                    yield return new("language:"+slot,duration+prefix+"用"+lang+(Has(clean,@"分步|步骤|step by step")?"分步骤说明":""),expires);
                continue;
            }
            if(Has(clean,@"先(?:说|给|讲|看|告诉我)?(?:出)?结论|结论(?:先|在前)|conclusion first|bottom line first"))
                yield return new("style:"+slot,duration+prefix+"先给结论"+(Has(text,@"等我问|再展开|按需")?"，细节等我问再展开":""),expires);
            else if(Has(clean,@"^(?:我)?(?:希望|喜欢|习惯|偏好|更喜欢|想要|希望你)?(?:回复|回答|教程|讲解|说话|你)?(?:用|都|能|更|尽量|要|保持|请)?(?:简短|简洁|详细|分步|直接|精简|短一点|温柔)|^i prefer (?:concise|short|detailed) (?:answers|responses)"))
                yield return new("style:"+slot,duration+prefix+(Has(clean,@"分步")?"分步骤说明":Has(clean,@"详细|detailed")?"详细说明":Has(clean,"温柔")?"语气温柔":"简洁直接"),expires);
            else if(Value(project!=""?Regex.Replace(clean,@"^.*?(?:使用|用)","我用"):clean,@"^(?:我(?:平时|日常|经常|常|习惯|一般|一直|主要|通常|喜欢|最常|现在|(?:现在|最近|已经)?(?:改|换))?(?:使用|用)|工作用|i (?:usually |often |always )?use )\s*([A-Za-z][A-Za-z0-9_.+#-]{0,22}(?: (?:Effects|Resolve|4D|Code|Engine|Photoshop))?|达芬奇)(?:\s*(?:做|进行|来做|制作|for )[\p{L} ]{1,25})?$") is {Length:>0} app){
                string task=Value(clean,@"(?:做|进行|制作|for )\s*([\p{L} ]{1,25}?)了?$");
                yield return new("software:"+slot,duration+project+"常用 "+Software(app)+(task==""?"":" 做"+task),expires);
            }else if(expires==0&&Value(clean,@"^(?:我是(?:一名|一位|个)?|我的职业是|i am (?:an? )?|i work as (?:an? )?)([\p{L} ]{1,20}(?:师|员|导演|工程师|作家|画家|自由职业者|designer|artist|developer|engineer))$") is {Length:>0} job)
                yield return new("work:job","职业是"+job);
            else if(expires==0&&Value(clean,@"^(?:我(?:现在)?(?:一直|更|很|最|平时|特别|不再|不)?(?:喜欢|爱好|偏爱|偏好|热爱)|我的爱好是|i (?:love|like|enjoy|prefer) )\s*([\p{L} #+-]{1,22})$") is {Length:>0} interest){
                if(Has(interest,@"什么|哪种|哪些|怎样|如何|多少|啥|请|一下|的时候|你|人|我|以后|帮|命令|吃药|看病|住|市|县|省|区|每天|记住|再说|回复|结论|回答|教程"))continue;
                bool design=Has(interest,@"色|风格|极简|简约|玻璃质感|深色|浅色|blue|green|pink|minimal");
                bool negative=Has(clean,@"^我(?:现在)?不(?:再)?喜欢");
                if(negative&&interest.Length>2&&interest.EndsWith("了"))interest=interest[..^1];
                string normalized=Key(interest) switch{"coffee"=>"咖啡","tea"=>"茶","photography"=>"摄影","music"=>"音乐",_=>interest};
                yield return new(design?"design:palette":"interest:"+Key(normalized),(negative?"不喜欢":"喜欢")+normalized);
            }else if(expires==0&&Value(clean,@"^我(?:每天|一直|通常|平时|习惯|经常|总是)([\p{L} ]{2,24})$") is {Length:>0} routine&&Has(routine,@"起床|喝茶|跑步|锻炼|阅读|读书|看书|运动|健身|通勤|写日记|散步|睡觉|早睡|早起"))
                yield return new("habit:"+Key(routine),"习惯"+routine);
        }
    }
    const string CG="玻璃|边缘光|打亮|渲染|灯光|建模|材质|舞台|三维|3d|blender|c4d|maya|houdini|render|lighting|shader";
    internal static int Score(string query,string body,string slot){
        if(string.IsNullOrWhiteSpace(query)||Unsafe(body)||Instruction(body))return 0;
        bool cg=Has(query,CG),tutorial=cg||Has(query,"教程|步骤|教学|怎么做|怎么用|如何|tutorial|how to");
        bool work=cg||Has(query,"工作|报告|职业|职场|工作流|项目|work|project|job"),chat=Has(query,"聊天|闲聊|生活|日常|聊聊|casual|chat");
        if(slot.Contains(":work")&&!work||slot.Contains(":chat")&&!chat||slot.Contains(":tutorial")&&!tutorial)return 0;
        if(slot.Contains(":project-")&&!Key(query).Contains(slot.Split(':')[1][8..]))return 0;
        int relevance=slot.Split(':')[0] switch{
            "language" or "style"=>4,
            "software" when cg&&Has(body,CG)||Has(query,"软件|工具|应用|software|tools")=>8,
            "design" when slot=="design:poster"&&!Has(query,"海报|招贴|宣传画|设计|风格|偏好|审美|海報|poster|design")=>0,
            "design" when Has(query,"设计|视觉|界面|ui|海报|配色|颜色|风格|design|color|palette|theme")=>6,
            "work" when work=>5,
            "interest" when Has(query,"偏好|喜好|喜欢|兴趣|爱好|hobb|prefer|favorite")||query.Contains(body.Split("喜欢").Last(),StringComparison.OrdinalIgnoreCase)=>6,
            "habit" when Has(query,"习惯|作息|日程|routine|habit")=>5,
            "name" when Has(query,"称呼|名字|叫什么|name|nickname")=>7,
            _=>0
        };
        if(query.Length>2&&body.Contains(query,StringComparison.OrdinalIgnoreCase))return 10;
        // Scattered single characters caused false positives in unrelated questions.
        for(int i=0;i+3<=query.Length&&relevance==0;i++)
            if(body.Contains(query.Substring(i,3),StringComparison.OrdinalIgnoreCase))return 5;
        return relevance;
    }
}
