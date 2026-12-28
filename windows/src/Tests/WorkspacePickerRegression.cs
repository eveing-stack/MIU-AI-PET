using System;
using System.Linq;
using System.Windows;

namespace Miu;

// Run on the WPF dispatcher; uses only fixture IDs and never modifies Monitor.Follow or real sessions.
static class WorkspacePickerRegression
{
    internal static void Run(ResourceDictionary styles)
    {
        var pick=new WorkspaceSessionChoice(); pick.Box.Resources=styles;
        var a=new Session{Id="01234567-aaaa-4000-8000-0000000000a1",Title="同名会话"};
        var b=new Session{Id="01234567-bbbb-4000-8000-0000000000b2",Title="同名会话"};
        void Require(bool ok,string why){if(!ok)throw new InvalidOperationException("会话选择器："+why);}
        string Bound(){string id=null;pick.Bind(x=>id=x);return id;}
        pick.Load(new[]{a,b},b.Id,false);pick.Box.ApplyTemplate();pick.Box.Measure(new Size(340,70));pick.Box.Arrange(new Rect(0,0,340,70));
        Require(pick.Box.SelectionBoxItem is string text && text.Contains(b.Title) && text.Contains(b.Id[^8..]),"收起时应显示标题与短 ID");
        Require(pick.Box.Items.Cast<string>().Distinct().Count()==2,"同名行必须可区分");
        pick.Box.SelectedIndex=0;pick.Load(new[]{b,a},b.Id,true);Require(pick.Box.SelectedIndex==1 && Bound()==a.Id,"重排后应绑定原来选中的完整 ID");
        var c=new Session{Id="01234567-cccc-4000-8000-0000000000a1",Title=a.Title};
        pick.Load(new[]{a,c},c.Id,false);Require(pick.Box.Items.Cast<string>().Distinct().Count()==2 && Bound()==c.Id,"即使短 ID 碰撞也能区分");
        pick.Load(new[]{new Session{Id=b.Id}},b.Id,false);Require(pick.Box.SelectedItem is string un && un.StartsWith("未命名会话") && un.EndsWith(b.Id[^8..]),"无标题时也显示短 ID");
        pick.Load(Array.Empty<Session>(),null,true);Require(pick.Box.SelectedIndex==-1 && Bound()==null,"没有会话时不绑定");
    }
}
