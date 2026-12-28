using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Miu;

// A local, extractive reading. Never rewrites the displayed message or invents a conclusion.
internal static class Voice328Text
{
    static readonly Regex Markers = new(@"(?i)\[{1,2}(?:emotion|miu[-_: ]?sticker|sticker)\s*:[^\]\r\n]*\]{1,2}|!\[[^\]\r\n]*\]\([^\r\n)]*\)|\{\{[^{}\r\n]+\}\}");
    static readonly Regex Link = new(@"\[([^\]\r\n]+)\]\(<?[^)\r\n]*>?\)");
    static readonly Regex Url = new(@"(?i)\b(?:https?://|www\.)[^\s<>\u3000-\u303f\u3400-\u9fff，。！？；]+|<[^>\r\n]{1,256}>");
    static readonly Regex Prefix = new(@"^\s*(?:#{1,6}\s+|(?:[-*+]\s+|\d{1,3}[.)、]\s*)(?:\[[ xX]\]\s*)?)");
    static readonly Regex CodeLine = new(@"^(?:\s{4}|\t)|^\s*(?:\$\s+|PS [^>]*>|(?:dotnet|npm|pnpm|pip|git|curl|powershell|pwsh|python3?)\s+|(?:var|const|using|import|function|def|public|class|SELECT)\s+.+[;{:(]|[\[{]\s*$|\{\s*""|""[^""]+""\s*:|[\]}][,;]?\s*$)", RegexOptions.IgnoreCase);
    static readonly Regex Sentence = new(@"[^。！？!?\n]+?(?:[。！？!?]+|(?<!\d)\.(?=\s|$)|\z)");
    static readonly Regex Conclusion = new(@"结论|结果|建议|关键|重点|summary|recommend|conclu|result", RegexOptions.IgnoreCase);
    static readonly Regex Caveat = new(@"限制|风险|前提|注意|尚未|但是|不过|risk|limitation|however|caveat", RegexOptions.IgnoreCase);
    static readonly Regex Action = new(@"下一步|接下来|优先|先做|next step|first step", RegexOptions.IgnoreCase);

    static bool Emoji(string element)
    {
        foreach (var r in element.EnumerateRunes())
        {
            int n=r.Value;
            if (n is >=0x1F000 and <=0x1FAFF or >=0x2600 and <=0x27BF or >=0x2194 and <=0x2199 or >=0x231A and <=0x231B or >=0x23E9 and <=0x23FA or >=0x2B05 and <=0x2B07 or 0x2B50 or 0x2B55 or 0x3030 or 0x303D or 0x3297 or 0x3299 or 0x20E3 or 0xFE0F or 0x200D) return true;
        }
        return false;
    }
    static string CleanLine(string line)
    {
        line=Markers.Replace(line," "); line=Link.Replace(line,"$1"); line=Url.Replace(line," ");
        // Drop code spans, including unmatched delimiters in a partial response.
        var spans=new StringBuilder();
        for(int i=0;i<line.Length;){if(line[i]!='`'){spans.Append(line[i++]);continue;}int a=i;while(i<line.Length&&line[i]=='`')i++;var d=line[a..i];var end=line.IndexOf(d,i,StringComparison.Ordinal);spans.Append(' ');i=end<0?line.Length:end+d.Length;}
        line=Prefix.Replace(spans.ToString(),"").Replace("**","").Replace("__","").Replace("~~","");
        line=Regex.Replace(line,@"(?<!\w)[*_](?=\S)|(?<=\S)[*_](?!\w)","");
        var result=new StringBuilder();var e=StringInfo.GetTextElementEnumerator(line);
        while(e.MoveNext()){var g=e.GetTextElement();if(Emoji(g)){result.Append(' ');continue;}foreach(var rune in g.EnumerateRunes())if(Rune.GetUnicodeCategory(rune) is not (UnicodeCategory.Format or UnicodeCategory.Control))result.Append(rune.ToString());}
        return Regex.Replace(result.ToString(),@"\s+"," ").Trim();
    }
    static bool HasWords(string s)=>s.EnumerateRunes().Any(r=>Rune.IsLetterOrDigit(r));
    internal static string Prepare(string text,bool summarize=true)
    {
        if(string.IsNullOrWhiteSpace(text))return "";
        bool truncated=text.Length>48000;var rows=new List<(string Text,int Rank)>();var shortLines=new List<string>();
        char fence='\0';int width=0, section=0;bool omittedCode=false;
        foreach(string source in text[..Math.Min(text.Length,48000)].Replace("\r","").Split('\n'))
        {
            string line=source;while(line.TrimStart().StartsWith('>'))line=line.TrimStart()[1..].TrimStart(' ');
            string t=line.TrimStart();int n=0;if(t.Length>0&&t[0] is '`' or '~')while(n<t.Length&&t[n]==t[0])n++;
            if(fence!='\0'){if(n>=width&&t[0]==fence&&string.IsNullOrWhiteSpace(t[n..]))fence='\0';continue;}
            if(n>=3){fence=t[0];width=n;omittedCode=true;continue;}
            if(CodeLine.IsMatch(line)||t.Count(c=>c=='|')>=2){omittedCode|=t.Length>0;continue;}
            string clean=CleanLine(line);if(!HasWords(clean))continue;
            bool heading=t.StartsWith('#')||clean.Length<=19&&clean.EndsWith('：');
            int Rank(string v)=>Conclusion.IsMatch(v)?3:Caveat.IsMatch(v)?2:Action.IsMatch(v)?1:0;
            if(heading)section=Rank(clean);
            shortLines.Add(clean);
            if(!heading)foreach(Match m in Sentence.Matches(clean)){var part=m.Value.Trim();if(HasWords(part))rows.Add((part,Math.Max(section,Rank(part))));}
            if(!heading)section=0;
        }
        string body=string.Join("\n",shortLines);
        if(body.Length==0)return omittedCode?"代码或结构化内容请在聊天中查看。":"";
        if(!summarize||(!truncated&&body.Length<=260))return body;
        // Select whole sentences, reserve room for qualifications and next steps, keep their original order.
        var chosen=new SortedSet<int>();int used=0;void Take(int i){if(i<0||chosen.Count>=3||chosen.Contains(i))return;var l=rows[i].Text.Length;if(l>190||used+l>224)return;chosen.Add(i);used+=l;}
        foreach(int rank in new[]{3,2,1})Take(rows.FindIndex(r=>r.Rank==rank));
        for(int i=0;i<rows.Count&&chosen.Count<3;i++)Take(i);
        if(chosen.Count==0)return "这段回复较长，完整内容请在聊天中查看。";
        return "简要说明："+string.Join(" ",chosen.Select(i=>rows[i].Text.TrimEnd('：',':')+("。！？.!?；;".Contains(rows[i].Text[^1])?"":"。")))+" 完整内容请在聊天中查看。";
    }
    internal static int Rate(int userRate,string emotion,int expression)
    {
        int d=(emotion??"").ToLowerInvariant() switch { "happy" or "excited" or "surprised" or "playful" or "wink" or "活泼" or "开心" or "俏皮" or "惊讶"=>1,"gentle" or "sad" or "sleep" or "tired" or "serious" or "professional" or "无奈" or "温柔" or "认真"=>-1,_=>0};
        return Math.Clamp(Math.Clamp(userRate,-10,10)+(expression>=35?d:0),-10,10);
    }
}
