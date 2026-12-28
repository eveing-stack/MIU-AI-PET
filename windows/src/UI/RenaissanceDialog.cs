using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using static Miu.WorkView;

namespace Miu;
sealed partial class Desk
{
    internal Window DetailWindow(string title,UIElement panel,double width,double height)=>DetailWindow(this,title,panel,width,height);

    static Window DetailWindow(Window owner,string title,UIElement panel,double width,double height,bool resizable=true){
        var win=new Window{Title=Words.T(title),Resources=owner.Resources,FontFamily=owner.FontFamily,Topmost=owner.Topmost,ShowInTaskbar=false,
            Width=Math.Min(width,SystemParameters.WorkArea.Width-24),Height=Math.Min(height,SystemParameters.WorkArea.Height-24),
            ResizeMode=resizable?ResizeMode.CanResize:ResizeMode.NoResize,
            MinWidth=356,MinHeight=Math.Min(226,height),WindowStartupLocation=owner.IsVisible?WindowStartupLocation.CenterOwner:WindowStartupLocation.CenterScreen};
        if(owner.IsVisible)win.Owner=owner;
        StickerWindow(win,panel);
        return win;
    }

    void ShowText(string title,string text){
        bool ocr=title=="Windows OCR · 本机识别";
        var panel=new DockPanel{Margin=new Thickness(20,5,20,16)};
        var win=DetailWindow(ocr?WorkView.L("文字识别","Recognized text"):title,panel,726,520);
        if(ocr){
            var source=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,0,13)};
            source.Children.Add(WorkView.Icon("\uE8FE",15,"brand"));
            source.Children.Add(WorkView.Text(WorkView.L("Windows OCR  ·  本机识别","Windows OCR  ·  On this device"),13,"secondary"));
            source.Children[1].SetValue(MarginProperty,new Thickness(8,0,0,0));
            DockPanel.SetDock(source,Dock.Top);panel.Children.Add(source);
        }

        var box=new TextBox{Text=text??"",IsReadOnly=true,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,
            VerticalContentAlignment=VerticalAlignment.Top,FontSize=15,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Tag=WorkView.L("没有可显示的文字。","No text to display.")};
        box.SetResourceReference(StyleProperty,"homeEditor");
        box.SetResourceReference(ForegroundProperty,"ink");
        TextBlock.SetLineHeight(box,25);
        AutomationProperties.SetName(box,win.Title);
        var bar=new DockPanel{Margin=new Thickness(0,13,0,0)};
        DockPanel.SetDock(bar,Dock.Bottom);panel.Children.Add(bar);
        var count=WorkView.Text("",13,"secondary");count.VerticalAlignment=VerticalAlignment.Center;
        var copy=Command(WorkView.L("复制全文","Copy all"),"\uE8C8",null,"primaryBtn");
        copy.Click+=(_,_)=>ChatCopy.Text(box.SelectionLength==0?box.Text:box.SelectedText,n=>count.Text=Words.T(n));
        copy.IsEnabled=box.Text.Length>0;
        DockPanel.SetDock(copy,Dock.Right);bar.Children.Add(copy);bar.Children.Add(count);
        void Describe(){
            int n=box.SelectionLength;
            count.Text=n>0?WorkView.L($"已选择 {n:N0} 个字符",$"{n:N0} selected"):WorkView.L($"{box.Text.Length:N0} 个字符",$"{box.Text.Length:N0} characters");
            string action=n>0?WorkView.L("复制所选","Copy selection"):WorkView.L("复制全文","Copy all");
            ((TextBlock)((StackPanel)copy.Content).Children[1]).Text=action;
            copy.ToolTip=action;AutomationProperties.SetName(copy,action);
        }
        box.SelectionChanged+=(_,_)=>Describe();Describe();
        panel.Children.Add(Pane(box,17));
        win.PreviewKeyDown+=(_,k)=>{if(k.Key==Key.Escape){k.Handled=true;win.Close();}};
        win.ContentRendered+=(_,_)=>box.Focus();
        win.ShowDialog();
    }

    internal bool PermitR(string title,string message)=>Confirm(this,title,message);

    internal static bool Confirm(Window owner,string title,string message,bool canConfirm=true){
        var panel=new DockPanel{Margin=new Thickness(20,8,20,17)};
        var win=DetailWindow(owner,title,panel,458,202,resizable:false);
        var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,12,0,0)};
        var cancel=Command(canConfirm?WorkView.L("取消","Cancel"):WorkView.L("关闭","Close"),null,()=>win.DialogResult=false);
        cancel.IsCancel=true;cancel.IsDefault=true;actions.Children.Add(cancel);
        if(canConfirm)actions.Children.Add(Command(WorkView.L("确认","Confirm"),null,()=>win.DialogResult=true,"dangerBtn"));
        DockPanel.SetDock(actions,Dock.Bottom);panel.Children.Add(actions);
        var copy=WorkView.Text(Words.T(U.Safe(message)),14,"ink",true);TextBlock.SetLineHeight(copy,22);
        panel.Children.Add(new ScrollViewer{Content=copy,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        win.ContentRendered+=(_,_)=>cancel.Focus();
        return win.ShowDialog()==true;
    }
}