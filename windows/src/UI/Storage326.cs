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
    public void Storage326(){canvas.Children.Add(Capacity082.Build(e));body=SegmentR(canvas,"资料位置","聊天、记忆和附件可放在不同的本机磁盘。更换位置会保留原文件。");
        body.Children.Add(new StoragePanel326(this,s,e.Ask,()=>e.Busy||e.Voice.Recording));}
}
sealed class StoragePanel326 : StackPanel
{
    readonly Window owner;readonly Store s;readonly Func<string,string,bool> ask;readonly Func<bool> busy;
    readonly ComboBox kind=new();readonly TextBlock path=new(), size=new(), status=new();readonly List<Control> controls=new();readonly Button cancel=new(){Content=Words.T("取消操作")};int sizeVersion;CancellationTokenSource job;
    string Key=>kind.SelectedIndex<=0?StoragePaths.RootKey:StoragePaths.Items[kind.SelectedIndex-1].Key;
    internal StoragePanel326(Window owner,Store s,Func<string,string,bool> ask,Func<bool> busy){this.owner=owner;this.s=s;this.ask=ask;this.busy=busy;
        Setup(kind,"资料类别");kind.Items.Add("资料主目录");foreach(var i in StoragePaths.Items)kind.Items.Add(i.Label);kind.SelectedIndex=0;Children.Add(kind);Describe(path,"当前实际路径");Describe(size,"资料大小");
        Row(("选择位置…",()=>Move(false)),("打开",()=>Open(s.Locations.Dir(Key))),("恢复默认…",()=>Move(true)),("刷新大小",()=>Refresh()));
        Describe(status,"操作状态");AutomationProperties.SetLiveSetting(status,AutomationLiveSetting.Polite);cancel.HorizontalAlignment=HorizontalAlignment.Left;cancel.SetResourceReference(StyleProperty,"uiButton");cancel.Visibility=Visibility.Collapsed;cancel.Click+=(o,k)=>job?.Cancel();Children.Add(cancel);kind.SelectionChanged+=(o,k)=>Refresh();Unloaded+=(o,k)=>{sizeVersion++;};Loaded+=(o,k)=>Refresh();Refresh();}
    void Setup(ComboBox c,string name){if(Words.English)c.ItemTemplate=Words.Options();c.MinHeight=32;c.Margin=new Thickness(0,4,0,6);AutomationProperties.SetName(c,Words.T(name));controls.Add(c);}
    TextBlock Text(string t,double px){var b=new TextBlock{Text=Words.T(t),FontSize=px,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,2,0,4)};b.SetResourceReference(TextBlock.ForegroundProperty,"secondary");Children.Add(b);return b;}
    void Describe(TextBlock t,string name){t.TextWrapping=TextWrapping.Wrap;t.Margin=new Thickness(0,2,0,3);t.SetResourceReference(TextBlock.ForegroundProperty,"secondary");AutomationProperties.SetName(t,Words.T(name));Children.Add(t);}
    void Row(params (string Label,Action Click)[] buttons){var w=new WrapPanel{Margin=new Thickness(0,4,0,6)};Children.Add(w);foreach(var item in buttons){var b=new Button{Content=Words.T(item.Label),Margin=new Thickness(0,2,8,2)};b.SetResourceReference(StyleProperty,"uiButton");b.Click+=(o,k)=>{try{item.Click();}catch(Exception ex){status.Text=Words.T(ex.Message);}};w.Children.Add(b);controls.Add(b);}}
    async void Refresh(){try{int epoch=++sizeVersion;var locations=s.Locations;var key=Key;path.Text=locations.Dir(key);size.Text=WorkView.L("正在计算资料大小…","Calculating size…");var bytes=await Task.Run(()=>key==StoragePaths.RootKey?StoragePaths.Items.Sum(i=>locations.Bytes(i.Key)):locations.Bytes(key));await Dispatcher.InvokeAsync(()=>{if(epoch==sizeVersion)size.Text=(key==StoragePaths.RootKey?WorkView.L("用户资料（含本机备份和日志）   ","User files including local backups and logs   "):WorkView.L("此类别   ","This category   "))+Capacity082.Format(bytes);});}catch(Exception ex){await Dispatcher.InvokeAsync(()=>size.Text=WorkView.L("大小未能读取。","Size unavailable. ")+Words.T(ex.Message));}}
    void Open(string d){if(!Directory.Exists(d))throw new IOException(WorkView.L("目录不存在或尚未连接。","The folder does not exist or is offline."));Process.Start(new ProcessStartInfo("explorer.exe"){UseShellExecute=false,ArgumentList={d}});}
    string Pick(string title){var d=new OpenFolderDialog{Title=Words.T(title),Multiselect=false};return d.ShowDialog(owner)==true?d.FolderName:null;}
    async void Work(Action<CancellationToken,Action<string>> action,string done){if(job!=null)return;var old=controls.Select(x=>x.IsEnabled).ToArray();job=new();foreach(var c in controls)c.IsEnabled=false;cancel.Visibility=Visibility.Visible;status.Text=WorkView.L("正在准备…","Preparing…");var progress=new Progress<string>(t=>{if(job!=null)status.Text=Words.T(t);});try{await Task.Run(()=>action(job.Token,((IProgress<string>)progress).Report));status.Text=Words.T(done);}catch(OperationCanceledException){status.Text=WorkView.L("操作已取消。","Cancelled.");}catch(Exception ex){status.Text=Words.T(ex.Message);}finally{job.Dispose();job=null;cancel.Visibility=Visibility.Collapsed;for(int i=0;i<controls.Count;i++)controls[i].IsEnabled=old[i];Refresh();}}
    void Move(bool reset){if(busy())throw new IOException("请先结束当前聊天或录音");var key=Key;var dst=reset?null:Pick("选择资料目录");if(!reset&&dst==null)return;var next=s.Locations.Next(key,dst);bool retained=reset&&StoragePaths.Items.Any(i=>!StoragePaths.Same(next.Dir(i.Key),s.Locations.Dir(i.Key))&&next.Files(i.Key).Any());
        string explain=Words.English?(retained?"The default folder already contains data. Those files will be used. Your current files remain where they are. To keep both, back up first, then merge after switching.":"Original files are kept. A matching database at the destination stops the move."):retained?"默认位置已有资料。将启用那里的同名资料，当前资料仍保留在原位置。若需保留双方记录，请先备份，切换后选择「合并已有数据」。":"现有文件保留。若目标已有同名资料库，将停止迁移。";
        if(!ask(reset?WorkView.L("恢复默认位置","Reset storage location"):WorkView.L("移动资料","Move data"),s.Locations.Dir(key)+"\n→ "+next.Dir(key)+"\n"+(key==StoragePaths.RootKey?WorkView.L("聊天、记忆和附件等资料都会改用新位置。\n","This changes the location of all categories, including chats, memories and attachments.\n"):"")+explain))return;Work((ct,p)=>StorageMigration.Change(s,key,dst,ct,retained,p),"位置已更新，原有文件已保留。");}
}
