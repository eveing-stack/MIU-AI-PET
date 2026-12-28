using System;using System.IO;using System.Linq;using System.Threading;using System.Threading.Tasks;using System.Collections.Generic;using System.Windows;using System.Windows.Controls;using System.Windows.Input;using System.Windows.Media;using System.Windows.Media.Imaging;using Microsoft.Win32;using static Miu.WorkView;
namespace Miu {sealed partial class Engine {public Attachments326 Attachments;public bool HandlingMedia326;internal CodexBridge326 Bridge;public void ShowMultimodal326(string text)=>BubbleResult(text);public string[] AttachmentPictures326(MediaAsset326 a){if(a.Kind=="图片"&&File.Exists(Attachments.Thumb(a)))return new[]{Attachments.Thumb(a)};if(a.Kind=="视频"){lock(FramesByAsset){if(FramesByAsset.TryGetValue(a.Id,out var images))return images.Where(File.Exists).ToArray();}var dir=FrameFolder(a);if(Directory.Exists(dir)&&File.Exists(Path.Combine(dir,"frames.json"))){try{return (System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(dir,"frames.json"))) as System.Text.Json.Nodes.JsonArray??new()).Select(x=>U.S(x,"file")).Where(n=>Path.GetFileName(n)==n&&n.StartsWith("frame-")).Select(n=>Path.Combine(dir,n)).Where(File.Exists).Take(16).ToArray();}catch(System.Text.Json.JsonException){}}}return Array.Empty<string>();}internal readonly Dictionary<string,string[]> FramesByAsset=new();internal void InitMedia326(){Attachments=new Attachments326(this);Attachments.AV326=AnalyzeAv326;Bridge=new CodexBridge326(Path.Combine(S.OutputRoot,"codex-tasks"));Bridge.Changed+=id=>{if(Application.Current?.Dispatcher is {} dispatcher&&!dispatcher.HasShutdownStarted)dispatcher.BeginInvoke(new Action(()=>{if(Shutting||id=="")return;try{var t=Bridge.Read(id);Event("Codex · "+t.Title+" · "+t.State);}catch(IOException){}}));};}
 internal void OpenTask326(string text,bool design){var w=Bridge326.Open(Bridge,Desk.IsVisible?Desk:null,text,design,design?Attachments.Pending(Books.Session).Select(Attachments.PathOf).Where(File.Exists).ToArray():Array.Empty<string>());w.Activate();}internal void StopTasks326(){if(Bridge==null)return;foreach(var item in Bridge.Query().Where(x=>!string.IsNullOrWhiteSpace(x.ActiveTurn)))_=Interrupt326(item.Key);}async Task Interrupt326(string id){try{await Bridge.InterruptAsync(id);Event("已向所属 Codex 会话请求中断");}catch(Exception ex){Event("中断请求："+U.Safe(ex.Message));}}
 internal static readonly Dictionary<string,string> MediaCommands=new(){["image"]="添加图片",["video"]="视频分析",["document"]="附件分析",["audio"]="附件分析",["prompt"]="创作与提示词",["imageprompt"]="创作与提示词",["videoprompt"]="创作与提示词",["shotlist"]="视频分析",["keyframes"]="视频分析",["ocr"]="附件分析",["designreview"]="创作与提示词",["compare"]="附件分析",["summarize"]="附件分析",["transcribe"]="视频分析",["generate"]="创作与提示词",["attachments"]="附件分析",["promptlibrary"]="创作与提示词"};}
sealed partial class Desk {void MediaLibrary326(){body=SegmentR(canvas,"本次对话的素材","编号属于当前会话；关闭气泡或重开主窗口不会重排。选择一项可查看之前的本地结果。");Check("keepAttachmentCopy","在 MIU 素材目录保留原始附件副本");Check("attachmentsLocalOnly","仅本机解析，不发送给模型");var q=Field("筛选文件名或查询内容");var list=new ListBox{MinHeight=90,MaxHeight=200,DisplayMemberPath="Label"};body.Children.Add(list);var selected=new TextBlock{TextWrapping=TextWrapping.Wrap};selected.SetResourceReference(TextBlock.ForegroundProperty,"muted");body.Children.Add(selected);var role=Field("参考用途（如 构图 / IP / LOGO / 产品 / 文案）");var output=Field("本地提取与来源","",5);output.IsReadOnly=true;void Refresh(){if(page!="附件分析")return;var id=(list.SelectedItem as MediaAsset326)?.Id;var rows=e.Attachments.All(e.Books.Session).Where(x=>(x.Label+x.Tag+x.Summary).Contains(q.Text,StringComparison.OrdinalIgnoreCase)||!string.IsNullOrWhiteSpace(q.Text)&&e.Attachments.Retrieve(x,q.Text,5000).Any(ch=>ch.Text.Contains(q.Text,StringComparison.OrdinalIgnoreCase))).ToArray();list.ItemsSource=rows;list.SelectedItem=rows.FirstOrDefault(x=>x.Id==id)??rows.FirstOrDefault();}list.SelectionChanged+=(o,k)=>{if(list.SelectedItem is MediaAsset326 a){selected.Text=a.Tag+"   ·   "+a.State+"   ·   "+a.Size.ToString("N0")+" B\n"+a.Summary;role.Text=a.Role;output.Text=string.Join("\n\n",e.Attachments.Retrieve(a,q.Text).Select(x=>x.Source+"\n"+x.Text));}};list.Loaded+=(o,k)=>{e.Attachments.Changed-=Refresh;e.Attachments.Changed+=Refresh;Refresh();};list.Unloaded+=(o,k)=>e.Attachments.Changed-=Refresh;q.TextChanged+=(o,k)=>Refresh();Buttons(("添加文件",()=>SharedAttachments326.Pick(e)),("添加文件夹…",()=>SharedAttachments326.Folder(e)),("加入本次发送",()=>{if(list.SelectedItem is MediaAsset326 a)e.Attachments.Choose(a.Id,true);}),("移出待发送",()=>{if(list.SelectedItem is MediaAsset326 a)e.Attachments.Choose(a.Id,false);}),("保存用途",()=>{if(list.SelectedItem is MediaAsset326 a)e.Attachments.SetRole(a,role.Text);}),("预览",()=>{if(list.SelectedItem is MediaAsset326 a)SharedAttachments326.Preview(e,a);}),("重新定位…",()=>Run(async()=>{if(list.SelectedItem is not MediaAsset326 a)return;var f=OpenFile("同一原始文件|*.*");if(f!=null)await e.Attachments.Relocate(a,f,jobs.Token);})),("本机 OCR",()=>Run(async()=>{if(list.SelectedItem is MediaAsset326 a&&File.Exists(e.Attachments.Thumb(a)))output.Text=await MediaTools.Parse("ocr",e.Attachments.Thumb(a),jobs.Token);else Note("该项没有可识别的图像预览");})),("在聊天中继续",()=>Select("聊天")));Refresh();}
 string initialCreativeMode;
 void Creative326(){
    var setup=new StackPanel{Margin=new Thickness(0,6,0,0)};
    var controls=new StackPanel();setup.Children.Add(Pane(controls,16));
    var top=new DockPanel();controls.Children.Add(top);
    var add=Command(Words.T("添加参考"),"\uE710",()=>SharedAttachments326.Pick(e),"uiButton");
    DockPanel.SetDock(add,Dock.Right);top.Children.Add(add);
    top.Children.Add(Text(L("参考素材","References"),18));
    var refs=new WrapPanel{Margin=new Thickness(0,9,0,0)};
    controls.Children.Add(new ScrollViewer{Content=refs,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=100});
    void ShowSources(){
        refs.Children.Clear();
        var items=e.Attachments.Pending(e.Books.Session);
        if(items.Count==0)refs.Children.Add(Text(L("选择图片、视频或文档，为提示词提供参考。","Choose images, video or documents to guide the prompt."),13,"muted",true));
        foreach(var a in items){
            var tile=Btn("",()=>SharedAttachments326.Preview(e,a));
            System.Windows.Automation.AutomationProperties.SetName(tile,a.Label);
            var row=new StackPanel{Orientation=Orientation.Horizontal};
            if(SharedAttachments326.Cover(e,a,84) is {} picture)row.Children.Add(new Image{Source=picture,Width=40,Height=30,Stretch=Stretch.Uniform});
            var label=Text(a.Label,12,"secondary");label.MaxWidth=150;label.Margin=new Thickness(6,0,3,0);row.Children.Add(label);
            tile.Content=row;tile.ToolTip=a.Label;tile.Padding=new Thickness(4,2,6,2);refs.Children.Add(tile);
        }
    }
    setup.Loaded+=(_,_)=>{e.Attachments.Changed-=ShowSources;e.Attachments.Changed+=ShowSources;ShowSources();};
    setup.Unloaded+=(_,_)=>e.Attachments.Changed-=ShowSources;
    controls.Children.Add(LinkR(L("从当前对话选择  ›","Choose from this chat  ›"),()=>Select("附件分析")));
    body=controls;
    var kind=Choice("分析方式",new[]{"图片提示词反推","视频提示词反推","视频运镜与分镜反推","专业设计审查","多参考素材对比","文档方案与海报文案"},
        initialCreativeMode??(e.Attachments.Pending(e.Books.Session).Any(a=>a.Kind=="视频")?"视频提示词反推":"图片提示词反推"));
    initialCreativeMode=null;
    var adapter=Choice("目标表达",new[]{"自然语言 / Image 2.6","通用图像提示词","Midjourney","FLUX / Stable Diffusion","ComfyUI 工作流描述","Grok Video 3.5（自然语言）","Seedance 2.5（自然语言）"});
    var ratio=Field("画面比例（可选）");ratio.Tag="16:9  /  9:16  /  1:1";
    var intent=Field("创作要求","",3);intent.MinHeight=85;intent.MaxHeight=175;intent.Padding=new Thickness(6,3,6,3);
    intent.Tag=L("希望保留哪些细节？","What details should stay the same?");
    var generate=Command(L("生成结果","Generate"),"\uE768",null,"primaryBtn");
    generate.Margin=new Thickness(0,9,0,1);controls.Children.Add(generate);
    var right=new StackPanel{Margin=new Thickness(0,10,0,0)};
    var heading=new DockPanel();right.Children.Add(heading);
    var draft=Input(Words.T("提示词编辑器 · 可编辑中英文和负面约束"),L("生成后可以在这里编辑，也可以直接粘贴提示词。","Edit the result here, or paste your own prompt."));
    draft.AcceptsReturn=true;draft.TextWrapping=TextWrapping.Wrap;draft.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
    draft.VerticalContentAlignment=VerticalAlignment.Top;draft.MinHeight=245;draft.MaxHeight=394;
    draft.Padding=new Thickness(8,6,8,6);draft.Margin=new Thickness(0,10,0,8);
    var copy=Command(Words.T("复制"),"\uE8C8",()=>ChatCopy.Text(draft.Text,Note));
    DockPanel.SetDock(copy,Dock.Right);heading.Children.Add(copy);
    heading.Children.Add(Text(L("提示词编辑器","Prompt editor"),18));
    var thinking=new ThinkingIndicator();right.Children.Add(thinking);right.Children.Add(draft);
    var actions=new WrapPanel();right.Children.Add(actions);
    body=right;
    var versions=new StackPanel{Margin=new Thickness(0,10,0,0)};right.Children.Add(versions);body=versions;
    var hist=Choice("收藏与版本",Array.Empty<string>());body=right;
    string previous="";List<string[]> items=null;
    void Refresh(){
        items=e.Attachments.Prompts();
        hist.ItemsSource=items.Select(x=>Words.T(x[1])+"  ·  "+(DateTimeOffset.TryParse(x[3],out var date)?date.ToLocalTime().ToString("yyyy-MM-dd  HH:mm"):x[3])).ToArray();
        versions.Visibility=items.Count==0?Visibility.Collapsed:Visibility.Visible;
        if(previous!="")hist.SelectedIndex=items.FindIndex(x=>x[0]==previous);
    }
    hist.SelectionChanged+=(_,_)=>{if(hist.SelectedIndex>=0){var row=items[hist.SelectedIndex];previous=row[0];draft.Text=row[2];}};
    Refresh();
    var message=Text("",13,"secondary",true);message.Margin=new Thickness(0,5,0,2);right.Children.Add(message);
    var tip=Text(L("提示词根据可见画面推断，不包含原始生成参数。","Prompts describe the visible result. Original generation settings are unknown."),12,"muted",true);
    tip.Margin=new Thickness(0,10,0,0);right.Children.Add(tip);
    var save=Btn("保存新版本",()=>{previous=e.Attachments.SavePrompt((string)kind.SelectedItem,draft.Text,previous);Refresh();message.Text=L("已保存到收藏与版本。","Version saved.");});
    var export=Btn("导出 TXT / Markdown",()=>{var file=Save("MIU-Prompt.md","Markdown|*.md|Text|*.txt");if(file!=null)File.WriteAllText(file,draft.Text);});
    var codex=Btn("提交给 Codex…",()=>e.OpenTask326(draft.Text,true));
    actions.Children.Add(save);actions.Children.Add(export);actions.Children.Add(codex);
    void Enable(){copy.IsEnabled=actions.IsEnabled=!string.IsNullOrWhiteSpace(draft.Text)&&!draft.IsReadOnly;}
    draft.TextChanged+=(_,_)=>Enable();Enable();
    var stop=Command(L("停止生成","Stop"),"\uE71A",()=>e.ChatCancel.Cancel(),"uiButton");
    stop.Visibility=Visibility.Collapsed;controls.Children.Add(stop);
    generate.Click+=(_,_)=>Run(async()=>{
        if(e.Busy){message.Text=L("请等当前回复结束。","Wait for the current reply to finish.");return;}
        if(!SharedAttachments326.Has(e)){message.Text=L("请先选择参考素材。","Select references first.");return;}
        string sid=e.Books.Session,query="select id,body from miu_analysis326 where sid="+Db.Q(sid)+" order by at desc limit 1";
        var before=e.Books.Read(query).FirstOrDefault()?[0];
        bool reverse=kind.SelectedItem is "图片提示词反推" or "视频提示词反推" or "视频运镜与分镜反推";
        var prompt=(string)kind.SelectedItem+"。目标："+(string)adapter.SelectedItem+"。仅用该目标实际支持的语法；未知参数不要添加。\n"+intent.Text+
            "\n比例建议："+ratio.Text+"。依 @图片 或 @视频 编号与角色绑定参考；不要改变品牌原 Logo。"+(reverse?"":"区分观察和推测。")+(Words.English?" Answer in English unless otherwise requested.":"");
        draft.IsReadOnly=true;Enable();hist.IsEnabled=false;message.Text="";
        generate.Visibility=Visibility.Collapsed;stop.Visibility=Visibility.Visible;thinking.SetWaiting(true);
        try{
            await SharedAttachments326.TrySendAsync(e,prompt);
            if(sid!=e.Books.Session)return;
            var rows=e.Books.Read(query);
            if(rows.Count>0&&rows[0][0]!=before){draft.Text=rows[0][1];hist.SelectedIndex=-1;previous="";}
            else message.Text=L("未生成新内容，原稿已保留。请检查所选素材和模型。","No result. Your draft is unchanged. Check the references and model.");
        }finally{
            thinking.SetWaiting(false);generate.Visibility=Visibility.Visible;stop.Visibility=Visibility.Collapsed;
            draft.IsReadOnly=false;hist.IsEnabled=true;Enable();
        }
    });
    body=canvas;canvas.Children.Add(SliceSplit(setup,right,1.01,724));
 }
}}
