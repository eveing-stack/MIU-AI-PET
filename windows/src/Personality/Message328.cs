using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Miu;

static partial class Persona328
{
    internal sealed class Rhythm
    {
        internal string Mood="Relaxed"; internal int Remaining, EmojiCredit, StickerCredit;
        internal long Onset; internal bool Seen;
    }
    static readonly ConditionalWeakTable<Store,Rhythm> Turns=new();
    static readonly HashSet<string> Moods=new(StringComparer.Ordinal){"Idle","Relaxed","Happy","Excited","Curious","Surprised","Confused","Sad","Angry","Wink","Greeting","Thinking","Waiting","Success","Failed","Sleep"};
    static readonly HashSet<string> Intents=new(StringComparer.Ordinal){"happy","greeting","wink","success","sleep","thinking","excited","surprised","working","coding","failed","waiting","wake-up","angry","idle","deep-idle"};
    static readonly Regex Legacy=new(@"(?:[ \t]+|\r?\n)?\[emotion:(?<m>[A-Za-z]{1,16})\][ \t\r\n]*\z",RegexOptions.CultureInvariant);
    static readonly Regex CodeStart=new(@"(?im)^(?:[ \t]*(?:using\s+\w+[.;]|(?:public|private|class|const|def|function|import|return|var|let|select|echo|print|namespace)\s|(?:[\w.]+\([^\n]*\)[;:]?|[#>$]\s+\S)))|[;{}]\s*\z",RegexOptions.CultureInvariant|RegexOptions.NonBacktracking);
    static bool Literal(string text){var t=text.AsSpan().TrimStart();return t.IsEmpty||t[0] is '{' or '[' or '<' or '"'||text.Contains('`')||text.Contains("~~~")||text.Contains("[[sticker:",StringComparison.OrdinalIgnoreCase)||text.Contains("\n    ")||CodeStart.IsMatch(text);}
    static readonly Regex ExplicitFormat=new(@"原样|逐字|只(?:输出|返回)|保持格式|代码|\b(?:json|xml|csv|code|verbatim|yaml|markdown)\b|```|~~~",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant|RegexOptions.NonBacktracking);

    // Require a version discriminator. A JSON example with ordinary text/emotion fields is user data.
    static bool Envelope(string raw,out string text,out string mood,out string sticker,out string voice)
    {
        text=mood=sticker=voice=null;
        if(raw.Length>65536||!raw.AsSpan().TrimStart().StartsWith("{"))return false;
        try{
            using var doc=JsonDocument.Parse(raw,new JsonDocumentOptions{MaxDepth=4});var root=doc.RootElement;
            var seen=new HashSet<string>(StringComparer.Ordinal);bool typed=false;
            foreach(var prop in root.EnumerateObject()){
                if(!seen.Add(prop.Name)||prop.Value.ValueKind!=JsonValueKind.String)return false;
                var v=prop.Value.GetString();switch(prop.Name){
                    case "type":typed=v=="miu.message.v1";break;
                    case "text":text=v;break;
                    case "emotion":if(!Moods.Contains(v))return false;mood=v;break;
                    case "stickerIntent":if(v!=""&&!Intents.Contains(v))return false;sticker=v;break;
                    case "voiceText":voice=v;break;
                    default:return false;
                }
            }
            // A model cannot smuggle a second message into speech, or choose a local sticker ID/path.
            return typed&&!string.IsNullOrWhiteSpace(text)&&(voice==null||voice.Length==0||voice==text) && !text.Contains("[[sticker:",StringComparison.OrdinalIgnoreCase);
        }catch(JsonException){return false;}
    }
    static string Cue(string t) => t switch {
        _ when t.Contains("难过")||t.Contains("伤心")||t.Contains("伤心了")=>"Sad",
        _ when t.Contains("晚安")=>"Sleep", _ when t.Contains("早安")||t.Contains("你好")||t.Contains("早上好")=>"Greeting",
        _ when t.Contains("开心")||t.Contains("太棒了")||t.Contains("好开心")=>"Happy",
        _ when t.Contains("哈哈")||t.Contains("嘿嘿")=>"Wink",_=>null };
    static (string Emoji,string Intent) Expression(string mood)=>mood switch{
        "Happy"=>("😊","happy"),"Wink"=>("😉","wink"),"Greeting"=>("👋","greeting"),"Excited" or "Success"=>("🎉","success"),
        "Sad" or "Failed"=>("🌿","idle"),"Sleep"=>("🌙","sleep"),"Surprised"=>("😮","surprised"),"Thinking" or "Curious" or "Confused"=>("💭","thinking"),_ =>("🌿","deep-idle")};
    static bool Due(int rate, ref int credit){if(rate<=0){credit=0;return false;}credit+=rate;if(credit<100)return false;credit-=100;return true;}
    static bool Within(Rhythm r,int continuity,long now) => continuity>0 && r.Remaining>0 && now>=r.Onset && now-r.Onset<=continuity*6000L;
    static string CurrentEmotion(Store s){var r=Turns.GetOrCreateValue(s);lock(r)return Within(r,Value(s.P,6),Environment.TickCount64)?r.Mood:"Relaxed";}
    public static Msg328 Interpret(Store s,string user,string modelReply,string previousEmotion) => Interpret(s,user,modelReply,previousEmotion,"chat");
    public static Msg328 Interpret(Store s,string user,string modelReply,string previousEmotion,string role)
    {
        var r=Turns.GetOrCreateValue(s);lock(r)return Decode(s.P,r,user??"",modelReply??"",previousEmotion,role,Environment.TickCount64);
    }
    internal static Msg328 Decode(JsonObject p,Rhythm r,string user,string raw,string previous,string role,long now)
    {
        bool work=Selected(p).Work||IsProfessional(user,role);
        if(ExplicitFormat.IsMatch(user)||string.IsNullOrWhiteSpace(raw))return new(raw,"Relaxed","","");
        string text=raw,mood=null,intent=null,voice=null;
        if(Envelope(raw,out var contents,out var expression,out var request,out var spoken)){
            text=contents;mood=expression;intent=request;voice=spoken;
        }else if(Literal(raw))return new(raw,"Relaxed","","");
        else{
            var tail=Legacy.Match(raw);
            if(tail.Success&&Moods.Contains(tail.Groups["m"].Value)&&tail.Index>0){mood=tail.Groups["m"].Value;text=raw[..tail.Index].TrimEnd();}
        }
        if(Literal(text))return new(text,"Relaxed","","");
        if(work)return new(text,mood??"Relaxed","",voice??text);
        int hold=Value(p,6);mood??=Cue(user)??Cue(text);
        if(mood==null&&!r.Seen&&Moods.Contains(previous)&&previous is not ("Idle" or "Relaxed")&&hold>0)mood=previous;
        r.Seen=true;
        if(mood!=null){r.Mood=mood;r.Onset=now;r.Remaining=(hold+24)/25;}
        else if(Within(r,hold,now)){mood=r.Mood;r.Remaining--;}
        else{mood=r.Mood="Relaxed";r.Remaining=0;}
        var ex=Expression(mood);voice??=text;
        bool hasEmoji=text.EnumerateRunes().Any(c=>c.Value is >=0x1F000 and <=0x1FAFF or >=0x2600 and <=0x27BF);
        if(Due(Value(p,7),ref r.EmojiCredit)&&!hasEmoji)text+=" "+ex.Emoji;
        return new(text,mood,Due(Value(p,8),ref r.StickerCredit)?(intent??ex.Intent):"",voice);
    }
}
