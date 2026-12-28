using System;
using System.Linq;
using System.Text.Json.Nodes;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using static Miu.WorkView;

namespace Miu;

sealed partial class Desk
{
    internal HashSet<string> Favorites082(){
        var id=Permissions326.Digest(s.Get("base").TrimEnd('/'));
        return s.S["favoriteModels"] is JsonObject all&&all[id] is JsonArray ids?
            ids.Select(x=>x?.ToString()).Where(x=>!string.IsNullOrEmpty(x)).ToHashSet(StringComparer.Ordinal):new();
    }

    void SaveFavorites082(HashSet<string> favorites){
        if(s.S["favoriteModels"] is not JsonObject)s.S["favoriteModels"]=new JsonObject();
        var all=(JsonObject)s.S["favoriteModels"];
        var id=Permissions326.Digest(s.Get("base").TrimEnd('/'));
        all[id]=new JsonArray(favorites.Order().Select(x=>(JsonNode)JsonValue.Create(x)).ToArray());
        s.Save();
    }
    sealed record ModelChoice082(string Id,bool Starred){
        public Visibility Mark=>Starred?Visibility.Visible:Visibility.Collapsed;
        public override string ToString()=>Id;
    }

    internal string ChooseModel(string[] ids,string current,string purpose=null){
        if(ids.Length==0){Note(L("服务商返回空模型目录。可手动填写模型 ID。","No models returned. Enter a model ID manually."));return null;}
        var panel=new DockPanel{Margin=new Thickness(19,5,19,17)};
        var win=DetailWindow(purpose??L("选择日常聊天模型","Choose a chat model"),panel,588,523);
        var query=Input(L("搜索模型","Search models"),L("输入模型名称或 ID","Search by name or ID"));
        var filters=new DockPanel{Margin=new Thickness(0,0,0,12)};
        var only=new CheckBox{Content=L("只看收藏","Favorites only"),Margin=new Thickness(14,0,0,0),VerticalAlignment=VerticalAlignment.Center};
        DockPanel.SetDock(only,Dock.Right);filters.Children.Add(only);
        query.Height=40;query.Style=(Style)FindResource("search082");filters.Children.Add(query);
        DockPanel.SetDock(filters,Dock.Top);panel.Children.Add(filters);
        var favorites=Favorites082();
        var list=new ListBox{Background=System.Windows.Media.Brushes.Transparent,ItemTemplate=(DataTemplate)FindResource("modelIdRow")};
        ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);
        AutomationProperties.SetName(list,win.Title);
        var bar=new DockPanel{Margin=new Thickness(0,12,0,0)};
        var count=WorkView.Text("",13,"secondary");count.VerticalAlignment=VerticalAlignment.Center;
        void Accept(){if(list.SelectedItem!=null)win.DialogResult=true;}
        var apply=Command(purpose!=null?L("使用此模型","Use model"):L("用于日常聊天","Use for chat"),"\uE73E",Accept,"primaryBtn");apply.IsDefault=true;
        DockPanel.SetDock(apply,Dock.Right);bar.Children.Add(apply);
        var star=Command(L("收藏模型","Favorite"),"\uE734",null);
        DockPanel.SetDock(star,Dock.Right);bar.Children.Add(star);bar.Children.Add(count);
        list.SelectionChanged+=(_,_)=>{
            star.IsEnabled=list.SelectedItem!=null;
            bool on=list.SelectedItem is ModelChoice082 {Starred:true};
            string label=on?L("取消收藏","Unfavorite"):L("收藏模型","Favorite");
            AutomationProperties.SetName(star,label);star.ToolTip=label;
            if(star.Content is StackPanel content){
                content.Children.OfType<TextBlock>().Last().Text=label;
                content.Children.OfType<TextBlock>().First().Text=on?"\uE735":"\uE734";
            }
        };
        DockPanel.SetDock(bar,Dock.Bottom);panel.Children.Add(bar);panel.Children.Add(Pane(list,6));
        var all=ids.OrderByDescending(x=>x==current).ThenBy(x=>x).ToArray();
        void Filter(){
            string search=query.Text.Trim();
            var matches=all.Where(x=>x.Contains(search,StringComparison.OrdinalIgnoreCase)&&(only.IsChecked!=true||favorites.Contains(x)))
                .Select(x=>new ModelChoice082(x,favorites.Contains(x))).OrderByDescending(x=>x.Starred).ToArray();
            string value=(list.SelectedItem as ModelChoice082)?.Id??current;
            list.ItemsSource=matches;list.SelectedItem=matches.FirstOrDefault(x=>x.Id==value)??matches.FirstOrDefault();
            if(list.SelectedItem!=null)list.ScrollIntoView(list.SelectedItem);
            star.IsEnabled=matches.Length>0;
            apply.IsEnabled=matches.Length>0;
            count.Text=matches.Length==0?L("没有匹配的模型","No matches"):L($"{matches.Length} 个模型",$"{matches.Length} models");
        }
        Filter();query.TextChanged+=(_,_)=>Filter();only.Click+=(_,_)=>Filter();
        star.Click+=(_,_)=>{
            if(list.SelectedItem is not ModelChoice082 choice)return;
            if(!favorites.Remove(choice.Id))favorites.Add(choice.Id);
            try{SaveFavorites082(favorites);Filter();}catch(Exception ex){count.Text=U.Safe(ex.Message);}
        };
        list.MouseDoubleClick+=(_,k)=>{if(ItemsControl.ContainerFromElement(list,k.OriginalSource as DependencyObject) is ListBoxItem)Accept();};
        win.PreviewKeyDown+=(_,k)=>{
            if(k.Key==Key.Escape){k.Handled=true;win.Close();}
            if(k.Key==Key.Down&&query.IsKeyboardFocused&&list.SelectedIndex>=0){
                k.Handled=true;list.Focus();
                (list.ItemContainerGenerator.ContainerFromIndex(list.SelectedIndex) as ListBoxItem)?.Focus();
            }
        };
        win.ContentRendered+=(_,_)=>query.Focus();
        return win.ShowDialog()==true?(list.SelectedItem as ModelChoice082)?.Id:null;
    }
}
