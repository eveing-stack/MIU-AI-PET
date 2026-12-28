using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace Miu;

// Display-only Markdown. Model output never becomes XAML, a URI, or an executable action.
internal static class MarkdownV4
{
    internal record Block(string Kind, string Text, string Info = "", List<string[]> Rows = null);
    internal const int DisplayLimit = 16000;
    static readonly Regex Divider = new(@"^:?-{3,}:?$", RegexOptions.CultureInvariant);
    static readonly Regex Span = new(@"(`[^`\n]+`|\*\*[^*\n]+\*\*)", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    static string[] Cells(string line)
    {
        var parts = new List<string>(); var cell = new StringBuilder();
        string s = line.Trim().TrimStart('|'); if (s.EndsWith('|') && !s.EndsWith(@"\|")) s = s[..^1];
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] == '\\' && i + 1 < s.Length && s[i + 1] == '|') cell.Append(s[++i]);
            else if (s[i] == '|') { parts.Add(cell.ToString().Trim()); cell.Clear(); }
            else cell.Append(s[i]);
        }
        parts.Add(cell.ToString().Trim()); return parts.ToArray();
    }
    static bool Fence(string line, out string marker, out string info)
    {
        var s = line.TrimStart(); int n = 0; marker = info = "";
        if (s.Length < 3 || s[0] is not ('`' or '~')) return false;
        while (n < s.Length && s[n] == s[0]) n++;
        if (n < 3) return false;
        marker = s[..n]; info = s[n..].Trim(); return true;
    }
    internal static Block SingleFence(string text){
        if(!text.TrimStart().StartsWith("~~~")&&!text.TrimStart().StartsWith("```"))return null;
        var blocks=Parse(text).Take(2).ToArray();
        return blocks.Length==1&&blocks[0].Kind=="code"?blocks[0]:null;
    }
    internal static string DocumentText(string text){
        var block=SingleFence(text);
        return block?.Info.ToLowerInvariant() is "markdown" or "md"?block.Text:text;
    }
    static bool TableAt(string[] lines, int i)
    {
        if (i + 1 >= lines.Length || !lines[i].Contains('|') || !lines[i + 1].Contains('|')) return false;
        var rule = Cells(lines[i + 1]); return rule.Length is >= 1 and <= 10 && rule.Length == Cells(lines[i]).Length && rule.All(x => Divider.IsMatch(x));
    }
    static bool Rule(string line) {
        string s=line.Trim();
        return s.Length>=3 && s[0] is '-' or '*' or '_' && s.AsSpan().IndexOfAnyExcept(s[0])<0;
    }
    static bool Heading(string line) { int n = line.TakeWhile(c => c == '#').Count(); return n is >= 1 and <= 6 && n < line.Length && line[n] == ' '; }
    internal static IEnumerable<Block> Parse(string raw)
    {
        var lines = raw.ReplaceLineEndings("\n").Split('\n'); int i = 0;
        while (i < lines.Length)
        {
            string l = lines[i]; if (string.IsNullOrWhiteSpace(l) || Rule(l)) { i++; continue; }
            if (Fence(l, out var mark, out var info))
            {
                int start = ++i;
                while (i < lines.Length && !(Fence(lines[i], out var close, out var rest) && close[0] == mark[0] && close.Length >= mark.Length && rest == "")) i++;
                yield return new("code", string.Join("\n", lines, start, i - start), info); if (i < lines.Length) i++; continue;
            }
            if (TableAt(lines, i))
            {
                int start=i; var rows = new List<string[]> { Cells(l) }; i += 2;
                while (i < lines.Length && lines[i].Contains('|') && !Fence(lines[i], out _, out _) && rows.Count < 41) rows.Add(Cells(lines[i++]));
                yield return new("table", string.Join("\n",lines,start,i-start), Rows: rows); continue;
            }
            if (l.TrimStart().StartsWith('>'))
            {
                var q = new List<string>(); do { q.Add(lines[i++].TrimStart()[1..].TrimStart(' ')); } while (i < lines.Length && lines[i].TrimStart().StartsWith('>'));
                yield return new("quote", string.Join("\n", q)); continue;
            }
            if (Heading(l)) { i++; yield return new("heading", l.TrimStart('#').TrimStart()); continue; }
            var body = new List<string> { l }; i++;
            while (i < lines.Length && !string.IsNullOrWhiteSpace(lines[i]) && !Fence(lines[i], out _, out _) && !Heading(lines[i]) && !Rule(lines[i]) && !lines[i].TrimStart().StartsWith('>') && !TableAt(lines, i)) body.Add(lines[i++]);
            yield return new("text", string.Join("\n", body.Select(x => x.StartsWith("- ") || x.StartsWith("* ") ? "•  " + x[2..] : x)));
        }
    }
    internal static TextBlock Text(string value, double size = 14, string tone = "ink", bool bold = false)
    {
        var t = new TextBlock { Text = value, FontSize = size, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
            TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.None, LineHeight = size * 1.55, VerticalAlignment = VerticalAlignment.Top };
        t.SetResourceReference(TextBlock.ForegroundProperty, tone); return t;
    }
    static TextBlock Inline(string value, double size = 14, string tone = "ink", bool bold = false)
    {
        var t = Text("", size, tone, bold); int k = 0;
        foreach (Match m in Span.Matches(value)) { if (m.Index > k) t.Inlines.Add(new Run(value[k..m.Index])); t.Inlines.Add(m.Value[0] == '`' ? new Run(m.Value[1..^1]) { FontFamily = Mono } : new Bold(new Run(m.Value[2..^2]))); k = m.Index + m.Length; }
        if (k < value.Length) t.Inlines.Add(new Run(value[k..])); return t;
    }
    static readonly FontFamily Mono = new("Cascadia Mono, Consolas, Microsoft YaHei UI");
    internal static UIElement View(string raw, Func<string, Action, Button> button, Action<string> copy)
    {
        // Never present a truncated fence as a complete, copyable code block.
        if (raw.Length > DisplayLimit) return Text(raw[..DisplayLimit] + "\n…（长消息仅预览；可复制或导出全文）");
        var blocks = Parse(raw).Take(65).ToList(); if (blocks.Count > 64) return Text(raw);
        var panel = new StackPanel();
        foreach (var b in blocks)
        {
            FrameworkElement content;
            if (b.Kind == "code")
            {
                var header = new DockPanel(); var copyBtn = button("复制代码", () => copy(b.Text)); DockPanel.SetDock(copyBtn, Dock.Right); header.Children.Add(copyBtn);
                header.Children.Add(Text(b.Info == "" ? "代码" : b.Info, 11, "brand", true));
                var code = Text(b.Text, 12.5); code.FontFamily = Mono; code.TextWrapping = TextWrapping.NoWrap;
                var group = new StackPanel(); group.Children.Add(header); group.Children.Add(new ScrollViewer { Content = code, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled });
                var box = new Border { Padding = new Thickness(12, 6, 12, 10), Child = group, CornerRadius = new CornerRadius(5) }; box.SetResourceReference(Border.BackgroundProperty, "surface2"); content = box;
            }
            else if (b.Kind == "table")
            {
                var grid = new Grid(); int width = b.Rows[0].Length;
                for (int j = 0; j < width; j++) grid.ColumnDefinitions.Add(new());
                for (int r = 0; r < b.Rows.Count; r++)
                {
                    grid.RowDefinitions.Add(new() { Height = GridLength.Auto });
                    for (int c = 0; c < width; c++) { var value = c < b.Rows[r].Length ? b.Rows[r][c] : ""; var cell = new Border { Child = Inline(value, 13, r == 0 ? "brand" : "ink", r == 0), Padding = new Thickness(5, 4, 7, 4), BorderThickness = new Thickness(0, 0, 0, 1) }; cell.SetResourceReference(Border.BorderBrushProperty, "hair"); Grid.SetColumn(cell, c); Grid.SetRow(cell, r); grid.Children.Add(cell); }
                }
                content = grid;
            }
            else if (b.Kind == "quote") { var box = new Border { Child = Inline(b.Text, 14, "secondary"), BorderThickness = new Thickness(3, 0, 0, 0), Padding = new Thickness(12, 2, 0, 2) }; box.SetResourceReference(Border.BorderBrushProperty, "accent"); content = box; }
            else content = Inline(b.Text, b.Kind == "heading" ? 17 : 14, "ink", b.Kind == "heading");
            content.Margin = new Thickness(0, 3, 0, 5); panel.Children.Add(content);
        }
        return panel;
    }
}
