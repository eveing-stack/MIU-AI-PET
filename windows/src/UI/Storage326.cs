using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Automation;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace Miu;
sealed partial class Desk {
    public void Storage326(){body=SegmentR(canvas,"资料位置","聊天、记忆和附件可放在不同的本机磁盘。更换位置会保留原文件。");
        body.Children.Add(new StoragePanel326(this,s,e.Vault,e.Ask,()=>e.Busy||e.Voice.Recording));}
}
sealed class StoragePanel326 : StackPanel
{
    readonly Window owner;readonly Store s;readonly Vault vault;readonly Func<string,string,bool> ask;readonly Func<bool> busy;
    readonly ComboBox kind=new(),scope=new();readonly TextBlock path=new(), size=new(), status=new(),snap=new();readonly CheckBox originals=new(){Content=Words.T("附带已复制的附件原件")},outputs=new(){Content=Words.T("附带全部产物文件")};readonly List<Control> controls=new();readonly Button cancel=new(){Content=Words.T("取消操作")};int sizeVersion;CancellationTokenSource job;
    string Key=>kind.SelectedIndex<=0?StoragePaths.RootKey:StoragePaths.Items[kind.SelectedIndex-1].Key;
    StoragePayload Payload=>(originals.IsChecked==true?StoragePayload.Originals:0)|(outputs.IsChecked==true?StoragePayload.Outputs:0);
    internal StoragePanel326(Window owner,Store s,Vault v,Func<string,string,bool> ask,Func<bool> busy){this.owner=owner;this.s=s;vault=v;this.ask=ask;this.busy=busy;
        Text("位置",13);Setup(kind,"资料类别");kind.Items.Add("统一存储根");foreach(var i in StoragePaths.Items)kind.Items.Add(i.Label);kind.SelectedIndex=0;Children.Add(kind);Describe(path,"当前实际路径");Describe(size,"资料大小");
        Row(("选择位置…",()=>Move(false)),("打开",()=>Open(s.Locations.Dir(Key))),("恢复默认…",()=>Move(true)),("刷新大小",()=>Refresh()));
        Heading("快照目标");Text("可选择网络盘或云同步目录。此处只保存 ZIP 快照。",12);Describe(snap,"快照目录");Row(("选择快照目录…",()=>SetSnapshot(false)),("打开快照目录",()=>Open(s.SnapshotRoot)),("使用本机备份目录",()=>SetSnapshot(true)));
        Heading("备份与恢复");Setup(scope,"备份或恢复范围");scope.ItemsSource=Vault.Types;scope.SelectedItem="快速";Children.Add(scope);Text("快速备份包含设置、人设、记忆、聊天、附件索引、分析和提示词收藏。",12);
        foreach(var c in new[]{originals,outputs}){c.Margin=new Thickness(0,4,0,4);c.SetResourceReference(ForegroundProperty326,"ink");Children.Add(c);controls.Add(c);}scope.SelectionChanged+=(o,k)=>{var mode=(string)scope.SelectedItem;originals.IsEnabled=mode is "聊天" or "快速" or "完整";outputs.IsEnabled=mode is "快速" or "完整";if(!originals.IsEnabled)originals.IsChecked=false;if(!outputs.IsEnabled)outputs.IsChecked=false;};
        Row(("创建快照",Backup),("合并恢复…",()=>Restore(false)),("覆盖恢复…",()=>Restore(true)));Describe(status,"操作状态");AutomationProperties.SetLiveSetting(status,AutomationLiveSetting.Polite);cancel.HorizontalAlignment=HorizontalAlignment.Left;cancel.SetResourceReference(StyleProperty,"uiButton");cancel.IsEnabled=false;cancel.Click+=(o,k)=>job?.Cancel();Children.Add(cancel);kind.SelectionChanged+=(o,k)=>Refresh();Unloaded+=(o,k)=>{sizeVersion++;};Loaded+=(o,k)=>Refresh();Refresh();}
    static DependencyProperty ForegroundProperty326=>Control.ForegroundProperty;
    void Setup(ComboBox c,string name){if(Words.English)c.ItemTemplate=Words.Options();c.MinHeight=32;c.Margin=new Thickness(0,4,0,6);AutomationProperties.SetName(c,Words.T(name));controls.Add(c);}
    TextBlock Text(string t,double px){var b=new TextBlock{Text=Words.T(t),FontSize=px,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,2,0,4)};b.SetResourceReference(TextBlock.ForegroundProperty,"secondary");Children.Add(b);return b;}
    void Heading(string t){var b=Text(t,17);b.FontWeight=FontWeights.SemiBold;b.Margin=new Thickness(0,20,0,4);b.SetResourceReference(TextBlock.ForegroundProperty,"ink");}
    void Describe(TextBlock t,string name){t.TextWrapping=TextWrapping.Wrap;t.Margin=new Thickness(0,2,0,3);t.SetResourceReference(TextBlock.ForegroundProperty,"secondary");AutomationProperties.SetName(t,Words.T(name));Children.Add(t);}
    void Row(params (string Label,Action Click)[] buttons){var w=new WrapPanel{Margin=new Thickness(0,4,0,6)};Children.Add(w);foreach(var item in buttons){var b=new Button{Content=Words.T(item.Label),Margin=new Thickness(0,2,8,2)};b.SetResourceReference(StyleProperty,item.Label=="创建快照"?"primaryBtn":"uiButton");b.Click+=(o,k)=>{try{item.Click();}catch(Exception ex){status.Text=ex.Message;}};w.Children.Add(b);controls.Add(b);}}
    async void Refresh(){try{int epoch=++sizeVersion;var locations=s.Locations;var key=Key;path.Text=locations.Dir(key);snap.Text=s.SnapshotRoot;size.Text="正在计算资料大小…";var bytes=await Task.Run(()=>key==StoragePaths.RootKey?StoragePaths.Items.Sum(i=>locations.Bytes(i.Key)):locations.Bytes(key));await Dispatcher.InvokeAsync(()=>{if(epoch==sizeVersion)size.Text=Words.English?$"{bytes:N0} bytes  ·  {bytes/1048576d:N2} MiB":bytes==0?"尚无资料 · 0 字节":$"已用 {bytes:N0} 字节  ·  {bytes/1048576d:N2} MiB";});}catch(Exception ex){await Dispatcher.InvokeAsync(()=>size.Text="大小未能读取："+ex.Message);}}
    void Open(string d){if(!Directory.Exists(d))throw new IOException("目录不存在或尚未连接");Process.Start(new ProcessStartInfo("explorer.exe"){UseShellExecute=false,ArgumentList={d}});}
    string Pick(string title){var d=new OpenFolderDialog{Title=title,Multiselect=false};return d.ShowDialog(owner)==true?d.FolderName:null;}
    async void Work(Action<CancellationToken,Action<string>> action,string done){if(job!=null)return;var old=controls.Select(x=>x.IsEnabled).ToArray();job=new();foreach(var c in controls)c.IsEnabled=false;cancel.IsEnabled=true;status.Text="正在准备…";var progress=new Progress<string>(t=>{if(job!=null)status.Text=t;});try{await Task.Run(()=>action(job.Token,((IProgress<string>)progress).Report));status.Text=done;}catch(OperationCanceledException){status.Text="操作已取消。";}catch(Exception ex){status.Text=ex.Message;}finally{job.Dispose();job=null;cancel.IsEnabled=false;for(int i=0;i<controls.Count;i++)controls[i].IsEnabled=old[i];Refresh();}}
    void Move(bool reset){if(busy())throw new IOException("请先结束当前聊天或录音");var key=Key;var dst=reset?null:Pick("选择资料目录");if(!reset&&dst==null)return;var next=s.Locations.Next(key,dst);bool retained=reset&&StoragePaths.Items.Any(i=>!StoragePaths.Same(next.Dir(i.Key),s.Locations.Dir(i.Key))&&next.Files(i.Key).Any());
        string explain=retained?"默认位置已有资料。将启用那里的同名资料，当前资料仍保留在原位置。若需保留双方记录，请先创建快照，切换后合并恢复。":"现有文件保留。若目标已有同名资料库，将停止迁移。";
        if(!ask(reset?"恢复默认位置":"迁移资料",s.Locations.Dir(key)+"\n→ "+next.Dir(key)+"\n"+(key==StoragePaths.RootKey?"将同时重设各分项目录。\n":"")+explain))return;Work((ct,p)=>StorageMigration.Change(s,key,dst,ct,retained,p),"位置已更新，原有文件已保留。");}
    void SetSnapshot(bool reset){var d=reset?null:Pick("选择快照目标（可为网络或同步目录）");if(!reset&&d==null)return;Work((ct,p)=>StorageMigration.Change(s,StoragePaths.SnapshotKey,d,ct),"快照目标已更新。");}
    void Backup(){var k=(string)scope.SelectedItem;var payload=Payload;var f=Path.Combine(s.SnapshotRoot,"MIU-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+U.Id()[..6]+".zip");Work((ct,p)=>vault.Create(k,f,ct,p,false,null,payload),"快照已保存："+f);}
    void Restore(bool replace){if(busy())throw new IOException("请先结束当前聊天或录音");var d=new OpenFileDialog{Title="选择 MIU 快照",Filter="MIU 备份 (*.zip)|*.zip"};if(d.ShowDialog(owner)!=true)return;var k=(string)scope.SelectedItem;var payload=Payload;if(!ask(replace?"覆盖所选资料":"合并快照",d.FileName+"\n范围："+k+"\n"+(replace?"将替换所选资料，恢复前会生成快速备份。":"已有资料保留，有冲突时整次撤回。")))return;var f=d.FileName;Work((ct,p)=>{vault.Restore(f,k,replace,ct,p,payload);owner.Dispatcher.Invoke(s.Reload);},"恢复完成。未携带原件的附件可重新定位。");}
}
