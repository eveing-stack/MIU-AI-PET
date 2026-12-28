using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Miu;

static partial class Release082Checks
{
    static async Task Layout082(Engine e,string dir)
    {
        var desk=e.Desk;
        async Task Render(double scale,string name){
            await Task.Delay(380);
            var root=(FrameworkElement)desk.Content;
            var image=new RenderTargetBitmap((int)Math.Ceiling(root.ActualWidth*scale),(int)Math.Ceiling(root.ActualHeight*scale),
                scale*96,scale*96,PixelFormats.Pbgra32);
            image.Render(root);
            using var file=File.Create(Path.Combine(dir,name+".png"));
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));png.Save(file);
        }
        desk.Width=960;desk.Height=640;
        e.S.Prompt=string.Join("\n",Enumerable.Range(1,151).Select(i=>$"第 {i:D3} 行   我喜欢清暖的晨光，愿你在每一个平常的日子里都能看见窗前小小的花朵。"));
        desk.Select("人设");await Render(1.5,"profile-150");
        var prompt=Find<TextBox>(desk,"系统提示词");
        Check(prompt.Text.Length>6000&&prompt.GetFirstVisibleLineIndex()==0&&prompt.GetLastVisibleLineIndex()>=10,"Long profile starts at top with at least eleven lines");
        prompt.Focus();prompt.CaretIndex=prompt.Text.Length;prompt.ScrollToEnd();
        await Render(1.25,"end-125");
        Check(prompt.GetLastVisibleLineIndex()==prompt.LineCount-1,"Last wrapped line is accessible");
        int before=prompt.GetLastVisibleLineIndex()-prompt.GetFirstVisibleLineIndex();
        desk.Width=1470;desk.Height=988;
        await Render(1.5,"profile-wide-150");
        Check(prompt.GetLastVisibleLineIndex()-prompt.GetFirstVisibleLineIndex()>before,"More lines when window grows");
        prompt.Select(prompt.Text.Length-8,6);
        Press(Find<Button>(desk,"展开编辑"));await Task.Delay(220);
        var full=Nodes<TextBox>(desk).Single(x=>x!=prompt&&x.Text==prompt.Text);
        Check(full.SelectionLength==6&&full.SelectionStart==prompt.SelectionStart,"Expanded edit position survives resize");
        full.SelectedText="盛开的小花朵";string changed=full.Text;
        Press(Find<Button>(desk,"完成"));await Task.Delay(230);
        Press(Nodes<Button>(desk).Single(x=>x.Content?.ToString()=="保存人设"));await Task.Delay(180);
        Check(e.S.Prompt==changed&&File.ReadAllText(Path.Combine(e.S.Config,"system-prompt.txt"))==changed,"Over 6000 characters saved without trimming");
        using(var db=new Db(e.Books.Mem)){
            db.Query("begin");
            for(int i=0;i<1205;i++)db.Query($"insert into mem(body,at) values('I prefer natural light {i:D4}','2025-03-22T06:06:06Z')");
            db.Query("commit");
        }
        Words.English=true;e.S.S["theme"]="深色";e.S.S["language"]="en-US";
        desk.Width=960;desk.Height=640;desk.Select("记忆");desk.ApplyThemeTest();
        await Render(2,"memory-200");
        var box=Find<TextBox>(desk,"Search memories");
        var list=Find<ListBox>(desk,"Long-term memories");
        Check(list.Items.Count==1205&&Nodes<ListBoxItem>(list).Count()<100,"Memory rows stay virtualized at 1205 records");
        box.Text="0";await Render(1.5,"filter-150");
        Check(list.Items.Count>1000&&list.Items.Count<1205&&box.ActualWidth>=130,"Four-digit filtered and total counts leave room to search");
        Check(Math.Abs(box.ActualHeight-Find<ComboBox>(desk,"Filter memories").ActualHeight)<2,"Search field aligns with filter");
        var editor=Find<TextBox>(desk,"Memory text");
        string saved=editor.Text;
        editor.Text+=" (edited)";editor.Select(1,4);
        double minW=desk.MinWidth,minH=desk.MinHeight;
        desk.MinWidth=640;desk.MinHeight=400;
        foreach(var (width,height) in new[]{(731,457),(640,400),(800,480)}){
            desk.Width=width;desk.Height=height;
            await Render(1,$"compact-{width}");
            Check(editor.Text==saved+" (edited)"&&editor.SelectionStart==1&&editor.SelectionLength==4,"Preserve selection while resizing "+width);
            Check(box.ActualWidth>=90&&editor.ActualHeight>=68,"Memory fields stay usable "+width);
            bool Hits(FrameworkElement target){
                foreach(double x in new[]{.2,.5,.8})foreach(double y in new[]{.2,.5,.8}){
                    var point=target.TranslatePoint(new Point(x*target.ActualWidth,y*target.ActualHeight),desk);
                    var hit=desk.InputHitTest(point) as DependencyObject;
                    if(hit==null||hit!=target&&!target.IsAncestorOf(hit))return false;
                }
                return true;
            }
            Check(Hits(Find<Button>(desk,"Settings"))&&Hits(Find<Button>(desk,"Activity")),"Sidebar hit targets "+width);
            Check(Hits(box)&&Hits(editor)&&Hits(Find<Button>(desk,"Delete"))&&Hits(Find<Button>(desk,"Save memory")),"Memory hit targets "+width);
        }
        editor.Text=saved;
        desk.MinWidth=minW;desk.MinHeight=minH;desk.Width=960;desk.Height=640;
        Words.English=false;e.S.S["language"]="zh-CN";e.S.S["theme"]="跟随系统";desk.ApplyThemeTest();
    }
}
