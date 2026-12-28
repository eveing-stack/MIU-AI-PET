using System;using System.Linq;using System.Text;using System.Windows;using System.Windows.Controls;using System.Windows.Documents;using System.Windows.Input;using System.Windows.Media;using System.Windows.Automation;using System.Runtime.InteropServices;
namespace Miu;
internal sealed class MessageReader:RichTextBox {
 readonly Action<string> openLink;
 readonly StickerEngine stickers; int richViews; readonly Action<string> copy;string raw="";bool live;static readonly FontFamily Mono=new("Cascadia Mono, Consolas, Microsoft YaHei UI");
 internal MessageReader(string text,Action<string> copier,bool markdown=true,bool streaming=false,StickerEngine stickers=null,Action<string> openLink=null){this.openLink=openLink;this.stickers=stickers;copy=copier;live=streaming;IsReadOnly=true;
 // WPF undo tries to serialize embedded players when a live reply is replaced.
 IsUndoEnabled=false;IsDocumentEnabled=true;IsReadOnlyCaretVisible=false;AcceptsReturn=false;AcceptsTab=false;FocusVisualStyle=null;Cursor=Cursors.IBeam;Padding=new Thickness(0);BorderThickness=new Thickness(0);Background=Brushes.Transparent;VerticalScrollBarVisibility=HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;HorizontalContentAlignment=HorizontalAlignment.Stretch;VerticalContentAlignment=VerticalAlignment.Top;FontFamily=new FontFamily("Segoe UI Variable Text, Microsoft YaHei UI, Segoe UI");FontSize=14;SetResourceReference(ForegroundProperty,"ink");AutomationProperties.SetName(this,Words.T("可选择的消息正文"));var fd=new FlowDocument{PagePadding=new Thickness(0),FontFamily=FontFamily,FontSize=FontSize,LineHeight=21,TextAlignment=TextAlignment.Left};fd.SetResourceReference(FlowDocument.ForegroundProperty,"ink");Document=fd;
 var menu=Material.Flyout(null,226);
 var sel=Material.MenuAction("复制选中文字","\uE8C8","Ctrl+C");sel.Click+=(o,k)=>CopySelection();
 var full=Material.MenuAction("复制整条消息","\uE8A5");full.Click+=(o,k)=>{if(raw.Length>0)copy(raw);};
 var all=Material.MenuAction("全选本条消息","\uE8B3","Ctrl+A");all.Click+=(o,k)=>SelectAll();menu.Items.Add(sel);menu.Items.Add(full);
 if(markdown){
    var save=Material.MenuAction("另存为 Markdown…","\uE74E");
    save.Click+=(o,k)=>ChatCopy.SaveMarkdown(Window.GetWindow(this),MarkdownV4.DocumentText(raw));
    menu.Items.Add(save);
 }
 menu.Items.Add(new Separator());menu.Items.Add(all);menu.Opened+=(o,k)=>sel.IsEnabled=!Selection.IsEmpty;ContextMenu=menu;ContextMenuOpening+=(_,_)=>{if(Window.GetWindow(this) is {} owner)menu.Resources=owner.Resources;};CommandBindings.Add(new CommandBinding(ApplicationCommands.Copy,(_,args)=>{CopySelection();args.Handled=true;},(_,args)=>{args.CanExecute=!Selection.IsEmpty;args.Handled=true;}));PreviewKeyDown+=(o,k)=>{if(Keyboard.Modifiers==ModifierKeys.Control&&k.Key==Key.C&&!Selection.IsEmpty){CopySelection();k.Handled=true;}};PreviewMouseWheel+=(o,k)=>{var parent=OuterScroll();if(parent!=null&&parent.ScrollableHeight>0){parent.ScrollToVerticalOffset(Math.Clamp(parent.VerticalOffset-k.Delta*.6,0,parent.ScrollableHeight));k.Handled=true;}};SetContent(text,markdown);}
 // A RichTextBox requests the whole line even for a single glyph. Measure the same
 // runs and inline views that it displays, leaving the parent to constrain long messages.
 internal void FitBubble(double dpi){
    MaxWidth=double.PositiveInfinity;
    if(Document.Blocks.FirstBlock is Paragraph only&&only==Document.Blocks.LastBlock&&only.Margin.Left==0)
        only.Margin=new Thickness(0);
    // Bound layout work even when tokens arrive one at a time.
    if(raw.Length>(live?180:1800))return;
    double line=0,longest=0;
    void MeasureRuns(InlineCollection parts){
        foreach(var item in parts){
            if(item is InlineUIContainer view){
                view.Child.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
                line+=view.Child.DesiredSize.Width;
            }else if(item is Span span)MeasureRuns(span.Inlines);
            else if(item is Run run){
                var face=new Typeface(run.FontFamily,run.FontStyle,run.FontWeight,run.FontStretch);
                var lines=run.Text.ReplaceLineEndings("\n").Split('\n');
                for(int i=0;i<lines.Length;i++){
                    if(i>0){longest=Math.Max(longest,line);line=0;}
                    if(lines[i].Length>0)line+=new FormattedText(lines[i],System.Globalization.CultureInfo.CurrentUICulture,
                        FlowDirection.LeftToRight,face,run.FontSize,Brushes.Black,null,TextFormattingMode.Display,dpi).WidthIncludingTrailingWhitespace;
                }
            }
            if(line>680)return;
        }
    }
    foreach(var block in Document.Blocks){
        if(block is not Paragraph paragraph)return;
        line=paragraph.Margin.Left+paragraph.Margin.Right;
        MeasureRuns(paragraph.Inlines);
        longest=Math.Max(longest,line);
        if(longest>680)return;
    }
    MaxWidth=Math.Ceiling(longest)+12;
 }
 ScrollViewer OuterScroll(){DependencyObject p=VisualTreeHelper.GetParent(this);while(p!=null&&p is not ScrollViewer)p=VisualTreeHelper.GetParent(p);return p as ScrollViewer;}
 internal void CopySelection(){if(!Selection.IsEmpty)copy(StickerMessage.Selected(Selection));}
 internal Button CopyButton(bool mine){
    var button=ChatCopy.Icon(mine?"复制":"复制回复",()=>copy(raw));
    button.ToolTip=Words.T(mine?"复制整条消息":"复制回复原文（Markdown）");
    return button;
 }
 void Code(string info,string body){
    bool prompt=info.ToLowerInvariant() is "prompt" or "提示词";
    bool plain=info.ToLowerInvariant() is "text" or "plaintext";
    bool md=info.ToLowerInvariant() is "markdown" or "md";
    string label=md?"复制 Markdown":prompt?"复制提示词":plain?"复制文本":"复制代码";
    var head=new DockPanel();
    var button=ChatCopy.Icon(label,()=>copy(body),true);
    button.IsEnabled=body.Length>0;
    DockPanel.SetDock(button,Dock.Right);head.Children.Add(button);
    if(md){
        var save=new Button{Content="\uE74E",ToolTip=Words.T("另存为 Markdown…"),FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
            FontSize=13,Width=27,Height=26,MinHeight=24,Padding=new Thickness(0),Margin=new Thickness(0)};
        save.SetResourceReference(StyleProperty,"auxBtn");
        AutomationProperties.SetName(save,Words.T("另存为 Markdown…"));
        save.Click+=(_,ev)=>{ev.Handled=true;ChatCopy.SaveMarkdown(Window.GetWindow(this),body);};
        DockPanel.SetDock(save,Dock.Right);head.Children.Add(save);
    }
    string title=md?"Markdown":info.Length==0?Words.T("代码"):info=="prompt"?Words.T("提示词"):info;
    var name=MarkdownV4.Text(title,12,"muted",true);name.TextWrapping=TextWrapping.NoWrap;
    name.Margin=new Thickness(9,0,3,0);name.VerticalAlignment=VerticalAlignment.Center;
    head.Children.Add(name);
    var top=new Border{Child=head,CornerRadius=new CornerRadius(8,8,0,0),Padding=new Thickness(1,2,4,1)};
    top.SetResourceReference(Border.BackgroundProperty,"surface2");
    Document.Blocks.Add(new BlockUIContainer(top){Margin=new Thickness(0,6,0,0)});
    string shown=body.Length>MarkdownV4.DisplayLimit?body[..MarkdownV4.DisplayLimit]+"\n…"+Words.T("仅显示开头，复制可获取完整内容。"):body;
    var code=new Paragraph(new Run(shown)){FontFamily=(prompt||plain)?FontFamily:Mono,FontSize=13.5,
        Margin=new Thickness(0,0,0,6),Padding=new Thickness(10,6,10,9)};
    code.SetResourceReference(Paragraph.BackgroundProperty,"surface2");
    Document.Blocks.Add(code);
 }
 static readonly System.Text.RegularExpressions.Regex Formatting=new(
    @"`[^`\n]+`|\*\*[^*\n]+\*\*|\[(?<label>[^\]\r\n]+)\]\((?<url>(?i:https?://)[^\s()]+)\)",
    System.Text.RegularExpressions.RegexOptions.NonBacktracking|System.Text.RegularExpressions.RegexOptions.CultureInvariant);
 void InlineText(Paragraph para,string text){
    int i=0;
    foreach(System.Text.RegularExpressions.Match m in Formatting.Matches(text)){
        if(m.Index>i)StickerMessage.Add(para,text[i..m.Index],stickers,ref richViews);
        if(m.Value[0]=='`')para.Inlines.Add(new Run(m.Value[1..^1]){FontFamily=Mono});
        else if(m.Value[0]=='*')para.Inlines.Add(new Bold(new Run(m.Value[2..^2])));
        else if(openLink!=null&&(m.Index==0||text[m.Index-1]!='!')&&
                Uri.TryCreate(m.Groups["url"].Value,UriKind.Absolute,out var url)&&Browser.Allowed(url)){
            var link=new Hyperlink(new Run(m.Groups["label"].Value)){ToolTip=url.AbsoluteUri,Cursor=Cursors.Hand};
            link.SetResourceReference(ForegroundProperty,"brand");
            link.Click+=(_,k)=>{k.Handled=true;openLink(url.AbsoluteUri);};
            para.Inlines.Add(link);
        }else para.Inlines.Add(new Run(m.Value));
        i=m.Index+m.Length;
    }
    if(i<text.Length)StickerMessage.Add(para,text[i..],stickers,ref richViews);
 }
 Paragraph P(string t,bool style=true){var p=new Paragraph{Margin=new Thickness(0,2,0,4)};if(style)InlineText(p,t);else StickerMessage.Add(p,t,stickers,ref richViews);return p;}
 void Render(MarkdownV4.Block block){
    if(block.Kind=="table"){
        var table=new Table{CellSpacing=0,Margin=new Thickness(0,3,0,6)};for(int i=0;i<block.Rows[0].Length;i++)table.Columns.Add(new TableColumn());var rg=new TableRowGroup();table.RowGroups.Add(rg);for(int i=0;i<block.Rows.Count;i++){var row=new TableRow();foreach(var cell in block.Rows[i].Take(block.Rows[0].Length)){var c=new TableCell(P(cell)){Padding=new Thickness(3),BorderThickness=new Thickness(0,0,0,1)};c.SetResourceReference(TableCell.BorderBrushProperty,"hair");if(i==0)c.FontWeight=FontWeights.SemiBold;row.Cells.Add(c);}rg.Rows.Add(row);}Document.Blocks.Add(table);return;
    }
    if(block.Kind=="code"){
        // Never offer a copy button for a still-arriving fragment.
        if(!live)Code(block.Info,block.Text);
        else Document.Blocks.Add(P(block.Text,false));
        return;
    }
    var par=P(block.Text);
    if(block.Kind=="heading"){par.FontSize=17;par.FontWeight=FontWeights.SemiBold;}
    if(block.Kind=="quote"){par.Margin=new Thickness(8,3,0,4);par.SetResourceReference(Paragraph.ForegroundProperty,"secondary");}
    Document.Blocks.Add(par);
 }

 // Streaming blocks have one FlowDocument block each. Keep finished paragraphs and tables
 // in place while the last line is growing, including when it becomes a table or code fence.
 readonly System.Collections.Generic.List<(MarkdownV4.Block part,int views)> streamed=new();
 internal void SetContent(string text,bool markdown=false){
    text??="";
    if(raw==text&&Document.Blocks.Count>0)return;
    raw=text;
    if(live&&text.Length>MarkdownV4.DisplayLimit)text=WorkView.L("…（仅显示末段）\n","… (showing latest text only)\n")+text[^MarkdownV4.DisplayLimit..];
    using var change=DeclareChangeBlock();
    int kept=0;
    if(!live){
        richViews=0;Document.Blocks.Clear();
        if(!markdown){
            Document.Blocks.Add(P(text.Length>MarkdownV4.DisplayLimit?text[..MarkdownV4.DisplayLimit]+"\n…（可复制整条消息）":text,false));return;
        }
    }
    int remaining=live?text.Length:MarkdownV4.DisplayLimit;
    int count=0;
    foreach(var block in MarkdownV4.Parse(text)){
        if((!live&&remaining<=0)||++count>300){
            if(!live)Document.Blocks.Add(P(WorkView.L("…（复制整条消息可获取全文）","… (Copy the message for the full text.)"),false));break;
        }
        remaining-=block.Text.Length;
        if(live){
            if(kept<streamed.Count){
                var old=streamed[kept].part;
                if(old.Kind==block.Kind&&old.Text==block.Text&&old.Info==block.Info){kept++;continue;}
            }
            TrimStream(kept);
        }
        if(!live&&remaining<0&&block.Kind!="code"){
            Document.Blocks.Add(P(block.Text[..(block.Text.Length+remaining)]+WorkView.L("\n…（复制整条消息可获取全文）","\n… (Copy the message for the full text.)"),false));break;
        }
        Render(block);
        if(live){streamed.Add((block,richViews));kept++;}
    }
    if(live)TrimStream(kept);
    if(Document.Blocks.Count==0)Document.Blocks.Add(P("",false));
 }
 void TrimStream(int kept){
    while(streamed.Count>kept){
        streamed.RemoveAt(streamed.Count-1);
        Document.Blocks.Remove(Document.Blocks.LastBlock);
    }
    if(kept==0&&Document.Blocks.Count>0)Document.Blocks.Clear();
    richViews=kept>0?streamed[kept-1].views:0;
 }
}
