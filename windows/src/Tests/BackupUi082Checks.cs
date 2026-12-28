using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Miu;

static partial class Release082Checks
{
    static async Task Backups(Engine e,string dir){
        var b=e.Books;var d=e.Desk;var store=e.S;
        b.SaveMemory("我的小猫叫麻薯。");b.SaveMemory("我会做插画。");
        b.Session="summer";b.Add("user","你好，小伙伴");
        d.Select("聊天");await Task.Delay(200);
        var editor=Find<TextBox>(d,"消息草稿");
        var data=SharedAttachments326.PictureData(Sample(1000,680,1));
        editor.RaiseEvent(new DataObjectPastingEventArgs(data,false,"PNG"));
        await Until(()=>e.Attachments.Pasting.Count==0&&e.Attachments.Pending(b.Session).Count==1,"Picture ready");
        var photo=e.Attachments.Pending(b.Session).Single();
        var thumb=e.Attachments.Thumb(photo);
        var original=e.Attachments.PathOf(photo);
        string keep=Path.Combine(store.CacheRoot,"unknown.jpg");File.WriteAllText(keep,"protected");
        d.Select("存储");await Capture(d,dir,"storage");
        Check(!Nodes<TextBlock>(d).Any(x=>x.Text.Contains("已解析")),"No leftover chat status on storage page");
        e.Event("测试当前页面反馈");d.RefreshStatus();Check(Nodes<TextBlock>(d).Any(x=>x.Text=="测试当前页面反馈"),"Current page feedback is shown");
        var clear=Find<Button>(d,"清理缓存");
        Check(clear.IsEnabled,"Can clear rebuildable thumbnails");
        Press(clear);Press(Find<Button>(d,"确认清理"));
        await Until(()=>!File.Exists(thumb)&&clear.IsVisible,"Thumbnail cleared");
        Check(File.Exists(original)&&File.Exists(keep),"Original and unknown file retained");

        d.Select("迁移");await Task.Delay(330);
        Check(Find<Button>(d,"这是旧电脑 · 一键导出").IsVisible&&Find<Button>(d,"这是新电脑 · 一键导入").IsVisible,"Both transfer options visible");
        Press(Find<Button>(d,"立即备份"));
        bool Done()=>Nodes<Button>(d).Any(x=>AutomationProperties.GetName(x)=="完成"&&x.IsVisible);
        await Until(()=>!d.TransferActive082&&Done(),"Backup finished",20);
        var zip=Directory.GetFiles(store.Backups,"MIU-*.zip").Single();
        Press(Find<Button>(d,"完成"));await Capture(d,dir,"transfer");
        Press(Find<Button>(d,"查看详情"));
        await Until(()=>Nodes<Button>(d).Any(x=>AutomationProperties.GetName(x)=="确认导入"),"Detail to verified preview");
        await Capture(d,dir,"review");
        var method=Find<ComboBox>(d,"导入方式");var action=Find<Button>(d,"确认导入");
        Check(method.SelectedIndex==0&&action.IsEnabled,"Merge by default");
        method.SelectedIndex=1;Check(!action.IsEnabled,"Deliberate replacement confirmation");
        method.SelectedIndex=0;
        var only=Nodes<CheckBox>(d).Single(x=>x.Content?.ToString()=="仅导入记忆");
        only.IsChecked=true;only.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent,only));
        Press(action);
        await Until(()=>!d.TransferActive082&&Done(),"Restore complete");
        Check(Nodes<TextBlock>(d).Any(x=>x.Text.Contains("欢迎回来")),"Successful import state");
        await Capture(d,dir,"welcome-back");Press(Find<Button>(d,"完成"));
        d.Select("迁移");await Task.Delay(360);
        var tracked=Nodes<Button>(d).Single(x=>x.ToolTip?.ToString()==zip);
        var line=(DockPanel)tracked.Parent;
        Press(Find<Button>(line,"删除备份"));await Task.Delay(160);Press(Find<Button>(d,"确认删除"));
        await Until(()=>!File.Exists(zip)&&!tracked.IsLoaded,"History delete");
        Check(Directory.EnumerateFiles(store.Backups,"before-restore-*.zip").Any()&&b.MemoryItems().Count==2,"Safety backup and current data retained");

        var move=Path.Combine(dir,"export.miu");
        File.WriteAllBytes(Path.Combine(store.OutputRoot,"synthetic.bin"),new byte[12*1024*1024]);
        store.S["language"]="en-US";store.S["theme"]="深色";store.Save();
        await d.WriteBackup082("换机",move,null,Vault.Everything082);
        store.S["language"]="zh-CN";store.S["theme"]="跟随系统";store.Save();
        Check(File.Exists(move)&&BackupHistory082.Tracked(store).Contains(move),"New extension and tracked destination");
        await Capture(d,dir,"packed");
        Press(Find<Button>(d,"完成"));await Task.Delay(220);
        await d.PreviewBackup082(move);await Task.Delay(160);Press(Find<Button>(d,"确认导入"));
        await Until(()=>!d.TransferActive082&&Done(),"Main transfer success");
        Check(Nodes<TextBlock>(d).Any(x=>x.Text.Contains("欢迎回来")),"Full UI restore completed");
        Press(Find<Button>(d,"完成"));await Task.Delay(290);
        Check(Words.English&&Material.Dark,"Imported appearance and language applied on close");
        d.Width=980;d.Height=658;d.ApplyThemeTest();d.Select("迁移");
        await Capture(d,dir,"transfer-en-dark");
        await d.PreviewBackup082(move);await Capture(d,dir,"review-en-dark");
        Press(Find<Button>(d,"Cancel"));
        d.Select("存储");await Capture(d,dir,"storage-en-dark");
        Words.English=false;store.S["language"]="zh-CN";store.S["theme"]="跟随系统";
        d.Width=1280;d.Height=840;d.ApplyThemeTest();
    }
}
