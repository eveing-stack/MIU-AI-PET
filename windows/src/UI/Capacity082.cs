using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using static Miu.WorkView;

namespace Miu;

static class Capacity082
{
    internal static string Format(long n)=>n switch{
        <1024=>$"{n:N0} B", <1048576=>$"{n/1024d:N1} KB",
        <1073741824=>$"{n/1048576d:N1} MB", _=>$"{n/1073741824d:N2} GB"
    };

    // A file name alone is not permission to remove data. Only regenerate thumbnails
    // for images that still have a verified, managed original.
    static IEnumerable<string> Thumbnails(Store s,Books books){
        string cache=Path.Combine(s.CacheRoot,"media326");
        foreach(var row in books.Read("select distinct sha,label from miu_media326 where kind='图片' and copied=1")){
            if(!StorageMedia326.HashName(row[0]))continue;
            string name=StorageMedia326.ObjectName(row[0],row[1]);
            var original=Path.Combine(s.Attachments,"objects",name);
            var thumb=Path.Combine(cache,row[0]+".png");
            StoragePaths.Plain(thumb);StoragePaths.Plain(original);
            if(File.Exists(thumb)&&File.Exists(original)&&StoragePaths.Compare.Equals(U.Hash(original),row[0]))yield return thumb;
        }
    }
    internal static long Clear(Store s,Books books,HashSet<string> confirmed){
        using var op=StorageOperation326.Enter(s,true);using var lease=StorageLease.Enter(s);
        long freed=0;
        foreach(var thumb in Thumbnails(s,books).Distinct(StoragePaths.Compare)){
            if(!confirmed.Contains(thumb))continue;
            var size=new FileInfo(thumb).Length;
            File.Delete(thumb);freed+=size;
        }
        return freed;
    }

    internal static FrameworkElement Build(Engine e){
        var s=e.S;var parent=new StackPanel();
        var row=new DockPanel();
        var refresh=Command(L("重新统计","Recalculate"),"\uE72C",null,"auxBtn",true);
        DockPanel.SetDock(refresh,Dock.Right);row.Children.Add(refresh);
        var total=Text("",20);total.VerticalAlignment=VerticalAlignment.Center;row.Children.Add(total);
        parent.Children.Add(row);
        var scale=new Grid{Height=12,Margin=new Thickness(0,16,0,19)};
        scale.SizeChanged+=(_,_)=>scale.Clip=new RectangleGeometry(new Rect(0,0,scale.ActualWidth,12),6,6);
        parent.Children.Add(scale);
        var keys=new UniformGrid{Rows=1};parent.Children.Add(keys);
        parent.Children.Add(new Border{Height=1,Margin=new Thickness(0,18,0,13)}.Line());
        var info=new DockPanel();
        var dismiss=Command(L("取消","Cancel"),"",null);
        var clear=Command(L("清理缓存","Clear cache"),"\uE74D",null,"uiButton");
        var apply=Command(L("确认清理","Clear now"),"\uE74D",null,"dangerBtn");
        foreach(var x in new[]{clear,apply,dismiss}){DockPanel.SetDock(x,Dock.Right);info.Children.Add(x);}
        var description=Text("",13,"secondary",true);
        description.VerticalAlignment=VerticalAlignment.Center;description.Margin=new Thickness(0,0,14,0);info.Children.Add(description);
        parent.Children.Add(info);
        var note=Text("",12,"muted",true);
        note.Margin=new Thickness(0,6,0,0);parent.Children.Add(note);
        var chart=Pane(parent,18,"homeGlass",17);chart.Margin=new Thickness(0,6,0,16);
        HashSet<string> safe=new(StoragePaths.Compare);
        int version=0;
        void Confirm(bool yes){
            clear.Visibility=yes?Visibility.Collapsed:Visibility.Visible;
            apply.Visibility=dismiss.Visibility=yes?Visibility.Visible:Visibility.Collapsed;
            refresh.IsEnabled=!yes;
            description.Text=yes?L("只删除可以从已保存原图重新生成的缩略图。确认清理？","Remove only thumbnails that can be rebuilt from saved originals?"):
                L("仅清理可重建的缩略图。保留图片原件、聊天、记忆、作品和录音。","Only replaceable thumbnails are cleared. Originals, chats, memories, creations and recordings are kept.");
        }
        async Task Refresh(string done=""){
            int current=++version;
            refresh.IsEnabled=clear.IsEnabled=false;
            total.Text=L("正在统计…","Calculating…");note.Text=done;
            try{
                var (sizes,paths,size)=await Task.Run(()=>{
                    using var op=s.HoldStorage();
                    var sv=s.Locations;
                    long Count(string folder)=>Directory.Exists(folder)?new DirectoryInfo(folder).EnumerateFiles("*",new EnumerationOptions{RecurseSubdirectories=true,AttributesToSkip=FileAttributes.ReparsePoint}).Sum(x=>x.Length):0L;
                    var values=new[]{sv.Bytes("chat")+sv.Bytes("memory"),sv.Bytes("attachments"),sv.Bytes("output")+sv.Bytes("prompts"),
                        sv.Bytes("stickers")+sv.Bytes("restored")+Count(Path.Combine(s.Assets,"character"))+Count(Path.Combine(s.Assets,"native-pet")),sv.Bytes("cache")};
                    var files=Thumbnails(s,e.Books).ToHashSet(StoragePaths.Compare);
                    return(values,files,files.Sum(f=>new FileInfo(f).Length));
                });
                if(current!=version)return;
                safe=paths;
                total.Text=Format(sizes.Sum())+L("   MIU 与资料占用","   MIU and your data");
                string[] names={L("聊天与记忆","Chats & memory"),L("图片与附件","Attachments"),L("生成文件","Creations"),L("角色资源","Character"),L("临时缓存","Cache")};
                string[] colors={"#9079DA","#2ABBB2","#E9A467","#6E99EA","#95A5BC"};
                keys.Children.Clear();scale.Children.Clear();scale.ColumnDefinitions.Clear();
                for(int i=0;i<sizes.Length;i++){
                    var brush=(Brush)new BrushConverter().ConvertFromString(colors[i]);
                    scale.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(sizes[i],GridUnitType.Star)});
                    var segment=new Border{Background=brush,ToolTip=names[i]+"  "+Format(sizes[i])};
                    Grid.SetColumn(segment,i);scale.Children.Add(segment);
                    var key=new StackPanel();var title=new DockPanel();
                    title.Children.Add(new Border{Width=8,Height=8,CornerRadius=new CornerRadius(4),Background=brush,Margin=new Thickness(0,1,7,0)});
                    title.Children.Add(Text(names[i],12,"secondary"));key.Children.Add(title);
                    var value=Text(Format(sizes[i]),15);value.Margin=new Thickness(15,3,0,0);key.Children.Add(value);
                    keys.Children.Add(key);
                }
                note.Text=done+L($"可清理 {Format(size)}。统计包含内置角色资源，不含备份和日志。",$"{Format(size)} can be cleared. Includes built-in character assets. Excludes backups and logs.");
                clear.IsEnabled=size>0;
            }catch(Exception ex){
                total.Text=L("暂时无法统计","Could not calculate storage");note.Text=Words.T(U.Safe(ex.Message));
            }finally{refresh.IsEnabled=true;}
        }
        clear.Click+=(_,_)=>Confirm(true);dismiss.Click+=(_,_)=>Confirm(false);
        apply.Click+=async(_,_)=>{
            info.IsEnabled=false;
            try{
                var freed=await Task.Run(()=>Clear(s,e.Books,safe));
                Confirm(false);await Refresh(L($"已清理 {Format(freed)}。",$"{Format(freed)} cleared. "));
            }catch(Exception ex){Confirm(false);note.Text=Words.T(U.Safe(ex.Message));}
            finally{info.IsEnabled=true;}
        };
        Confirm(false);refresh.Click+=async(_,_)=>await Refresh();chart.Loaded+=async(_,_)=>await Refresh();
        chart.Unloaded+=(_,_)=>version++;
        return chart;
    }
    static Border Line(this Border line){line.SetResourceReference(Border.BackgroundProperty,"separator");return line;}
}
