#nullable enable
using System;
using System.IO;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace MiuStudio;

public partial class Studio
{
    private void SaveAs()=>NameLook(L("另存为个人方案","Save a new look"),L("我的方案 ","My look ")+(saved.Count+1),Draft);
    private void NameLook(string title,string suggested,Look value,string? rename=null)
    {
        var body=new StackPanel();
        body.Children.Add(PanelTitle(title));
        var box=new TextBox{MaxLength=40,Height=39,Margin=new Thickness(0,16,0,8),Text=rename??LookBook.Unique(saved,suggested)};
        AutomationProperties.SetName(box,L("方案名称","Look name"));
        body.Children.Add(box);
        var message=Paragraph("",B("muted"));body.Children.Add(message);
        var controls=Row();controls.HorizontalAlignment=HorizontalAlignment.Right;
        var cancel=ButtonFor(L("取消","Cancel"),()=>CloseFlyout(false));cancel.Margin=new Thickness(0,0,8,0);
        var save=ButtonFor(L("保存","Save"),()=>CloseFlyout(true));Primary(save);save.Height=37;
        controls.Children.Add(cancel);controls.Children.Add(save);body.Children.Add(controls);
        void Check(){
            var name=box.Text.Trim();
            bool duplicate=saved.ContainsKey(name)&&!String.Equals(name,rename,StringComparison.OrdinalIgnoreCase);
            save.IsEnabled=LookBook.ValidName(name)&&!duplicate;
            message.Foreground=B(save.IsEnabled?"muted":"danger");
            message.Text=duplicate?L("名称已使用，请换一个。","Name already in use."):
                !save.IsEnabled?L("请使用 1–40 个字符，避开文件名中的特殊符号。","Use 1–40 characters. Avoid reserved file characters."):
                L("仅保存到“我的方案”。应用后才会更新桌宠。","Saved to My looks. Apply the look to update your pet.");
        }
        box.TextChanged+=(_,_)=>Check();Check();
        box.KeyDown+=(_,e)=>{if(e.Key==Key.Enter&&save.IsEnabled){CloseFlyout(true);e.Handled=true;}};
        ShowPanel(body,ok=>{
            if(!ok)return;
            string name=box.Text.Trim();
            string? active=book.Selected;
            if(rename!=null){saved.Remove(rename);if(active==rename)active=name;}
            saved.Add(name,value.Copy());
            if(!Persist(View.Applied,active)){
                saved.Remove(name);
                if(rename!=null)saved[rename]=value;
                return;
            }
            Mode(true,4);
        });
        box.Focus();box.SelectAll();
    }
    private void DeleteLook(string name,Look value)
    {
        bool active=book.Selected==name;
        var message=active?L("正在使用此方案。删除后桌宠会恢复珍珠白，其他方案不受影响。","This look is in use. Your pet will return to Porcelain. Other looks will stay."):
                            L("此操作无法撤销。不会删除已导出的外观文件。","This cannot be undone. Exported files are kept.");
        Ask(L("删除方案？","Delete look?"),name+"\n"+message,L("删除","Delete"),()=>{
            bool clean=!Dirty;
            saved.Remove(name);
            if(!Persist(active?bases[0]:View.Applied,active?null:book.Selected)){saved[name]=value;return;}
            if(active){
                View.Applied=book.Applied.Copy();
                if(clean)View.Look=View.Applied.Copy();
            }
            RefreshPanel(true);
        },cancel:L("取消","Cancel"));
    }
    private readonly List<(Image frame,Look look,string key)> lookRows=new(),extraRows=new();
    private readonly Dictionary<string,ImageSource> thumbCache=new();
    private readonly Queue<string> thumbOrder=new();
    private readonly Queue<(Look look,string key)> upcoming=new();
    private Optics? thumbGpu;
    private bool queued;
    private string ThumbnailKey(Look look)=>Emergency.Key(look)+
        (look.Smart?$"/{book.Dark}/{DateTime.Now.Ticks/TimeSpan.TicksPerMinute/10}":"");
    private void Prepare(int count,Action<Look,int> change)
    {
        for(int i=0;i<count;i++){
            var look=Draft.Copy();change(look,i);
            string key=ThumbnailKey(look);
            if(!thumbCache.ContainsKey(key))upcoming.Enqueue((look,key));
        }
    }
    private void Thumbnail(Image frame,Look look,bool inPanel=true)
    {
        if(!book.Plan.Enabled){frame.Source=Emergency.ForLook(look);return;}
        string key=ThumbnailKey(look);
        if(thumbCache.TryGetValue(key,out var image))frame.Source=image;
        if(inPanel)lookRows.Add((frame,look,key));
        else{
            frame.Loaded+=(_,_)=>{extraRows.Add((frame,look,key));ScheduleThumbnails();};
            frame.Unloaded+=(_,_)=>extraRows.RemoveAll(row=>row.frame==frame);
        }
    }
    private void ScheduleThumbnails()
    {
        if(queued||lookRows.Count+extraRows.Count==0)return;
        queued=true;
        // Start the first small grid during layout. Once mounted, let input and layout finish first.
        if(IsVisible&&!IsLoaded&&lookRows.Count is >0 and <=12)DrawThumbnails();
        else Dispatcher.InvokeAsync(DrawThumbnails,System.Windows.Threading.DispatcherPriority.Loaded);
    }
    private async void DrawThumbnails()
    {
        try{
            while(IsVisible&&book.Plan.Enabled){
                Image? target=null;
                Look? next=null;
                string id="";
                foreach(var (frame,look,key) in lookRows.Concat(extraRows)){
                    if((IsLoaded||lookRows.Count>12)&&(!frame.IsVisible||!frame.IsLoaded))continue;
                    if(lookRows.Count>12&&Scroller.IsAncestorOf(frame)){
                        double y=frame.TranslatePoint(new Point(),Scroller).Y;
                        if(y < -200||y>Scroller.ActualHeight+150){frame.Source=null;continue;}
                        if(y < -72||y>Scroller.ActualHeight+20)continue;
                    }
                    if(frame.Source!=null)continue;
                    if(thumbCache.TryGetValue(key,out var hit)){frame.Source=hit;continue;}
                    target=frame;next=look;id=key;break;
                }
                bool night=book.Dark;
                if(next==null){
                    // Render one adjacent row group without waiting for WPF between tiles.
                    var warm=new List<(Look look,string key)>(6);
                    while(warm.Count<6&&upcoming.TryDequeue(out var row)){
                        if(!thumbCache.ContainsKey(row.key)&&!warm.Any(x=>x.key==row.key))warm.Add(row);
                    }
                    if(warm.Count==0)return;
                    var ready=await Task.Run(()=>warm.Select(x=>RenderThumbnail(x.look,night)).ToArray());
                    for(int i=0;i<warm.Count;i++)CacheThumbnail(warm[i].key,ready[i]);
                    continue;
                }
                var image=await Task.Run(()=>RenderThumbnail(next,night));
                CacheThumbnail(id,image);
                if(target!=null)target.Source=image;
            }
        }finally{
            queued=false;
            if(!IsLoaded)ReleaseThumbnails();
        }
    }
    private void CacheThumbnail(string id,ImageSource image)
    {
        if(image is not System.Windows.Media.Imaging.WriteableBitmap)return;
        if(thumbCache.Count>=96)thumbCache.Remove(thumbOrder.Dequeue());
        thumbCache[id]=image;thumbOrder.Enqueue(id);
    }
    private ImageSource RenderThumbnail(Look look,bool night)
    {
        try{
            if(Emergency.Exact(look) is {} preset)return preset;
            var gpu=thumbGpu??=Optics.TryOpen();
            if(gpu==null)return Emergency.ForLook(look);
            gpu.Uniform.Book=book;
            gpu.Uniform.Dark=night;
            gpu.Uniform.Reduced=true;
            gpu.Uniform.LightSlots??=new string?[8];
            var image=gpu.Frame(192,192,look,new Pose(),-1,1.02);
            image.Freeze();return image;
        }catch(Exception e)when(Optics.DeviceError(e)){thumbGpu?.Dispose();thumbGpu=null;return Emergency.ForLook(look);}
    }
    private void ReleaseThumbnails()
    {
        if(queued)return;
        thumbGpu?.Dispose();thumbGpu=null;
    }
    private void MyLooks()
    {
        Label(L("我的方案","My looks"),major:true);
        var actions=new UniformGrid{Columns=3};
        void Action(string name,Action action){
            var b=ButtonFor(name,action);Outline(b);b.Height=38;b.Margin=new Thickness(2,0,2,0);
            actions.Children.Add(b);
        }
        Action(L("新建方案","Save new"),SaveAs);
        Action(L("导入","Import"),ImportSkin);
        Action(L("导出","Export"),()=>ExportSkin(Draft,null));
        Add(actions,12);
        if(saved.Count==0){
            Add(Paragraph(L("调出喜欢的外观后，点击「另存为」保留方案。也可以导入 .miuskin 外观文件。",
                "Save a personal look with Save as, or import a .miuskin file."),B("muted")),20);
        }
        foreach(var (name,look) in saved.Reverse()){
            var row=new DockPanel();
            var more=Tiny("\uE712",L("管理 ","Manage ")+name,()=>{},34);
            more.Click+=(_,_)=>MenuFor(more,english?["Duplicate","Rename","Export","Delete"]:["复制","重命名","导出","删除"],-1,i=>{
                if(i==0)NameLook(L("复制方案","Duplicate look"),name,look);
                if(i==1)NameLook(L("重命名","Rename"),name,look,name);
                if(i==2)ExportSkin(look,name);
                if(i==3)DeleteLook(name,look);
            });
            DockIn(row,more,Dock.Right);
            bool active=book.Selected==name;
            var use=ButtonFor(active?L("使用中","Active"):L("应用","Apply"),()=>{
                if(!book.HasLighting(look.Map)){ReplaceLook(look);MissingEnvironment();return;}
                ReplaceLook(look);ApplyNamed(name);
            },L("应用 ","Apply ")+name);
            use.FontSize=13;use.Foreground=B(active?"muted":"brand");use.IsEnabled=!active;
            DockIn(row,use,Dock.Right);
            var preview=new DockPanel();
            var frame=new Image{Height=44,Width=47,Margin=new Thickness(0,0,10,0)};
            Thumbnail(frame,look);
            DockIn(preview,frame,Dock.Left);
            var label=Text(name,14.5);preview.Children.Add(label);
            var b=ButtonFor(preview,()=>{ReplaceLook(look);if(!book.HasLighting(look.Map))MissingEnvironment();},L("预览 ","Preview ")+name);
            b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            if(Same(look,Draft))b.Background=B("selected");
            row.Children.Add(b);Add(row,10);
        }
        ScheduleThumbnails();
        var restore=ButtonFor(L("回到已应用的外观","Restore applied look"),()=>ReplaceLook(View.Applied));Outline(restore);
        restore.IsEnabled=Dirty;Add(restore,18);
    }
    private void ImportSkin()
    {
        var open=new OpenFileDialog{Title=L("导入外观","Import look"),Filter="MIU (*.miuskin)|*.miuskin",CheckFileExists=true,AddToRecent=false};
        if(open.ShowDialog(Window.GetWindow(this))!=true)return;
        try{PreviewImport(LookBook.ReadSkin(open.FileName));}
        catch(Exception ex)when(LookBook.IsInputError(ex)){Alert(L("无法读取此外观文件。请检查版本、参数与文件完整性。","Could not read this look. Check its version, values and file integrity."));}
    }
    internal void PreviewImport(LookBook.Skin skin)
    {
        string name=LookBook.Unique(saved,skin.Name);
        var old=Draft;
        bool missing=skin.Lighting==null&&!book.HasLighting(skin.Appearance.Map);
        View.TempLighting=skin.Lighting;
        View.Look=skin.Appearance.Copy();
        if(missing)Draft.Map="";
        var body=new StackPanel();
        body.Children.Add(PanelTitle(L("导入预览","Preview import")));
        body.Children.Add(Paragraph(name+"\n"+(missing?L("环境文件缺失，使用内置摄影棚。","Missing environment. Using the built-in studio."):
            L("确认后加入我的方案。点击「应用外观」才会更新桌宠。","Save this look to My looks. Choose Apply look to update your pet.")),B("muted")));
        var controls=Row();controls.HorizontalAlignment=HorizontalAlignment.Right;
        var cancel=ButtonFor(L("取消","Cancel"),()=>CloseFlyout(false));cancel.Margin=new Thickness(0,0,9,0);
        var add=ButtonFor(L("保留方案","Keep look"),()=>CloseFlyout(true));Primary(add);add.Height=38;
        controls.Children.Add(cancel);controls.Children.Add(add);body.Children.Add(controls);
        ShowPanel(body,ok=>{
            var imported=Draft;View.Look=old;View.TempLighting=null;
            if(!ok)return;
            if(skin.Lighting!=null&&!KeepMap(skin.Lighting))return;
            saved.Add(name,imported.Copy());
            if(!Persist(View.Applied,book.Selected)){saved.Remove(name);return;}
            ReplaceLook(imported);Mode(true,4);
        },true);
    }
    private void ExportSkin(Look look,string? selected)
    {
        string name=selected??saved.FirstOrDefault(x=>Same(x.Value,look)).Key??L("我的 MIU","My MIU");
        bool available=look.Map!=""&&book.HasLighting(look.Map);
        var body=new StackPanel();
        body.Children.Add(PanelTitle(L("分享外观","Share look")));
        var include=new CheckBox{Content=L("包含本地环境贴图","Include local environment"),Foreground=B("ink"),FontSize=14,Margin=new Thickness(0,15,0,0)};
        if(available)body.Children.Add(include);
        var info=Paragraph("",B("muted"));body.Children.Add(info);
        var controls=Row();controls.HorizontalAlignment=HorizontalAlignment.Right;
        var cancel=ButtonFor(L("取消","Cancel"),()=>CloseFlyout(false));cancel.Margin=new Thickness(0,0,9,0);
        var save=ButtonFor(L("导出","Export"),()=>CloseFlyout(true));Primary(save);save.Height=37;
        controls.Children.Add(cancel);controls.Children.Add(save);body.Children.Add(controls);
        byte[]? data=null;
        void Update(){
            bool with=include.IsChecked==true;
            try{
                data=book.Pack(name,look,with);
                info.Text=name+".miuskin   ·   "+(data.Length/1024d).ToString("0.0")+" KiB\n"+
                    L("材质、颜色、灯光及","Materials, colors, lighting and ")+(with?L("本地环境贴图","local environment"):L("内置环境","built-in environment"))+
                    L("。不含对话和个人资料。完整换机请用 .miu 备份。",". No chats or personal data. Use .miu for a full backup.");
                save.IsEnabled=true;
            }catch(Exception ex)when(LookBook.IsInputError(ex)){
                save.IsEnabled=false;info.Text=L("读取失败，请改用内置环境。","Cannot read the map. Use the built-in environment.");
            }
        }
        include.Checked+=(_,_)=>Update();include.Unchecked+=(_,_)=>Update();Update();
        ShowPanel(body,ok=>{
            if(!ok||data==null)return;
            var dlg=new SaveFileDialog{Title=L("导出外观","Export look"),Filter="MIU (*.miuskin)|*.miuskin",FileName=name+".miuskin",DefaultExt=".miuskin",AddToRecent=false};
            if(dlg.ShowDialog(Window.GetWindow(this))!=true)return;
            try{LookBook.Write(dlg.FileName,data);}
            catch(Exception ex)when(LookBook.IsInputError(ex)){Alert(L("无法写入，请检查空间与权限。","Could not save. Check disk space and permissions."));}
        });
    }
}
