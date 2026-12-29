using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using static Miu.WorkView;

namespace Miu;

sealed partial class Desk
{
    CancellationTokenSource transfer082;
    internal bool TransferActive082=>transfer082!=null;
    internal void CancelTransfer082()=>transfer082?.Cancel();
    bool TransferReady082(){
        if(TransferActive082)return false;
        if(!e.Busy&&!e.Voice.Recording&&e.Attachments.Pasting.Count==0)return true;
        Notice082(L("请等待当前回复、录音或图片处理完成。","Finish the reply, recording or image import first."));
        return false;
    }
    void Dialog082(StackPanel content,UIElement focus,double width=560,Action dismissed=null){
        dismissOverlay?.Invoke();
        var shade=new Grid{Background=new SolidColorBrush(Color.FromArgb(78,14,29,54))};
        var clip=new ScrollViewer{Content=content,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto,CanContentScroll=false};
        var card=Pane(clip,24,"menu",21);
        card.Margin=new Thickness(28);card.MaxWidth=width;card.VerticalAlignment=VerticalAlignment.Center;
        shade.Children.Add(card);Overlay(shade,card,focus,dismissed);
    }
    static StackPanel Actions082(Panel parent){
        var bar=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,17,0,0)};
        parent.Children.Add(bar);return bar;
    }

    void History082(StackPanel list,List<BackupHistory082> items,bool skipped){
        if(skipped)list.Children.Add(Hint082(L("有些备份无法读取，请检查保存位置。","Some backups could not be read. Check the location.")));
        if(items.Count==0){
            list.Children.Add(Hint082(L("还没有备份。立即备份后，可以在这里查看和恢复。","Once you make a backup you can review and restore it here.")));return;
        }
        int shown=0;
        var more=Command(L("显示更多","Show more"),"\uE70D",null);more.HorizontalAlignment=HorizontalAlignment.Left;
        void Page(){
            list.Children.Remove(more);
            foreach(var item in items.Skip(shown).Take(8)){
                shown++;
                string file=item.FileName;
                var header=new DockPanel{Margin=new Thickness(0,9,1,9)};
                void Review()=>Run(()=>PreviewBackup082(file));
                Right082(header,Command(L("删除备份","Delete backup"),"\uE74D",()=>ConfirmDelete082(item),"auxBtn",true));
                Right082(header,Command(L("打开所在文件夹","Show folder"),"\uE8B7",()=>Run(()=>{Explore082(Path.GetDirectoryName(file));return Task.CompletedTask;}),"auxBtn",true));
                Right082(header,Command(L("恢复","Restore"),"\uE777",Review));
                var mark=Icon(item.Scope=="换机"?"\uE770":"\uE8B7",19,"brand");
                mark.Margin=new Thickness(1,0,14,0);DockPanel.SetDock(mark,Dock.Left);header.Children.Add(mark);
                var data=new StackPanel{Margin=new Thickness(0,0,10,0)};
                string n=Path.GetFileName(file);
                string kind=n.StartsWith("auto-")?L("自动备份","Automatic"):n.StartsWith("before-restore-")?L("导入前备份","Before import"):Kind082(item.Scope);
                var time=Text(kind+"    "+item.When.ToString("yyyy-MM-dd  HH:mm:ss"),14);
                time.FontWeight=FontWeights.Medium;data.Children.Add(time);
                data.Children.Add(Text(Capacity082.Format(item.Size)+"    ·    V"+item.Version+"    ·    "+n,12,"muted"));
                var detail=Command(L("查看详情","Details"),"",Review);
                detail.HorizontalContentAlignment=HorizontalAlignment.Stretch;detail.Content=data;detail.ToolTip=file;detail.Padding=new Thickness(4,4,4,4);
                header.Children.Add(detail);list.Children.Add(header);
                var rule=new Border{Height=1};rule.SetResourceReference(Border.BackgroundProperty,"separator");list.Children.Add(rule);
            }
            if(shown<items.Count)list.Children.Add(more);
        }
        more.Click+=(_,_)=>Page();Page();
    }

    void ConfirmDelete082(BackupHistory082 item){
        var content=new StackPanel();
        content.Children.Add(Text(L("删除这份备份？","Delete this backup?"),20));
        content.Children.Add(Hint082(item.FileName,13));
        content.Children.Add(Text(L("只删除这一份文件，不会更改当前数据。删除后无法撤销。","Your current data will stay intact. This permanently deletes only this file."),13,"secondary",true));
        var bar=Actions082(content);
        var keep=Command(L("保留","Keep"),"",()=>dismissOverlay?.Invoke());
        bar.Children.Add(keep);bar.Children.Add(Command(L("确认删除","Delete permanently"),"\uE74D",()=>Run(async()=>{
            dismissOverlay?.Invoke();await Task.Run(()=>item.Delete(s));if(page=="迁移")Select(page);
        }),"dangerBtn"));
        Dialog082(content,keep,480);
    }

    void ChooseBackup082(){
        if(!TransferReady082())return;
        var select=new OpenFileDialog{Title=L("选择换机包或备份","Choose a transfer or backup"),Filter=L("MIU 换机包与备份","MIU transfers and backups")+"|*.miu;*.zip",CheckFileExists=true};
        if(select.ShowDialog(this)==true)Run(()=>PreviewBackup082(select.FileName));
    }
    async Task Export082(){
        if(!TransferReady082())return;
        var save=new SaveFileDialog{Title=L("保存换机包","Save transfer"),FileName="MIU-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".miu",
            Filter=L("MIU 换机包","MIU transfer")+"|*.miu",DefaultExt=".miu",AddExtension=true,OverwritePrompt=false};
        if(save.ShowDialog(this)!=true)return;
        if(File.Exists(save.FileName)){Notice082(L("文件已存在，请使用新名称。","That name is taken. Choose another."));return;}
        await WriteBackup082("换机",save.FileName,null,Vault.Everything082);
    }

    internal async Task WriteBackup082(string scope,string file,string sid,StoragePayload data){
        if(!TransferReady082())return;
        if(data.HasFlag(StoragePayload.Originals)){
            var report=await Task.Run(e.Vault.Overview082);
            if(report.Missing>0){
                var content=new StackPanel();
                content.Children.Add(Text(L("有些附件无法随行","Some attachments cannot travel"),19));
                content.Children.Add(Hint082(L($"有 {report.Missing} 个附件仅引用了其他位置，或原件不可用。仅引用的文件会保留索引，需要在新电脑重新定位。缺少已保存的副本时，打包会停止。",
                    $"{report.Missing} files are linked or unavailable. Linked files keep their index. Relink them on the new PC. A missing managed copy stops the export."),12));
                var row=Actions082(content);var back=Command(Words.T("取消"),"",()=>dismissOverlay?.Invoke());row.Children.Add(back);
                row.Children.Add(Command(L("继续打包","Continue"),"\uE898",()=>Run(()=>Pack()),"primaryBtn"));
                Dialog082(content,back);return;
            }
        }
        await Pack();
        async Task Pack(){
            bool move=scope=="换机";
            string title=move?L("正在打包 MIU","Packing MIU"):L("正在备份","Backing up");
            string note=move?L("请把 .miu 文件复制到新电脑，在 MIU 中导入。请妥善保管这份含个人资料的文件。",
                "Copy the .miu file to the new PC and open it in MIU. Protect this file as personal data."):L("备份已保存。","Backup saved.");
            await Transfer082(false,title,(ct,m)=>e.Vault.Create(scope,file,ct,null,false,sid,data,m),()=>{
                BackupHistory082.Track(s,file,true);
                return note+"\n"+Capacity082.Format(new FileInfo(file).Length)+"   ·   "+file;
            },()=>Explore082(Path.GetDirectoryName(file)));
        }
    }

    internal async Task PreviewBackup082(string file){
        if(!TransferReady082())return;
        TransferReport082 report=null;
        await Transfer082(true,L("正在检查备份","Checking backup"),(ct,m)=>report=e.Vault.Inspect082(file,ct,m),null,null);
        if(report!=null)Review082(file,report);
    }

    void Review082(string file,TransferReport082 info){
        var content=new StackPanel();
        content.Children.Add(Text(L("导入预览","Review import"),21));
        content.Children.Add(Hint082(Path.GetFileName(file)+"    ·    V"+info.Version+"    ·    "+Capacity082.Format(info.Bytes),9));
        var verified=Text(L("已校验文件完整性和可用空间","Files and available space checked"),13,"brand");
        verified.Margin=new Thickness(0,4,0,10);content.Children.Add(verified);
        var entries=new List<string>();
        string Units(int count,string one,string many=null)=>count+" "+(count==1?one:many??one+"s");
        if(info.HasMemory)entries.Add(L($"{info.Memories} 条记忆（{info.Locked} 条锁定）",$"{Units(info.Memories,"memory","memories")} ({info.Locked} locked)"));
        if(info.HasHistory)entries.Add(L($"{info.Sessions} 段对话，{info.Messages} 条消息，{info.Attachments} 个附件",$"{Units(info.Sessions,"chat")}, {Units(info.Messages,"message")}, {Units(info.Attachments,"file")}"));
        if(info.Stickers>0||info.Outputs>0)entries.Add(L($"{info.Stickers} 个自定义表情，{info.Outputs} 个生成文件",$"{Units(info.Stickers,"custom sticker")}, {Units(info.Outputs,"creation")}"));
        if(info.HasAppearance||info.LookVersions>0)entries.Add(L($"外观方案 {info.Looks} · 环境光 {info.Maps} · 历史外观 {info.LookVersions}",
            $"Looks {info.Looks} · Environments {info.Maps} · Saved versions {info.LookVersions}"));
        if(info.MissingLooks>0)entries.Add(L($"缺少 {info.MissingLooks} 个外观或灯光资源，将使用内置替代。",$"{info.MissingLooks} unavailable looks or maps will use built-in substitutes."));
        if(info.Persona!=null)entries.Add(L("人设   ","Character   ")+Data.Short(info.Persona,58));
        if(info.HasSettings)entries.Add(string.IsNullOrEmpty(info.Endpoint)?L("包含设置","Includes preferences"):L("模型地址    ","Model URL    ")+Data.Short(info.Endpoint,105));
        if(entries.Count==0)entries.Add(Kind082(info.Kind));
        var summary=Text(string.Join("\n",entries),14,"ink",true);summary.LineHeight=23;
        content.Children.Add(Pane(summary,13,"surface2",12));
        if(info.Missing>0)content.Children.Add(Hint082(L($"有 {info.Missing} 个附件未包含原件，需要重新定位。",$"Missing originals to relink: {info.Missing}."),8));
        content.Children.Add(Hint082(L("仅导入可信来源。会先备份本机资料。模型密钥不随文件迁移。","Import trusted files only. MIU first backs up this PC. API keys are excluded."),10));
        var inputs=new WrapPanel{Margin=new Thickness(0,10,0,7)};
        var method=new ComboBox{ItemsSource=new[]{L("合并已有数据","Merge with existing data"),L("替换当前数据","Replace current data")},SelectedIndex=0,MinWidth=195,MinHeight=36};
        AutomationProperties.SetName(method,L("导入方式","Import method"));inputs.Children.Add(method);
        var memories=new CheckBox{Content=L("仅导入记忆","Memories only"),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(16,0,0,0),
            Visibility=info.HasMemory&&info.Kind!="记忆"?Visibility.Visible:Visibility.Collapsed};
        inputs.Children.Add(memories);content.Children.Add(inputs);
        var warning=Hint082("");content.Children.Add(warning);
        var confirm=new CheckBox{Content=L("我了解所选资料会被替换","I understand the selected data will be replaced")};
        content.Children.Add(confirm);
        var actions=Actions082(content);
        var cancel=Command(Words.T("取消"),"",()=>dismissOverlay?.Invoke());
        var apply=Command(L("确认导入","Import"),"\uE896",null,"primaryBtn");
        actions.Children.Add(cancel);actions.Children.Add(apply);
        void Change(){
            bool replace=method.SelectedIndex==1;
            bool only=memories.IsChecked==true||info.Kind=="记忆";
            confirm.IsChecked=false;confirm.Visibility=replace?Visibility.Visible:Visibility.Collapsed;apply.IsEnabled=!replace;
            if(info.FileConflicts>0&&!only){
                confirm.Visibility=Visibility.Collapsed;apply.IsEnabled=false;
                warning.SetResourceReference(TextBlock.ForegroundProperty,"danger");
                warning.Text=L($"有 {info.FileConflicts} 个生成文件与本机文件同名但内容不同。请将本机同名文件改名后重新预览，或仅导入记忆。",
                    $"{info.FileConflicts} creations conflict with local files. Rename the local files and preview again, or import memories only.");
                return;
            }
            warning.SetResourceReference(TextBlock.ForegroundProperty,replace?"danger":"secondary");
            if(replace)warning.Text=only?
                L("会替换本机全部记忆，包括锁定的记忆。","All local memories, even locked ones, will be replaced."):
                L("文件中包含的类别会替换本机对应资料，包括其中的锁定记忆和会话草稿。","Categories in this file will replace their local data, including any locked memories and drafts.");
            else warning.Text=only?L("保留本机记忆，合并重复项。","Keep local memories and combine duplicates."):
                info.Conflicts==0?L("保留本机资料，重复条目只保留一份。","Keep local data and skip duplicates."):
                L($"保留本机资料。{info.Conflicts} 项不同设置或人设沿用本机值。同名文件内容不同时会停止导入。",
                    $"Local data stays. {info.Conflicts} conflicting profile or setting values keep the local version. Different files with the same name stop the import.");
        }
        method.SelectionChanged+=(_,_)=>Change();memories.Click+=(_,_)=>Change();
        confirm.Click+=(_,_)=>apply.IsEnabled=confirm.IsChecked==true;
        apply.Click+=(_,_)=>{
            bool only=memories.IsChecked==true||info.Kind=="记忆";
            if(!only&&info.FileConflicts>0||method.SelectedIndex==1&&confirm.IsChecked!=true)return;
            Run(()=>ApplyTransfer082(file,info,only,method.SelectedIndex==1));
        };
        Change();Dialog082(content,cancel,568);
    }

    async Task ApplyTransfer082(string file,TransferReport082 info,bool memories,bool overwrite){
        await Transfer082(true,L("正在导入","Importing"),(ct,m)=>e.Vault.Restore(file,memories?"记忆":"完整",overwrite,ct,null,
            memories?StoragePayload.None:Vault.Everything082,m,null,info.Identity),()=>{
            if(!memories){
                s.Reload();
                if(info.HasHistory){
                    conversationDrafts.Clear();e.Attachments.ResetSelection082();
                    e.Partial=e.LastBubbleReply="";e.Books.ReloadConversation082();
                }
                e.Pet.RendererPreference();Portraits.Release();
                if(info.HasSettings){
                    e.Care?.Dispose();e.Care=new ProactiveCompanionEngine(e);
                    e.Register();BubbleMotion.Reduced=s.Bool("reduceMotion");
                }
            }
            return !memories&&info.HasSettings?L("已导入。新电脑需要重新填写 API 密钥，部分设置重启后生效。","Imported. Re-enter your API key on a new PC. Restart to apply all settings."):
                L("已导入，可在角色页查看记忆。","Imported. Your memories are available under Character.");
        },()=>{dismissOverlay?.Invoke();Select(memories?"记忆":info.HasSettings?"模型":"聊天");},true);
    }

    async Task Transfer082(bool incoming,string title,Action<CancellationToken,TransferMeter082> work,Func<string> success,Action open,bool restore=false){
        if(!TransferReady082())return;
        FlushDraft082();
        var content=new StackPanel();
        var scene=new TransferScene082(SlicePortrait(142),incoming,false,s.TargetHz(e.Pet.DisplayHz),s.Appearance){Height=147};
        content.Children.Add(scene);
        var heading=Text(title,20,"ink",true);heading.Margin=new Thickness(0,10,0,8);content.Children.Add(heading);
        var bar=new ProgressBar{Minimum=0,Maximum=1,Height=5,BorderThickness=new Thickness(0)};
        bar.SetResourceReference(ProgressBar.ForegroundProperty,"brand");bar.SetResourceReference(ProgressBar.BackgroundProperty,"separator");
        content.Children.Add(bar);
        var message=Hint082(L("准备中…","Preparing…"),10);content.Children.Add(message);
        var actions=Actions082(content);
        var cancel=Command(Words.T("取消"),"\uE711",null);
        cancel.Click+=(_,_)=>{CancelTransfer082();cancelPending();};
        void cancelPending(){cancel.IsEnabled=false;message.Text=L("正在安全取消…","Cancelling safely…");}
        actions.Children.Add(cancel);
        bool completed=false;
        Dialog082(content,cancel,575,()=>{
            if(!completed)return;
            if(restore){
                Words.English=s.Get("language")=="en-US";
                ApplyThemeTest();e.bubble?.RefreshLanguage();e.Attachments?.Notify();
            }else if(page=="迁移")Select(page);
        });
        using var run=new CancellationTokenSource();transfer082=run;
        if(e.bubble!=null)e.bubble.IsEnabled=false;
        try{
            IProgress<TransferStep082> display=new Progress<TransferStep082>(step=>{
                if(transfer082!=run||run.IsCancellationRequested)return;
                heading.Text=step.Phase;
                if(step.Total==0){message.Text=L("正在准备…","Preparing…");return;}
                bar.Value=scene.Progress=step.Fraction;
                message.Text=$"{step.Fraction:P0}     {Capacity082.Format(step.Done)} / {Capacity082.Format(step.Total)}     ·     {Capacity082.Format((long)step.Rate)}/s";
            });
            await Task.Run(()=>work(run.Token,new TransferMeter082(display.Report)));
            if(success==null)return;
            scene.Complete();bar.Value=1;
            heading.Text=restore?L("欢迎回来，我还记得你。","Welcome back. I remember you."):L("已保存","Saved");
            message.Text=success();completed=true;
            actions.Children.Clear();
            if(open!=null)actions.Children.Add(Command(!restore?L("查看文件","Show files"):L("去查看","View"),"\uE8A7",()=>{try{open();}catch(Exception ex){message.Text=Words.T(U.Safe(ex.Message));}}));
        }catch(Exception ex){
            bool cancelled=ex is OperationCanceledException;
            heading.Text=cancelled?L("操作已取消","Cancelled"):L("未能完成操作","Could not finish");
            message.Text=cancelled?L("未应用此次更改。","Changes were not applied."):TransferError082(ex);
            scene.Visibility=Visibility.Collapsed;bar.Visibility=Visibility.Collapsed;actions.Children.Clear();
        }finally{
            transfer082=null;if(e.bubble!=null)e.bubble.IsEnabled=true;
            if(success==null&&actions.Children.Contains(cancel))dismissOverlay?.Invoke();
            else{
                var done=Command(L("完成","Done"),"\uE73E",()=>dismissOverlay?.Invoke(),"primaryBtn");
                actions.Children.Add(done);done.Focus();
            }
        }
    }

    static string TransferError082(Exception ex){
        if(ex is InvalidDataException or JsonException or DecoderFallbackException)return L("文件不完整或格式不受支持。请选择完整的 MIU 换机包或备份。","Invalid or damaged file. Choose a complete MIU transfer or ZIP backup.");
        if(ex is UnauthorizedAccessException)return L("无法读写这个位置，请选择有权限的文件夹。","Choose a folder with read and write access.");
        var text=U.Safe(ex.Message);
        if(Words.English&&text.Any(c=>c>='\u4e00'&&c<='\u9fff')){
            if(text.Contains("回滚"))return "Rollback incomplete. Restart MIU after recovering the safety backup. "+text;
            if(text.Contains("合并冲突")||text.Contains("未覆盖"))return "Conflicting content. Your local files have not been overwritten.";
            if(text.Contains("版本"))return "Incompatible version. Check the file and MIU version.";
            if(text.Contains("读写资料"))return "Finish active media and storage operations first.";
            if(text.Contains("附件"))return "A saved file is missing or has changed. Relink it before exporting.";
            return "Check the file, its contents and the selected location.";
        }
        return text;
    }
}
