using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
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
    static TextBlock Hint082(string value,double top=4){
        var h=Text(value,12,"secondary",true);h.Margin=new Thickness(0,top,0,5);return h;
    }
    static void Right082(DockPanel row,FrameworkElement control){
        DockPanel.SetDock(control,Dock.Right);row.Children.Add(control);
    }
    static string Kind082(string kind)=>kind=="换机"?L("换机包","Transfer"):Words.T(kind);
    internal static void Explore082(string folder){
        if(!Directory.Exists(folder))throw new IOException(L("文件夹不可用，请检查保存位置。","Check that the folder is available."));
        Process.Start(new ProcessStartInfo("explorer.exe"){UseShellExecute=false,ArgumentList={folder}});
    }
    Button MoveTile082(bool import,Action click){
        string title=import?L("这是新电脑","New computer"):L("这是旧电脑","Old computer");
        string label=import?L("一键导入","Import"):L("一键导出","Export");
        var inner=new Grid{Margin=new Thickness(19,16,18,16)};
        var art=new TransferScene082(SlicePortrait(100),import,true,s.TargetHz(e.Pet.DisplayHz),s.Appearance){
            HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center,
            Width=179,Margin=new Thickness(0,0,0,6)};
        if(import)art.LayoutTransform=new ScaleTransform(-1,1);
        inner.Children.Add(art);
        var copy=new StackPanel{HorizontalAlignment=HorizontalAlignment.Left};
        var lead=Text(title,18);lead.Margin=new Thickness(0,0,0,3);copy.Children.Add(lead);
        copy.Children.Add(Hint082(import?L("读取 .miu 或旧版 ZIP","Open a .miu or ZIP"):L("打包为 .miu 文件","Save a .miu file"),0));
        var call=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,15,0,0)};
        var name=Text(label,14,"brand");name.FontWeight=FontWeights.SemiBold;call.Children.Add(name);
        var arrow=Icon(import?"\uE896":"\uE898",15,"brand");arrow.Margin=new Thickness(7,0,0,0);call.Children.Add(arrow);
        copy.Children.Add(call);inner.Children.Add(copy);
        inner.SizeChanged+=(_,_)=>{
            double room=inner.ActualWidth-copy.ActualWidth-3;
            art.Width=Math.Clamp(room,1,210);art.Visibility=room>60?Visibility.Visible:Visibility.Collapsed;
        };
        var panel=Pane(null,0,"homeGlass",17);
        var glow=new RadialGradientBrush(import?Color.FromArgb(46,108,178,249):Color.FromArgb(46,98,142,246),Colors.Transparent){
            Center=new Point(.8,.38),GradientOrigin=new Point(.8,.38),RadiusX=.64,RadiusY=1.05};
        var tint=new Border{Background=glow,CornerRadius=new CornerRadius(17)};
        var layers=new Grid();layers.Children.Add(tint);layers.Children.Add(inner);
        panel.Child=layers;
        var button=new Button{Content=panel,Padding=new Thickness(0),HorizontalContentAlignment=HorizontalAlignment.Stretch,
            BorderThickness=new Thickness(0),Margin=import?new Thickness(6,0,0,0):new Thickness(0,0,6,0)};
        button.SetResourceReference(StyleProperty,"transferTile082");
        var lift=new TranslateTransform();arrow.RenderTransform=lift;
        void Highlight(bool on){
            panel.SetResourceReference(Border.BorderBrushProperty,on?"brand":"separator");
            Material.Glide(lift,TranslateTransform.YProperty,on?(import?2:-2):0,160);
        }
        button.MouseEnter+=(_,_)=>Highlight(true);button.MouseLeave+=(_,_)=>Highlight(false);
        AutomationProperties.SetName(button,title+" · "+label);button.Click+=(_,_)=>click();
        return button;
    }

    void Backup(){
        var host=canvas;
        var current=new DockPanel{Margin=new Thickness(1,9,0,12)};
        var stats=Text(L("正在读取本机资料…","Reading local data…"),14,"secondary");
        var last=Text("",12,"muted");last.VerticalAlignment=VerticalAlignment.Center;
        Right082(current,last);current.Children.Add(stats);host.Children.Add(current);
        var tiles=new Grid();
        tiles.ColumnDefinitions.Add(new ColumnDefinition());tiles.ColumnDefinitions.Add(new ColumnDefinition());
        var give=MoveTile082(false,()=>Run(()=>Export082()));
        var take=MoveTile082(true,ChooseBackup082);
        Grid.SetColumn(take,1);tiles.Children.Add(give);tiles.Children.Add(take);host.Children.Add(tiles);
        var safety=Hint082(L("换机包包含人设、记忆及变更记录、聊天、附件、作品、表情和设置。密钥、授权和待处理任务留在本机。",
            "Transfers include your profile, memories and their change history, chats, saved files, creations, stickers and settings. Keys, permissions and pending tasks stay here."),11);
        host.Children.Add(safety);
        var details=new DockPanel{Margin=new Thickness(0,10,0,0)};
        var now=Command(L("立即备份","Back up now"),"\uE74E",null,"primaryBtn");
        Right082(details,now);
        var options=new StackPanel();var location=Text(L("备份保存位置","Backup location"),16);
        options.Children.Add(location);
        var path=Text(s.SnapshotRoot,13,"secondary");path.Margin=new Thickness(0,4,8,0);path.ToolTip=s.SnapshotRoot;
        options.Children.Add(path);details.Children.Add(options);host.Children.Add(details);
        var links=new WrapPanel{Margin=new Thickness(-11,2,0,0)};
        void SetFolder(bool reset){
            string folder=null;
            if(!reset){
                var dialog=new OpenFolderDialog{Title=L("更改保存位置","Change folder"),Multiselect=false};
                if(dialog.ShowDialog(this)!=true)return;folder=dialog.FolderName;
            }
            Run(async()=>{
                await Task.Run(()=>StorageMigration.Change(s,StoragePaths.SnapshotKey,folder,CancellationToken.None));
                if(page=="迁移")Select("迁移");
                Note(L("备份保存位置已更新。","Backup location updated."));
            });
        }
        links.Children.Add(Command(L("更改保存位置","Change folder"),"\uE8B7",()=>SetFolder(false)));
        links.Children.Add(Command(L("查看备份文件","View backup files"),"\uED25",()=>Run(()=>{Explore082(s.SnapshotRoot);return Task.CompletedTask;})));
        if(!StoragePaths.Same(s.SnapshotRoot,s.Backups))links.Children.Add(Command(L("使用本机备份目录","Use local backups"),"\uE777",()=>SetFolder(true)));
        host.Children.Add(links);

        var policy=new StackPanel();
        var timer=new DockPanel();
        var toggle=new CheckBox{Content=L("每日自动备份","Daily backup"),IsChecked=s.Bool("autoBackup"),VerticalAlignment=VerticalAlignment.Center};
        var keep=new ComboBox{ItemsSource=Enumerable.Range(1,30),SelectedItem=Math.Clamp(s.Int("keep",5),1,30),Width=74,MinHeight=32};
        AutomationProperties.SetName(keep,L("自动备份保留数量","Backups to keep"));
        var retention=Text(L("本机保留份数","Local backups to keep"),13,"secondary");retention.VerticalAlignment=VerticalAlignment.Center;retention.Margin=new Thickness(0,0,10,0);
        Right082(timer,keep);Right082(timer,retention);timer.Children.Add(toggle);
        bool remote=!StoragePaths.Same(s.SnapshotRoot,s.Backups);
        void Policy(){keep.IsEnabled=toggle.IsChecked==true&&!remote;retention.Opacity=keep.IsEnabled?1:.65;}
        toggle.Click+=(_,_)=>{s.S["autoBackup"]=toggle.IsChecked==true;s.Save();Policy();};Policy();
        keep.SelectionChanged+=(_,_)=>{if(keep.SelectedItem is int n){s.S["keep"]=n;s.Save();}};
        policy.Children.Add(timer);
        policy.Children.Add(Hint082(remote?L("自动快速备份会写入所选位置。为保护其他电脑的数据，此处不自动删除历史文件。","Daily quick backups are saved here. Shared folders are never pruned automatically."):
            L("每天首次运行时自动快速备份。保留数量只影响自动备份。","The first run each day creates a quick backup. Only automatic backups expire.")));
        var manual=new Expander{Header=L("手动备份选项","Manual backup options"),Margin=new Thickness(-2,4,0,0)};
        var form=new StackPanel{Margin=new Thickness(1,8,1,0)};
        var kind=new ComboBox{ItemsSource=Vault.Types,SelectedItem="快速",MinWidth=140,MinHeight=32,HorizontalAlignment=HorizontalAlignment.Left};
        if(Words.English)kind.ItemTemplate=Words.Options();
        AutomationProperties.SetName(kind,L("备份范围","Backup scope"));
        var text=Hint082("");var row=new DockPanel();DockPanel.SetDock(kind,Dock.Left);row.Children.Add(kind);
        text.Margin=new Thickness(13,2,0,0);text.VerticalAlignment=VerticalAlignment.Center;row.Children.Add(text);form.Children.Add(row);
        var originals=new CheckBox{Content=L("包含已保存的图片和附件","Include saved images and attachments")};
        var outputs=new CheckBox{Content=L("包含 MIU 生成的文件","Include files created by MIU")};
        var single=new CheckBox{Content=L("仅当前会话","Current chat only")};
        foreach(var c in new[]{single,originals,outputs}){c.Margin=new Thickness(0,10,0,2);form.Children.Add(c);}
        var native=Command(L("导出原生宠物","Export native pet"),"\uE792",()=>{
            var name=Save("MIU-AI-PET-Native.zip","ZIP|*.zip");
            if(name!=null)Run(async()=>{await Task.Run(()=>e.Vault.Native(name));Note(L("已导出原生宠物。","Native pet exported."));});
        });native.HorizontalAlignment=HorizontalAlignment.Left;
        form.Children.Add(native);
        void Scope(){
            string k=(string)kind.SelectedItem;
            single.Visibility=k=="聊天"?Visibility.Visible:Visibility.Collapsed;
            originals.Visibility=k is "聊天" or "完整" or "快速"?Visibility.Visible:Visibility.Collapsed;
            outputs.Visibility=k is "完整" or "快速"?Visibility.Visible:Visibility.Collapsed;
            text.Text=k switch{
                "快速"=>L("含人设、设置、记忆、聊天、分析和附件索引。","Profile, settings, memories, chats, analyses and file index."),
                "完整"=>L("额外包含内置角色资源及自定义表情，文件较大。","Also includes built-in character files and custom stickers."),
                "聊天"=>L("默认备份全部会话。","All chats by default."),
                _=>L($"仅备份「{k}」。",$"Only {Kind082(k).ToLowerInvariant()}.")};
        }
        Scope();kind.SelectionChanged+=(_,_)=>Scope();
        now.Click+=(_,_)=>{
            string k=(string)kind.SelectedItem;
            var data=(originals.Visibility==Visibility.Visible&&originals.IsChecked==true?StoragePayload.Originals:0)|
                (outputs.Visibility==Visibility.Visible&&outputs.IsChecked==true?StoragePayload.Outputs:0);
            string sid=k=="聊天"&&single.IsChecked==true?e.Books.Session:null;
            var file=Path.Combine(s.SnapshotRoot,"MIU-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+U.Id()[..6]+".zip");
            Run(()=>WriteBackup082(k,file,sid,data));
        };
        manual.Content=form;policy.Children.Add(manual);
        var card=Pane(policy,14,"homeGlass",15);card.Margin=new Thickness(0,10,0,18);host.Children.Add(card);
        var header=new DockPanel();
        Right082(header,Command(L("刷新记录","Refresh history"),"\uE72C",()=>Select("迁移"),"auxBtn",true));
        var headline=Text(L("备份历史","Backup history"),17);headline.VerticalAlignment=VerticalAlignment.Center;header.Children.Add(headline);
        host.Children.Add(header);
        var history=new StackPanel();host.Children.Add(history);
        var folders=new[]{s.SnapshotRoot,s.Backups};
        var tracked=BackupHistory082.Tracked(s);
        var stop=new CancellationTokenSource();
        history.Unloaded+=(_,_)=>stop.Cancel();
        Run(async()=>{
            var summary=await Task.Run(e.Vault.Overview082);
            if(stop.IsCancellationRequested||canvas!=host)return;
            var pet=Data.Short(summary.Persona,16);
            stats.Text=L($"{pet}   ·   {summary.Memories} 条记忆    {summary.Sessions} 段对话    {summary.Attachments} 个附件",
                $"{pet}   ·   {summary.Memories} {(summary.Memories==1?"memory":"memories")}    {summary.Sessions} {(summary.Sessions==1?"chat":"chats")}    {summary.Attachments} {(summary.Attachments==1?"attachment":"attachments")}");
            if(summary.Missing>0)safety.Text+=L($" 另有 {summary.Missing} 个文件仅有引用或原件不可用。",$" {summary.Missing} files are linked or unavailable.");
            try{
                bool skipped=false;
                var items=await Task.Run(()=>BackupHistory082.List(folders,tracked,stop.Token,out skipped));
                if(canvas!=host||stop.IsCancellationRequested)return;
                last.Text=items.Count==0?L("尚未备份","No backup yet"):L("上次备份  ","Last backup  ")+items[0].When.ToString("yyyy-MM-dd  HH:mm");
                History082(history,items,skipped);
            }catch(OperationCanceledException){}
        });
        body=host;
    }
}
