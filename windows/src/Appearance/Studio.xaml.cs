#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MiuStudio;

public partial class Studio : UserControl
{
    public Preview View=>Renderer;
    private Look Draft=>View.Look;
    private Lamp Light=>Draft.Lights[View.LightIndex];
    private bool english,dark,pro,narrow,compact,syncing,shortWindow,low;
    private int part,tab,proLight;
    private Look? before;
    private readonly Stack<Look> undo=new(), redo=new();
    private readonly List<Action> sync=new();
    private readonly Dictionary<string,Look> saved;
    private readonly LookBook book;
    internal bool Uses(LookBook library)=>library==book;
    private readonly Look[] bases=Enumerable.Range(0,4).Select(Look.Preset).ToArray();
    private Button? undoButton,redoButton,applyButton,cancelButton;
    private TextBlock? zoomText,status;
    private int shownPreset=-2;
    private string L(string zh,string en)=>english?en:zh;
    private string[] Names=>english?["Porcelain","Crystal","Cinema","Fusion"]:["珍珠白","冰晶","电影柔光","混搭"];
    private string[] Parts=>english?["Shell","Visor","Ears","Eyes","Rim","Shadow"]:["外壳","面罩","猫耳","眼睛","灯带","阴影"];
    internal Studio(LookBook library,bool en,bool useDark,bool reduce)
    {
        book=library;
        saved=new(StringComparer.OrdinalIgnoreCase);
        InitializeComponent();
        View.Book=book;
        View.StateChanged+=BuildOverlay;
        Scroller.ScrollChanged+=(_,_)=>ScheduleThumbnails();
        View.Picked+=index=>{if(index>=0)SelectPart(index);};
        View.LightStart+=BeginEdit;
        View.LightMoved+=SyncValues;
        View.LightEnd+=EndEdit;
        View.ZoomChanged+=ShowZoom;
        SizeChanged+=(_,_)=>Layout();
        Unloaded+=(_,_)=>{CloseStage();ReleaseThumbnails();};
        IsVisibleChanged+=(_,_)=>{
            if(!IsVisible){
                View.Compare=false;
                CloseStage();
                if(finishFlyout==null)EndEdit();
                return;
            }
            ScheduleThumbnails();
            if(finishFlyout!=null)return;
            if(book.Error!=null)Alert(L("未能读取上次外观。已临时使用珍珠白，保存前将保留原文件。","Could not read the last look. Using Porcelain. The original will be preserved on save."));
            else if(!book.HasLighting(Draft.Map))MissingEnvironment();
        };
        pro=book.Pro;
        foreach(var item in book.Looks)saved[item.Key]=item.Value;
        View.Applied=book.Applied.Copy();View.Look=View.Applied.Copy();
        Layout(true);
        Resume(en,useDark,reduce);
    }
    internal void Resume(bool en,bool useDark,bool reduce)
    {
        english=en;
        View.Reduced=reduce||!SystemParameters.ClientAreaAnimation;
        View.Samples=book.Plan.Samples;
        PaintTheme(useDark);
    }
    private bool Dirty=>!LookBook.Same(Draft,View.Applied);
    private static bool Same(Look a,Look b)=>LookBook.Same(a,b);
    private void BeginEdit()=>before??=Draft.Copy();
    private void EndEdit()
    {
        if(before==null)return;
        if(!Same(before,Draft)){undo.Push(before);redo.Clear();}
        before=null;
        UpdateHistory();
        SyncValues();
    }
    public void Adjust(Action<Look> edit)
    {
        BeginEdit();edit(Draft);EndEdit();
    }
    private void ReplaceLook(Look value)
    {
        EndEdit();BeginEdit();View.Look=value.Copy();EndEdit();RefreshPanel();
    }
    public void Choose(int index)=>ReplaceLook(bases[index]);
    public void Undo()=>History(undo,redo);
    public void Redo()=>History(redo,undo);
    private void History(Stack<Look> from,Stack<Look> to)
    {
        EndEdit();
        if(from.Count==0)return;
        to.Push(Draft.Copy());View.Look=from.Pop();RefreshPanel(keepScroll:true);
    }
    private bool Persist(Look applied,string? selected)
    {
        try{
            book.Save(applied,saved,selected,pro,book.KeepHistory);
            return true;
        }catch(Exception ex)when(LookBook.IsInputError(ex)){
            Alert(L("保存失败，请检查目录权限与方案数量（最多 160 个）。","Could not save. Check write access and the 160-look limit.")+"\n"+ex.Message);
            return false;
        }
    }
    public void Apply()
    {
        EndEdit();
        string? selected=saved.FirstOrDefault(item=>Same(Draft,item.Value)).Key;
        ApplyNamed(selected);
    }
    private void ApplyNamed(string? selected)
    {
        if(!book.HasLighting(Draft.Map)){MissingEnvironment();return;}
        if(!Persist(Draft,selected))return;
        View.Applied=Draft.Copy();
        UpdateHistory();
        if(pro&&tab==4)RefreshPanel(true);
    }
    internal bool CanLeave(bool keepDraft,Action leave)
    {
        CloseStage();
        CloseFlyout(false);
        EndEdit();
        if(!keepDraft&&Dirty){
            Ask(L("保留未应用的修改？","Keep your changes?"),
                L("保留后，本次运行期间可回来继续编辑。桌宠仍使用已应用的外观。","You can resume this draft until you quit MIU. Your applied look stays in use."),
                L("保留草稿","Keep draft"),leave,
                L("放弃修改","Discard"),()=>{
                    View.Look=View.Applied.Copy();
                    undo.Clear();redo.Clear();RefreshPanel();
                    leave();
                },L("继续编辑","Keep editing"));
            return false;
        }
        return book.Pro==pro||Persist(View.Applied,book.Selected);
    }
    internal void Keys(KeyEventArgs e)
    {
        if(stage!=null){stage.KeyPressed(e);return;}
        if(finishFlyout!=null){
            if(e.Key==Key.Escape){CloseFlyout(false);e.Handled=true;}
            return;
        }
        if(Keyboard.FocusedElement is TextBox)return;
        if(Keyboard.Modifiers==ModifierKeys.Control){
            if(e.Key==Key.Z)Undo();
            else if(e.Key==Key.Y)Redo();
            else if(e.Key==Key.S)Apply();
            else if(e.Key==Key.D0)View.ResetCamera();
            else return;
        }else if(Keyboard.Modifiers==ModifierKeys.None){
            if(e.Key is >=Key.D1 and <=Key.D4)Choose(e.Key-Key.D1);
            else if(e.Key==Key.F11)OpenStage();
            else return;
        }else return;
        e.Handled=true;
    }
    private void Layout(bool initial=false)
    {
        double w=initial?1000:ActualWidth,h=initial?700:ActualHeight;
        bool stack=w<705,small=w<935;
        bool changed=narrow!=stack||compact!=small||shortWindow!=(h<720)||low!=(h<625);
        low=h<625;shortWindow=h<720;narrow=stack;compact=small;
        Editor.ColumnDefinitions[1].Width=new GridLength(narrow?0:compact?12:18);
        Editor.ColumnDefinitions[2].MinWidth=narrow?0:compact?354:390;
        Editor.ColumnDefinitions[2].Width=narrow?new GridLength(0):new GridLength(compact?45:40,GridUnitType.Star);
        Editor.RowDefinitions[1].Height=new GridLength(narrow?1:0,GridUnitType.Star);
        Editor.RowDefinitions[0].Height=new GridLength(narrow?1.06:1,GridUnitType.Star);
        Inspector.Margin=new Thickness(0,narrow?8:0,0,0);
        Grid.SetColumn(Inspector,narrow?0:2);
        Grid.SetRow(Inspector,narrow?1:0);
        GalleryHeight.Height=new GridLength(narrow?54:Math.Clamp(h*.215,104,192));
        Gallery.RowDefinitions[0].Height=new GridLength(narrow?0:shortWindow?37:45);
        GalleryHead.Visibility=narrow?Visibility.Collapsed:Visibility.Visible;
        MainArea.RowDefinitions[0].Height=new GridLength(narrow||shortWindow?46:52);
        MainArea.RowDefinitions[2].Height=new GridLength(narrow||shortWindow?50:56);
        Editor.Margin=new Thickness(0,narrow||shortWindow?8:16,0,narrow||shortWindow?7:14);
        Presets.Margin=narrow?new Thickness(-3,7,-3,0):new Thickness(-5,0,-5,0);
        if(changed&&!initial)Build();
    }
    private void ClipView(object sender,SizeChangedEventArgs e)=>Viewport.Clip=new RectangleGeometry(new Rect(e.NewSize),15,15);
    internal void Theme(bool value){if(dark!=value)PaintTheme(value);}
    private void PaintTheme(bool value)
    {
        CloseFlyout(false);
        dark=View.Dark=value;
        Resources["active"]=Gradient(dark?"#41516D":"#FFFFFF",dark?"#394A65":"#F9FBFF",dark?"#35435E":"#F2F6FF",90);
        void Set(string name,string light,string dim)=>Resources[name]=Brush(dark?dim:light);
        Set("switchOff","#7B8DA4","#657793");
        Set("ink","#182139","#EEF3FF");Set("muted","#4A5C79","#B6C7E3");Set("brand","#1659DB","#A3C8FF");
        Set("onBrand","#FFFFFF","#0B2142");Set("rim","#F5FFFFFF","#575D7190");Set("focus","#137AF0","#90C8FF");
        Set("edge","#C5D5EF","#566A88");Set("line","#D3DFF3","#364763");Set("field","#AEFFFFFF","#882A3850");
        Set("panel","#99F8FBFF","#92223146");Set("wash","#44638DDF","#6045689D");Set("track","#C9D8EF","#42536A");
        Set("segment","#98D0DFF5","#A8243045");Set("selected","#B2C6DCFF","#774873AC");Set("menu","#F8FBFF","#243147");
        Set("float","#E5F2F7FF","#E2243454");Set("danger","#AF2739","#FFB4B1");
        Build();
    }
    public void Mode(bool professional,int section=0)
    {
        EndEdit();
        if(pro&&!professional)proLight=View.LightIndex;
        if(!pro&&professional)View.LightIndex=proLight;
        if(pro!=professional)shownPreset=-2;
        pro=professional;tab=section;
        if(pro&&tab==1)View.Tool=1;
        if(View.Tool==1&&pro&&tab!=1)View.Tool=0;
        BuildOverlay();RefreshPanel();
    }
    public void Part(int index){part=index;Mode(true,0);}
    private void SelectPart(int index)
    {
        if(index>=5&&index<=9){
            stylePage=3;wearSlot=index-4;
            if(pro)Mode(true,5);else RefreshPanel();
            return;
        }
        if(index<0||index>=Parts.Length)return;
        stylePage=index==2?2:index==3?1:0;
        part=index;
        if(View.Tool!=0){View.Tool=0;BuildOverlay();}
        if(pro)Mode(true,stylePage>0?5:0);else RefreshPanel();
    }
    private void Build()
    {
        View.English=english;
        BuildOverlay();BuildFooter();
        shownPreset=-2;RefreshPanel();
    }
    private void SyncValues()
    {
        if(syncing)return;
        syncing=true;
        try{foreach(var update in sync)update();}
        finally{syncing=false;}
    }
    private void UpdateHistory()
    {
        if(View.IsLoaded&&View.Fallback&&!book.Plan.Enabled)View.Source=Emergency.ForLook(Draft);
        if(undoButton==null||redoButton==null||status==null)return;
        undoButton.IsEnabled=undo.Count>0;redoButton.IsEnabled=redo.Count>0;
        var dirty=Dirty;
        status.Text=dirty?L("有未应用的修改","Unapplied changes"):L("已应用","Applied");
        status.Foreground=B(dirty?"brand":"muted");
        if(applyButton!=null)applyButton.IsEnabled=dirty;
        if(cancelButton!=null)cancelButton.IsEnabled=dirty;
        int selected=Array.FindIndex(bases,item=>Same(Draft,item));
        if(shownPreset!=selected){shownPreset=selected;BuildGallery();}
    }
}
