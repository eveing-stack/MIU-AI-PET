using System;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using static Miu.WorkView;

namespace Miu;

sealed partial class Desk
{
    Action refreshStatus082;
    void ConnectionStatus082(Func<string,Task> test)
    {
        var row=new DockPanel{LastChildFill=true};
        var status=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(2,0,10,0)};
        var name=Text("",16);
        var hint=Text("",12,"muted",true);hint.Margin=new Thickness(0,4,0,0);
        status.Children.Add(name);status.Children.Add(hint);
        var actions=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        DockPanel.SetDock(actions,Dock.Right);row.Children.Add(actions);row.Children.Add(status);
        void Refresh(){
            if(!actions.IsEnabled)return;
            name.Text=L("尚未配置服务","Set up a connection");
            hint.Text=L("填写服务地址，选择模型后测试。","Enter the service URL and choose a model.");
            if(string.IsNullOrWhiteSpace(s.Get("base")))return;
            try{
                var chat=ProviderCheck.Target(s,"聊天");
                var image=ProviderCheck.Target(s,"图像");
                var latest=new[]{chat,chat with{Kind="chat-text"},image,image with{Kind="图像"}}
                    .Select(x=>(scope:x,record:e.AI.History.Get(x,s.Get("api"))))
                    .OrderByDescending(x=>(long?)x.record["ticks"]??0).First();
                var record=latest.record;
                bool ready=record["ok"]?.GetValue<bool>()==true;
                bool picture=latest.scope.Kind is "图像" or "probe-image";
                name.Text=record.Count==0?L("等待测试","Ready to test"):
                    !ready?L("上次请求未通过","Last request failed"):
                    latest.scope.Kind=="probe-image"?L("已通过图片理解测试","Image test passed"):L("上次连接成功","Last connection succeeded");
                string time=ready&&record["ms"]!=null?"   ·   "+U.S(record,"ms")+" ms":"";
                hint.Text=(picture?L("图片","Image"):L("聊天","Chat"))+"   ·   "+Data.Short(latest.scope.Model,46)+time+"   "+U.S(record,"at");
                if(!ready&&record.Count>0)hint.Text+="\n"+Data.Short(Words.T(U.S(record,"status")),108);
            }catch(Exception){name.Text=L("请检查连接配置","Check your connection settings");}
        }
        refreshStatus082=Refresh;
        void Add(string id,string label,string icon){
            var button=Command(label,icon,()=>Run(async()=>{
                if(!actions.IsEnabled)return;
                actions.IsEnabled=false;
                name.Text=L("正在测试…","Testing…");
                hint.Text=id=="图像"?L("只发送内置红色色块，不读取个人图片。","Only a built-in red swatch is sent. No personal photos."):
                    L("只发送一条简短测试消息。","Sending one short test message.");
                bool passed=false;
                try{await test(id);passed=true;}
                catch(Exception ex){name.Text=L("本次测试未通过","Test failed");hint.Text=Engine.Friendly082(ex);}
                finally{actions.IsEnabled=true;if(passed)Refresh();}
            }));
            button.ToolTip=id=="图像"?L("保存配置并发送内置色块，验证所选模型能否看图。","Save settings and test image recognition using a built-in color swatch."):
                L("保存配置并发送一条测试消息。","Save settings and send a short test.");
            actions.Children.Add(button);
        }
        Add("聊天",L("测试连接","Test connection"),"\uE968");
        Add("图像",L("测试图片理解","Test image understanding"),"\uE91B");
        var card=Pane(row,15,"homeGlass",16);
        card.Margin=new Thickness(0,7,0,9);canvas.Children.Insert(0,card);
        card.Unloaded+=(_,_)=>{if(refreshStatus082==Refresh)refreshStatus082=null;};Refresh();
    }
}
