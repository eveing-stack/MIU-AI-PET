using System;using System.Drawing;using System.Windows.Forms;
internal sealed class ControlCopyFixture:Form {
 readonly TextBox editor=new TextBox{Name="SampleField",Text="Select this fixture text",Multiline=true,Left=16,Top=14,Width=400,Height=58};readonly Button action=new Button{Name="SampleButton",Text="测试调用",Left=16,Top=92,Width=145};int invokes;
 ControlCopyFixture(){Text="MIU · 隔离电脑控制验收";StartPosition=FormStartPosition.CenterScreen;ClientSize=new Size(475,235);AutoScroll=true;Controls.Add(editor);Controls.Add(action);action.Click+=(o,k)=>action.Text="已调用 "+(++invokes);Controls.Add(new Label{Top=550,Left=10,Text="滚动到底部"});}
 [STAThread]static void Main(){Application.EnableVisualStyles();Application.Run(new ControlCopyFixture());}
}
