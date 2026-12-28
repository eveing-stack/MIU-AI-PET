using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using static Miu.WorkView;

namespace Miu;

sealed partial class Desk
{
    TextBox SystemPrompt082()
    {
        var head=new DockPanel{Margin=new Thickness(0,0,0,6)};
        var count=Text("",12,"muted");count.VerticalAlignment=VerticalAlignment.Center;
        var more=Command(L("展开编辑","Expand editor"),"\uE740",null);
        DockPanel.SetDock(more,Dock.Right);head.Children.Add(more);head.Children.Add(count);
        body.Children.Add(head);
        var box=Field("",s.Prompt,12);
        AutomationProperties.SetName(box,L("系统提示词","System prompt"));
        box.ClearValue(MaxHeightProperty);box.ClearValue(MinHeightProperty);box.Padding=new Thickness(7,6,7,6);
        box.VerticalContentAlignment=VerticalAlignment.Top;box.HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;
        void Resize(object sender,SizeChangedEventArgs args){
            int lines=Math.Clamp((int)((scroll.ActualHeight-255)/19),11,48);
            box.MaxLines=int.MaxValue;box.MinLines=box.MaxLines=lines;
        }
        box.Loaded+=(_,_)=>{scroll.SizeChanged+=Resize;Resize(null,null);box.ScrollToHome();};
        box.Unloaded+=(_,_)=>scroll.SizeChanged-=Resize;
        void Count()=>count.Text=box.Text.Length+L(" 字"," characters");
        box.TextChanged+=(_,_)=>Count(); Count();
        more.Click+=(_,_)=>{
            var shade=new Grid{Background=new SolidColorBrush(Color.FromArgb(76,12,27,56))};
            var sheet=ChatGrid(GridLength.Auto,Fill,GridLength.Auto);
            var title=Text(L("系统提示词","System prompt"),21);title.Margin=new Thickness(0,0,0,15);ChatRow(sheet,title,0);
            var large=new TextBox{AcceptsReturn=true,Text=box.Text,VerticalContentAlignment=VerticalAlignment.Top,
                TextWrapping=TextWrapping.Wrap,FontSize=16,Padding=new Thickness(12),VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
            AutomationProperties.SetName(large,title.Text);ChatRow(sheet,large,1);
            var dock=new DockPanel{Margin=new Thickness(0,15,0,0)};
            var done=Command(L("完成","Done"),"\uE73E",()=>dismissOverlay?.Invoke(),"primaryBtn");
            DockPanel.SetDock(done,Dock.Right);dock.Children.Add(done);
            var note=Text(L("返回后点击「保存人设」生效。","Choose Save profile after returning to apply your changes."),13,"muted",true);
            note.VerticalAlignment=VerticalAlignment.Center;dock.Children.Add(note);ChatRow(sheet,dock,2);
            var pane=Pane(sheet,24,"menu",20);pane.Margin=new Thickness(42);pane.MaxWidth=990;shade.Children.Add(pane);
            large.Select(box.SelectionStart,box.SelectionLength);
            large.Loaded+=(_,_)=>{
                large.UpdateLayout();
                large.ScrollToLine(Math.Max(0,large.GetLineIndexFromCharacterIndex(large.CaretIndex)-3));
            };
            shade.Unloaded+=(_,_)=>{
                if(box.Text!=large.Text)box.Text=large.Text;
                box.Select(large.SelectionStart,large.SelectionLength);
                if(box.IsLoaded){box.Focus();box.ScrollToLine(Math.Max(0,box.GetLineIndexFromCharacterIndex(box.CaretIndex)-2));}
            };
            Overlay(shade,pane,large);
        };
        return box;
    }
}
