using System;using System.Collections.Generic;using System.Globalization;using System.Text;using System.Text.RegularExpressions;using System.Windows;using System.Windows.Controls;using System.Windows.Documents;using System.Windows.Media;using System.Windows.Automation;
namespace Miu;
internal static class StickerMessage {
 internal sealed record Part(string Text,string Kind,string Id=null);
 static readonly Regex Mark=new(@"\[\[sticker:(miu-[a-z-]{1,24}|user-[a-f0-9]{64})\]\]",RegexOptions.CultureInvariant|RegexOptions.NonBacktracking);
 internal static IEnumerable<Part> Parse(string body){int pos=0;foreach(Match m in Mark.Matches(body)){foreach(var p in Words(body[pos..m.Index]))yield return p;yield return new(m.Value,"sticker",m.Groups[1].Value);pos=m.Index+m.Length;}foreach(var p in Words(body[pos..]))yield return p;}
 static IEnumerable<Part> Words(string s){var text=new StringBuilder();var it=StringInfo.GetTextElementEnumerator(s);while(it.MoveNext()){string c=it.GetTextElement();if(StickerEmoji.IsEmoji(c)){if(text.Length>0){yield return new(text.ToString(),"text");text.Clear();}yield return new(c,"emoji");}else text.Append(c);}if(text.Length>0)yield return new(text.ToString(),"text");}
 internal static FrameworkElement EmojiView(string glyph,double size){var pic=StickerEmoji.Picture(glyph);FrameworkElement el=pic==null?new TextBlock{FontFamily=new FontFamily("Segoe UI Emoji"),FontSize=size,Text=glyph}:new Image{Source=pic,Stretch=Stretch.Uniform,Height=size,Width=Math.Clamp(size*pic.PixelWidth/pic.PixelHeight,size*.65,size*2)};el.Tag=glyph;AutomationProperties.SetName(el,glyph);return el;}
 internal static bool HasRich(string s)=>s.Contains("[[sticker:",StringComparison.Ordinal)||System.Linq.Enumerable.Any(s,c=>char.IsSurrogate(c)||c is >= '\u2600' and <= '\u27bf' or '\ufe0f' or '\u20e3');
 internal static void Add(Paragraph para,string s,StickerEngine engine,ref int views,string snapshot=null){if(engine==null||!HasRich(s)){para.Inlines.Add(new Run(s));return;}foreach(var p in Parse(s)){if(p.Kind=="text"||views>=128){para.Inlines.Add(new Run(p.Text));continue;}
    FrameworkElement el;
    if(p.Kind=="sticker"&&!StickerEngine.ValidId(p.Id)){
        var fallback=WorkView.Text(WorkView.L("[未知表情]","[Unknown sticker]"),13,"muted");
        fallback.ToolTip=p.Id;
        AutomationProperties.SetName(fallback,fallback.Text+" "+p.Id);
        el=fallback;
    }else el=p.Kind=="sticker"?engine.View(p.Id,snapshot):EmojiView(p.Text,17);
    el.Tag=p.Text;para.Inlines.Add(new InlineUIContainer(el){BaselineAlignment=p.Kind=="emoji"?BaselineAlignment.Center:BaselineAlignment.Bottom});views++;}}
 internal static string Selected(TextRange range){var b=new StringBuilder();var p=range.Start;while(p!=null&&p.CompareTo(range.End)<0){var ctx=p.GetPointerContext(LogicalDirection.Forward);if(ctx==TextPointerContext.Text){string part=p.GetTextInRun(LogicalDirection.Forward);int n=Math.Min(part.Length,p.GetOffsetToPosition(range.End));b.Append(part,0,n);p=p.GetPositionAtOffset(n);continue;}if(ctx==TextPointerContext.EmbeddedElement&&p.GetAdjacentElement(LogicalDirection.Forward) is FrameworkElement el&&el.Tag is string tag)b.Append(tag);else if(ctx==TextPointerContext.ElementEnd&&p.Parent is Paragraph){var next=p.GetNextContextPosition(LogicalDirection.Forward);if(next!=null&&next.CompareTo(range.End)<0)b.AppendLine();}p=p.GetNextContextPosition(LogicalDirection.Forward);}return b.ToString();}
}
