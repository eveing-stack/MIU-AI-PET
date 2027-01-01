using System;using System.Collections.Generic;using System.Globalization;using System.Linq;using System.Windows;using System.Windows.Controls;using System.Windows.Automation;using System.Windows.Threading;
namespace Miu;
sealed partial class Desk {
 void Personality328Page(){body=SegmentR(canvas,"交流风格","保留你原有的角色与系统提示词，只增加简短的语气偏好。百分比是表达倾向，不是人的真实情绪。");var preset=Choice("人格预设",Persona328.Profiles.Select(x=>x.Name),U.S(s.P,Persona328.PresetKey,"自然伙伴"));var nick=Field("专属称呼（空白时不用称呼）",Persona328.Preferred(s,e.Books));var knobs=new List<Slider>();var all=new StackPanel();body.Children.Add(all);for(int i=0;i<Persona328.Dials.Length;i++){var d=Persona328.Dials[i];var row=new Grid{Margin=new Thickness(0,3,0,3)};row.ColumnDefinitions.Add(new(){Width=new GridLength(130)});row.ColumnDefinitions.Add(new(){MaxWidth=345});row.ColumnDefinitions.Add(new(){Width=new GridLength(55)});var label=Ink(d.Label,13);row.Children.Add(label);var slide=new Slider{Style=(Style)FindResource("personaSlider"),IsMoveToPointEnabled=true,Minimum=0,Maximum=100,Value=Persona328.Value(s.P,i),TickFrequency=1,IsSnapToTickEnabled=true,ToolTip=Words.T(d.Low)+"  ↔  "+Words.T(d.High)};AutomationProperties.SetName(slide,Words.T(d.Label));Grid.SetColumn(slide,1);row.Children.Add(slide);var val=Ink(((int)slide.Value).ToString(),12,"muted");val.HorizontalAlignment=HorizontalAlignment.Right;Grid.SetColumn(val,2);row.Children.Add(val);slide.ValueChanged+=(o,k)=>val.Text=((int)slide.Value).ToString();knobs.Add(slide);all.Children.Add(row);}var emoji=Choice("Emoji 使用频率",new[]{"关闭","较少","自然","丰富","自定义"},s.P["emojiLevel328"]?.ToString()??"自然");var stickers=Choice("动态表情包频率",new[]{"关闭","较少","自然","丰富","自定义"},s.P["stickerLevel328"]?.ToString()??"较少");void ApplyRate(ComboBox c,int i){int n=c.SelectedIndex switch{0=>0,1=>10,2=>35,3=>75,_=>-1};if(n>=0)knobs[i].Value=n;}emoji.SelectionChanged+=(o,k)=>ApplyRate(emoji,7);stickers.SelectionChanged+=(o,k)=>ApplyRate(stickers,8);preset.SelectionChanged+=(o,k)=>{var item=Persona328.Profiles[Math.Max(0,preset.SelectedIndex)];if(item.Name=="用户自定义")return;for(int i=0;i<knobs.Count;i++)knobs[i].Value=i<item.Values.Length?item.Values[i]:50;emoji.SelectedIndex=4;stickers.SelectedIndex=4;};var preview=Ink("",13,"secondary");body.Children.Add(preview);void SavePersona(){var name=nick.Text.Trim();if(name!=""&&!Persona328.ValidName(name))throw new ArgumentException("称呼需为 1–32 个普通字符。");s.P["user"]=name;s.P["moodNoNickname"]=name=="";s.P[Persona328.PresetKey]=preset.SelectedItem.ToString();for(int i=0;i<knobs.Count;i++)s.P[Persona328.Dials[i].Key]=(int)knobs[i].Value;s.P["emojiLevel328"]=emoji.SelectedItem.ToString();s.P["stickerLevel328"]=stickers.SelectedItem.ToString();s.Save();}Buttons(("应用人格",()=>{SavePersona();Note("人设已应用到后续聊天与陪伴");}),("本地表达预览",()=>{SavePersona();string text=knobs[2].Value>60?"忙完啦？灵感是不是又跑去度假了。":knobs[0].Value>65?"忙完了就歇一会儿吧。":"忙完啦？";preview.Text=Persona328.Render("{{user_preferred_name}}，"+text,s,e.Books).TrimStart('，');}),("用当前人设试聊",()=>{SavePersona();e.Open("聊天");}));}
 string selectedBuiltin,stickerQuery="",stickerGroup="全部";
 double stickerOffset,unfilteredStickerOffset;
 void StickerManagement328(){
    var library=e.Stickers.Search("","MIU");
    StickerAsset selected=null;
    var title=new DockPanel{Margin=new Thickness(0,7,0,10)};
    var tools=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};
    tools.Children.Add(WorkView.Command(WorkView.L("选择 Emoji","Emoji"),"\uE76E",()=>StickerPicker.Open(e,null,true)));
    tools.Children.Add(WorkView.Command(WorkView.L("导入与管理","Import & manage"),"\uE8B5",()=>{
        StickerPicker.Manage(e,selected?.Id);
        if(page=="表情包")FreshR(page);
    },"uiButton"));
    DockPanel.SetDock(tools,Dock.Right);title.Children.Add(tools);
    var caption=Ink("",17,"ink",true);
    caption.VerticalAlignment=VerticalAlignment.Center;title.Children.Add(caption);
    var layout=new DockPanel{Margin=new Thickness(1,4,6,4)};
    scroll.VerticalScrollBarVisibility=ScrollBarVisibility.Disabled;
    scroll.Content=layout;
    DockPanel.SetDock(title,Dock.Top);layout.Children.Add(title);
    StickerHistory();
    DockPanel.SetDock(canvas,Dock.Bottom);layout.Children.Add(canvas);
    var details=new StackPanel{Margin=new Thickness(16,0,4,0)};
    var inspector=new ScrollViewer{Content=details,Width=266,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
    DockPanel.SetDock(inspector,Dock.Right);layout.Children.Add(inspector);
    var pane=new DockPanel();
    layout.Children.Add(pane);
    var filter=new DockPanel{Margin=new Thickness(2,0,6,8)};
    var groups=new[]{"全部","收藏","最近"}.Concat(library.Select(x=>x.Category)).Distinct().ToArray();
    var category=new ComboBox{ItemsSource=groups,SelectedItem=groups.Contains(stickerGroup)?stickerGroup:"全部",Width=114,ItemTemplate=Words.Options()};
    var search=new TextBox{Tag=Words.T("搜索名称、标签或心情"),Text=stickerQuery,MaxLength=96,VerticalContentAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,0,0)};
    var clear=LinkR(WorkView.L("清除","Clear"),()=>{category.SelectedIndex=0;search.Clear();search.Focus();});
    AutomationProperties.SetName(search,Words.T("搜索表情"));AutomationProperties.SetName(category,Words.T("分类"));
    DockPanel.SetDock(clear,Dock.Right);filter.Children.Add(clear);filter.Children.Add(category);filter.Children.Add(search);
    DockPanel.SetDock(filter,Dock.Top);pane.Children.Add(filter);
    var gallery=new System.Windows.Controls.Primitives.UniformGrid{Columns=4,VerticalAlignment=VerticalAlignment.Top};
    var list=new ScrollViewer{Content=gallery,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Focusable=false,Background=System.Windows.Media.Brushes.Transparent};
    AutomationProperties.SetName(list,Words.T("贴纸列表"));
    var empty=Ink("",13,"muted");empty.Margin=new Thickness(3,12,0,0);empty.IsHitTestVisible=false;
    pane.Children.Add(new Grid{Children={list,empty}});
    var cells=new List<Button>();
    void FitPreview(){
        if(details.Children.Count==0||details.Children[0] is not PreviewStage stage)return;
        stage.Height=Math.Clamp(inspector.ActualHeight-195,110,189);
        var model=(StickerPlayer)stage.Child;
        model.Width=model.Height=stage.Height-11;
    }
    inspector.SizeChanged+=(_,_)=>FitPreview();
    void SelectSticker(StickerAsset item){
        selected=item;
        selectedBuiltin=item?.Id;
        foreach(var tile in cells){
            bool active=Equals(tile.Tag,selectedBuiltin);
            AutomationProperties.SetItemStatus(tile,active?WorkView.L("已选中","Selected"):"");
            if(active){tile.SetResourceReference(BackgroundProperty,"tint");tile.SetResourceReference(BorderBrushProperty,"brand");}
            else {tile.ClearValue(BackgroundProperty);tile.ClearValue(BorderBrushProperty);}
        }
        details.Children.Clear();
        if(selected==null)return;
        string id=selected.Id;
        string name=Words.T(selected.Name);
        var player=new StickerPlayer(e.Stickers,id,178);
        var replay=WorkView.Command(WorkView.L("重播","Replay"),"\uE72C",player.PlayPreview);
        details.Children.Add(new PreviewStage(player,189));FitPreview();
        var header=new DockPanel{Margin=new Thickness(0,9,0,2)};
        var star=WorkView.Command(Words.T(selected.Favorite?"取消收藏":"收藏"),selected.Favorite?"\uE735":"\uE734",()=>{
            try{
                var next=!selected.Favorite;
                e.Stickers.Favorite(id,next);
                if(stickerGroup=="收藏")Populate();else SelectSticker(selected with{Favorite=next});
            }catch(Exception ex){Error(ex);}
        },"auxBtn",true);
        DockPanel.SetDock(star,Dock.Right);header.Children.Add(star);
        var label=WorkView.Text(name,17);label.VerticalAlignment=VerticalAlignment.Center;label.ToolTip=name;header.Children.Add(label);
        details.Children.Add(header);
        var actions=new DockPanel{Margin=new Thickness(-2,6,-2,0)};
        DockPanel.SetDock(replay,Dock.Left);actions.Children.Add(replay);
        actions.Children.Add(WorkView.Command(WorkView.L("导出表情…","Export…"),"\uE74E",()=>new StickerExportDialog(this,e.Stickers,selected).ShowDialog(),"primaryBtn"));
        details.Children.Add(actions);
        var note=WorkView.Text(s.Appearance.Plan.Enabled?WorkView.L("按当前外观导出，可调镜头、帧率和时长。","Export your look with a custom camera, frame rate and duration."):
             WorkView.L("已关闭实时 3D。导出时会单独启用显卡。","Real-time 3D is off. Export still uses the GPU."),13,"muted",true);
        note.Margin=new Thickness(0,13,0,9);note.LineHeight=20;details.Children.Add(note);
        details.Children.Add(LinkR("外观工作室",()=>OpenStudio()));
    }
    double thumb=ActualHeight<690?68:82;
    bool restoring=true;
    void Populate(bool initial=false){
        if(stickerQuery==""&&stickerGroup=="全部")unfilteredStickerOffset=stickerOffset;
        stickerQuery=search.Text.Trim();stickerGroup=category.SelectedItem as string??"全部";
        bool filtered=stickerQuery!=""||stickerGroup!="全部";
        double offset=initial?stickerOffset:filtered?0:unfilteredStickerOffset;
        clear.Visibility=filtered?Visibility.Visible:Visibility.Collapsed;
        restoring=true;cells.Clear();gallery.Children.Clear();
        var items=e.Stickers.Search(stickerQuery,stickerGroup).Where(x=>x.Builtin).ToArray();
        caption.Text=WorkView.L("内置表情","Built-in stickers")+"  ·  "+(filtered?items.Length+" / ":"")+library.Count;
        empty.Text=items.Length>0?"":library.Count==0?WorkView.L("在「导入与管理」中恢复 MIU 默认表情。","Restore MIU defaults in Import & manage."):
            WorkView.L("没有匹配的表情。清除筛选后重试。","No matches. Clear the filters and try again.");
        foreach(var item in items){
            var tile=new Button{Tag=item.Id,Margin=new Thickness(3,2,3,2),Padding=new Thickness(2,0,2,5),ToolTip=Words.T(item.Name)};
            var stack=new StackPanel();
            stack.Children.Add(new StickerPlayer(e.Stickers,item.Id,thumb,tile:tile));
            var label=WorkView.Text(Words.T(item.Name),13);label.HorizontalAlignment=HorizontalAlignment.Center;
            stack.Children.Add(label);tile.Content=stack;
            tile.SetResourceReference(StyleProperty,"auxBtn");
            AutomationProperties.SetName(tile,WorkView.L("预览","Preview ")+label.Text);
            tile.Click+=(_,_)=>{SelectSticker(e.Stickers.Get(item.Id)??item);e.Stickers.PlayCue(item.Id);};
            tile.GotKeyboardFocus+=(_,_)=>tile.BringIntoView();
            gallery.Children.Add(tile);cells.Add(tile);
        }
        SelectSticker(items.FirstOrDefault(x=>x.Id==selectedBuiltin)??items.FirstOrDefault());
        list.Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{
            if(!list.IsLoaded)return;
            list.ScrollToVerticalOffset(offset);list.UpdateLayout();restoring=false;stickerOffset=list.VerticalOffset;
        }));
    }
    list.ScrollChanged+=(_,_)=>{if(!restoring&&list.IsLoaded)stickerOffset=list.VerticalOffset;};
    list.SizeChanged+=(_,_)=>gallery.Columns=Math.Max(1,(int)((list.ActualWidth-12)/(Words.English?128:101)));
    pane.PreviewMouseWheel+=(_,a)=>{
        if(category.IsDropDownOpen)return;
        list.ScrollToVerticalOffset(list.VerticalOffset-a.Delta*.6);a.Handled=true;
    };
    gallery.PreviewKeyDown+=(_,a)=>{
        if(a.OriginalSource is not Button tile)return;
        int i=cells.IndexOf(tile),cols=gallery.Columns;
        int jump=cols*Math.Max(1,(int)(list.ViewportHeight/Math.Max(1,tile.ActualHeight)));
        int next=a.Key switch{
            System.Windows.Input.Key.Home=>0,System.Windows.Input.Key.End=>cells.Count-1,
            System.Windows.Input.Key.Up=>i-cols,System.Windows.Input.Key.Down=>i+cols,
            System.Windows.Input.Key.Left=>i-1,System.Windows.Input.Key.Right=>i+1,
            System.Windows.Input.Key.PageDown=>i+jump,System.Windows.Input.Key.PageUp=>i-jump,_=>int.MinValue
        };
        if(next!=int.MinValue){a.Handled=true;cells[Math.Clamp(next,0,cells.Count-1)].Focus();}
    };
    search.TextChanged+=(_,_)=>Populate();category.SelectionChanged+=(_,_)=>Populate();
    layout.Loaded+=(_,_)=>Populate(true);
 }
 void CarePage328(){var care=e.Care;var c=care.Copy();body=SegmentR(canvas,"主动陪伴","MIU 可以在没有新消息时发起问候。关闭后立即停止后续调度。");var enabled=new CheckBox{Content=Words.T("开启主动陪伴"),IsChecked=care.Enabled};body.Children.Add(enabled);enabled.Click+=(o,k)=>{care.SetEnabled(enabled.IsChecked==true);Note(care.Enabled?"陪伴调度已开启":"陪伴已关闭");};var summary=Ink("",13,"brand",true);body.Children.Add(summary);var nav=Tools();var edit=Btn("编辑本地文案库",()=>CareLibrary328());nav.Children.Add(edit);nav.Children.Add(Btn("人格与称呼",()=>Select("人格调节")));nav.Children.Add(Btn("表情收藏",()=>StickerPicker.Manage(e)));nav.Children.Add(Btn("声音设置",()=>Select("声音")));
 body=SegmentR(canvas,"互动频率");string[] limitModes={"3 次","5 次","8 次","12 次","20 次","自定义","不限制"};string which=c.DailyLimitMode=="unlimited"?"不限制":c.DailyLimitMode=="custom"?"自定义":c.DailyGreetingLimit+" 次";var limit=Choice("每日主动问候",limitModes,which);var frequencyPanel=body;Func<int,UIElement[]> NewRows=start=>frequencyPanel.Children.Cast<UIElement>().Skip(start).ToArray();int first=body.Children.Count;var custom=Field("自定义次数（正整数）",(c.DailyGreetingLimit??30).ToString());var customRows=NewRows(first);void VisibleRows(UIElement[] rows,bool show){foreach(var r in rows)r.Visibility=show?Visibility.Visible:Visibility.Collapsed;}void SetCustom()=>VisibleRows(customRows,limit.SelectedIndex==5);limit.SelectionChanged+=(o,k)=>SetCustom();SetCustom();var timing=Choice("触发方式",new[]{"固定","随机","智能场景","仅任务事件"},c.Timing);first=body.Children.Count;var mins=Choice("固定 / 智能空闲间隔",new[]{"5","10","15","30","45","60","90","120","自定义"},new[]{5,10,15,30,45,60,90,120}.Contains(c.Minutes)?c.Minutes.ToString():"自定义");var presetRows=NewRows(first);first=body.Children.Count;var mcustom=Field("自定义间隔（分钟）",c.Minutes.ToString());var minuteRows=NewRows(first);first=body.Children.Count;var min=Field("随机最短间隔（分钟）",c.MinMinutes.ToString());var max=Field("随机最长间隔（分钟）",c.MaxMinutes.ToString());var randomRows=NewRows(first);void TimingRows(){bool fixedMode=timing.SelectedIndex==0||timing.SelectedIndex==2;VisibleRows(presetRows,fixedMode);VisibleRows(minuteRows,fixedMode&&mins.SelectedIndex==8);VisibleRows(randomRows,timing.SelectedIndex==1);}timing.SelectionChanged+=(o,k)=>TimingRows();mins.SelectionChanged+=(o,k)=>TimingRows();TimingRows();var cool=Field("最小冷却（分钟）",c.MinCooldown.ToString());var back=Flag("上一条未获回复时延长间隔",c.Backoff);var tasks=Flag("允许真实 Codex 任务结束与失败通知",c.AllowTasks);
 body=SegmentR(canvas,"投递与语音");var delivery=Choice("保存与展示",new[]{"保存到会话","仅临时气泡","仅语音"},c.Delivery);var bubble=Flag("显示不抢焦点的快捷回复浮层",c.Bubble);var voice=Flag("启用本机主动语音",c.Voice);var seconds=Field("浮层显示秒数",c.BubbleSeconds.ToString());var spoken=Field("每日主动语音次数（0 不限）",c.VoiceLimit.ToString());body=SegmentR(canvas,"勿扰与专注");var quiet=Flag("使用勿扰时段",c.Quiet);var begin=Field("开始时间 HH:mm",c.QuietFrom);var end=Field("结束时间 HH:mm",c.QuietTo);var fs=Flag("全屏、演示或系统抑制通知时暂停",c.Fullscreen);var meeting=Flag("会议模式 · 手动",c.Meeting);var focus=Flag("工作专注 · 手动",c.Focus);var until=Field("暂停至本地时间",DateTime.Now.AddHours(1).ToString("yyyy-MM-dd HH:mm"));Buttons(("暂停 15 分钟",()=>care.Pause(DateTimeOffset.Now.AddMinutes(15))),("30 分钟",()=>care.Pause(DateTimeOffset.Now.AddMinutes(30))),("1 小时",()=>care.Pause(DateTimeOffset.Now.AddHours(1))),("今天不再问候",()=>care.Pause(DateTimeOffset.Now.Date.AddDays(1))),("暂停至…",()=>{if(!DateTimeOffset.TryParse(until.Text,out var t)||t<=DateTimeOffset.Now)throw new ArgumentException("请选择未来的本地时间");care.Pause(t);}),("结束暂停",()=>care.Pause(DateTimeOffset.MinValue)));
 body=SegmentR(canvas,"生成与预算","选择 AI 生成时使用已配置的模型和每日预算。离线或超出预算时使用本地文案。");var generation=Choice("生成策略",new[]{"本地文案","智能混合","AI 动态"},c.Generation);var memory=Flag("允许使用本会话最近的话题标签",c.UseMemory);var token=Field("每日主动模型 Token 预算（0 表示只用本地）",c.ModelTokens.ToString());var cap=Field("每日估算费用上限（0 不限）",c.CostLimit.ToString(CultureInfo.InvariantCulture));var rate=Field("每百万 Token 估算单价",c.UnitPrice.ToString(CultureInfo.InvariantCulture));Buttons(("从真实目录选择模型",()=>Select("模型")));
 int Num(TextBox t){if(!int.TryParse(t.Text.Trim(),out int v))throw new ArgumentException("必须输入有效整数");return v;}double Price(TextBox t){if(!double.TryParse(t.Text.Trim(),NumberStyles.Float,CultureInfo.InvariantCulture,out var v)||!double.IsFinite(v)||v<0)throw new ArgumentException("费用或单价须为非负数");return v;}
 void Apply(){var n=care.Copy();n.DailyLimitMode=limit.SelectedIndex==6?"unlimited":limit.SelectedIndex==5?"custom":"preset";n.DailyGreetingLimit=limit.SelectedIndex==6?null:limit.SelectedIndex==5?Num(custom):int.Parse(limit.SelectedItem.ToString().Split(' ')[0]);n.Timing=timing.SelectedItem.ToString();n.Minutes=mins.SelectedIndex==8?Num(mcustom):int.Parse(mins.SelectedItem.ToString());n.MinMinutes=Num(min);n.MaxMinutes=Num(max);n.MinCooldown=Num(cool);n.Delivery=delivery.SelectedItem.ToString();n.Bubble=bubble.IsChecked==true;n.Voice=voice.IsChecked==true;n.Backoff=back.IsChecked==true;n.AllowTasks=tasks.IsChecked==true;n.BubbleSeconds=Num(seconds);n.VoiceLimit=Num(spoken);n.Quiet=quiet.IsChecked==true;n.QuietFrom=begin.Text.Trim();n.QuietTo=end.Text.Trim();n.Fullscreen=fs.IsChecked==true;n.Meeting=meeting.IsChecked==true;n.Focus=focus.IsChecked==true;n.Generation=generation.SelectedItem.ToString();n.UseMemory=memory.IsChecked==true;n.ModelTokens=Num(token);n.CostLimit=Price(cap);n.UnitPrice=Price(rate);care.Update(n,enabled.IsChecked==true);Note("陪伴规则已保存并立即生效");}
 body=SegmentR(canvas,"诊断与试用");var diag=Ink("",13,"secondary");body.Children.Add(diag);void Refresh(){var st=care.State;summary.Text=Words.English?$"{(care.Enabled?"Active":"Off")} · Today {st.Count} / {care.Config.DailyGreetingLimit?.ToString()??"∞"}":(care.Enabled?"正在调度":"主动陪伴已关闭")+"    ·    今日 "+st.Count+" / "+(care.Config.DailyGreetingLimit?.ToString()??"不限");diag.Text=Words.English?$"Next check-in   {(care.Enabled?st.Next.ToLocalTime().ToString("g"):"Off")}\nTokens   {st.AIReserve}":$"当前条件：{care.CurrentGate.DefaultOk()}\n下一次计划：{(care.Enabled?st.Next.ToLocalTime().ToString("g"):"未排程")}\n最近触发：{st.History.LastOrDefault()?.Reason??"暂无"} · {care.LastGate}\n模型：{care.LastModel}　预留/已报 {st.AIReserve} token\n声音：{e.Voice.Status} · {care.LastVoice}　贴纸：{care.LastSticker}";}Refresh();var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(3)};timer.Tick+=(o,k)=>{if(diag.IsVisible)Refresh();};diag.Loaded+=(o,k)=>timer.Start();diag.Unloaded+=(o,k)=>timer.Stop();Buttons(("保存并应用",Apply),("测试问候",()=>Run(async()=>{await care.Test();Refresh();})),("测试主动语音",()=>Run(async()=>{await care.Test("测试语音");Refresh();})),("试算随机时间",()=>Note("[测试] 下次候选："+care.SimulateNext().ToString("g"))),("测试勿扰",()=>Note("[测试] 现在："+(ProactiveCompanionEngine.QuietNow(care.Config,care.Clock)?"处于勿扰时段":"不在勿扰时段"))),("查看消息记录",()=>ShowText("主动消息记录",string.Join("\n\n",care.State.History.AsEnumerable().Reverse().Select(h=>$"{h.When.LocalDateTime:g} · {h.Reason}\n{h.Message}")))));nav.Children.Insert(0,Btn("应用规则",Apply));}
 CheckBox Flag(string text,bool on){var b=new CheckBox{Content=Words.T(text),IsChecked=on,Margin=new Thickness(0,4,0,4)};body.Children.Add(b);return b;}
 void CareLibrary328(){
    var pane=new DockPanel{Margin=new Thickness(18,3,18,17)};
    var win=DetailWindow(WorkView.L("主动语音与文字文案","Proactive messages"),pane,670,580);
    win.MinWidth=445;win.MinHeight=456;
    var next=e.Care.Copy();var lines=next.Lines;
    var list=new ListBox{ItemsSource=lines,DisplayMemberPath=nameof(CareLine328.DisplayText),Background=System.Windows.Media.Brushes.Transparent,BorderThickness=new Thickness(0)};
    list.SetResourceReference(ItemsControl.ItemContainerStyleProperty,"stickerRow");
    AutomationProperties.SetName(list,win.Title);
    var form=new StackPanel{Margin=new Thickness(0,13,0,0)};
    DockPanel.SetDock(form,Dock.Bottom);pane.Children.Add(form);pane.Children.Add(WorkView.Pane(list,6));
    var fields=new DockPanel();
    var enabled=new CheckBox{Content=Words.T("启用本条"),IsChecked=true,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(14,16,2,0)};
    DockPanel.SetDock(enabled,Dock.Right);fields.Children.Add(enabled);
    var weight=WorkView.Input(Words.T("选择权重 1–100"),"1–100","1");weight.MaxLength=3;weight.Width=98;
    var category=new ComboBox{ItemsSource=CareConfig328.Defaults().Select(x=>x.Group).Distinct(),SelectedIndex=0};
    if(Words.English)category.ItemTemplate=Words.Options();
    void Field(Control control,string title){
        var field=new StackPanel{Margin=new Thickness(0,0,4,0)};
        var label=WorkView.Text(title,12,"secondary");label.Margin=new Thickness(2,0,0,4);field.Children.Add(label);
        AutomationProperties.SetName(control,title);field.Children.Add(control);
        DockPanel.SetDock(field,Dock.Right);fields.Children.Add(field);
    }
    Field(weight,WorkView.L("权重（1–100）","Weight (1–100)"));Field(category,Words.T("分类"));form.Children.Add(fields);
    var text=WorkView.Input(WorkView.L("问候内容","Message"),WorkView.L("写一句问候…","Write a greeting…"));
    text.AcceptsReturn=true;text.TextWrapping=TextWrapping.Wrap;text.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
    text.Height=76;text.MaxLength=500;text.Padding=new Thickness(8,6,8,6);text.Margin=new Thickness(0,9,0,9);form.Children.Add(text);
    var error=WorkView.Text("",13,"danger",true);form.Children.Add(error);
    var tools=new WrapPanel();form.Children.Add(tools);
    void Refresh(CareLine328 row){
        list.Items.Refresh();list.SelectedItem=row;
        if(row!=null)list.ScrollIntoView(row);
    }
    bool Change(bool add){
        if(!int.TryParse(weight.Text,out int v)||v<1||v>100||string.IsNullOrWhiteSpace(text.Text)){
            error.Text=WorkView.L("请输入问候内容和 1 到 100 之间的权重。","Enter a message and a weight between 1 and 100.");return false;
        }
        var row=add?new CareLine328():list.SelectedItem as CareLine328;
        if(row==null)return false;
        if(text.Text!=row.DisplayText)row.Text=U.Safe(text.Text.Trim());
        row.Group=(string)category.SelectedItem;row.Enabled=enabled.IsChecked==true;row.Weight=v;
        if(add)lines.Add(row);
        error.Text="";Refresh(row);return true;
    }
    var update=Btn("更新所选",()=>Change(false));
    var delete=Btn("删除所选",()=>{
        if(list.SelectedItem is not CareLine328 row||!Confirm(win,Words.T("删除本条文案？"),row.DisplayText))return;
        int i=list.SelectedIndex;lines.Remove(row);Refresh(lines.ElementAtOrDefault(Math.Min(i,lines.Count-1)));
    });
    list.SelectionChanged+=(_,_)=>{
        var row=list.SelectedItem as CareLine328;
        update.IsEnabled=delete.IsEnabled=row!=null;
        text.Text=row?.DisplayText??"";category.SelectedItem=row?.Group??"日常问候";
        enabled.IsChecked=row?.Enabled??true;weight.Text=(row?.Weight??1).ToString();error.Text="";
    };
    tools.Children.Add(Btn("新增",()=>Change(true)));tools.Children.Add(update);tools.Children.Add(delete);
    tools.Children.Add(Btn("保存文案库",()=>{
        if((list.SelectedItem!=null||text.Text.Trim()!="")&&!Change(list.SelectedItem==null))return;
        e.Care.Update(next,e.Care.Enabled);win.Close();
    }));
    update.IsEnabled=delete.IsEnabled=false;
    if(lines.Count>0)list.SelectedIndex=0;
    win.ShowDialog();
 }
}
static class CareStrings328{internal static string DefaultOk(this string t)=>string.IsNullOrEmpty(t)?"允许互动":t;}
