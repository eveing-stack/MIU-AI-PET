using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using static Miu.WorkView;

namespace Miu;

sealed partial class Desk
{
    string ChooseModel(string[] ids,string current){
        if(ids.Length==0){Note(L("服务商返回空模型目录。可手动填写模型 ID。","No models returned. Enter a model ID manually."));return null;}
        var panel=new DockPanel{Margin=new Thickness(19,5,19,17)};
        var win=DetailWindow(L("选择日常聊天模型","Choose a chat model"),panel,540,478);
        var query=Input(L("搜索模型","Search models"),L("输入模型名称或 ID","Search by name or ID"));
        query.Margin=new Thickness(0,0,0,12);
        DockPanel.SetDock(query,Dock.Top);panel.Children.Add(query);
        var list=new ListBox{Background=System.Windows.Media.Brushes.Transparent,ItemTemplate=(DataTemplate)FindResource("modelIdRow")};
        ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
        AutomationProperties.SetName(list,win.Title);
        var bar=new DockPanel{Margin=new Thickness(0,12,0,0)};
        var count=WorkView.Text("",13,"secondary");count.VerticalAlignment=VerticalAlignment.Center;
        void Accept(){if(list.SelectedItem!=null)win.DialogResult=true;}
        var apply=Command(L("用于日常聊天","Use for chat"),"\uE73E",Accept,"primaryBtn");apply.IsDefault=true;
        DockPanel.SetDock(apply,Dock.Right);bar.Children.Add(apply);bar.Children.Add(count);
        DockPanel.SetDock(bar,Dock.Bottom);panel.Children.Add(bar);panel.Children.Add(Pane(list,6));
        var all=ids.OrderByDescending(x=>x==current).ThenBy(x=>x).ToArray();
        void Filter(){
            string search=query.Text.Trim();
            var matches=all.Where(x=>x.Contains(search,StringComparison.OrdinalIgnoreCase)).ToArray();
            list.ItemsSource=matches;list.SelectedIndex=matches.Length>0?0:-1;
            apply.IsEnabled=matches.Length>0;
            count.Text=matches.Length==0?L("没有匹配的模型","No matches"):L($"{matches.Length} 个模型",$"{matches.Length} models");
        }
        Filter();query.TextChanged+=(_,_)=>Filter();
        list.MouseDoubleClick+=(_,k)=>{if(ItemsControl.ContainerFromElement(list,k.OriginalSource as DependencyObject) is ListBoxItem)Accept();};
        win.PreviewKeyDown+=(_,k)=>{
            if(k.Key==Key.Escape){k.Handled=true;win.Close();}
            if(k.Key==Key.Down&&query.IsKeyboardFocused&&list.SelectedIndex>=0){
                k.Handled=true;list.Focus();
                (list.ItemContainerGenerator.ContainerFromIndex(list.SelectedIndex) as ListBoxItem)?.Focus();
            }
        };
        win.ContentRendered+=(_,_)=>query.Focus();
        return win.ShowDialog()==true?list.SelectedItem as string:null;
    }
}
