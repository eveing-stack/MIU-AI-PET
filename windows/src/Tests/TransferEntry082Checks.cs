using System;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Miu;

static partial class Release082Checks
{
    static async Task Entry082(Engine e,string dir){
        var desk=e.Desk;
        bool ButtonNamed(string n)=>Nodes<Button>(desk).Any(c=>AutomationProperties.GetName(c)==n&&c.IsVisible);
        var other=new Store(Path.Combine(dir,"other"));
        var book=new Books(other);book.SaveMemory("演示记忆，等我确认");
        string path=Path.Combine(dir,"示例 - 欢迎使用 MIU.miu");
        new Vault(other,book).Create("换机",path,CancellationToken.None);
        Check(PackageRoute082.Decode(PackageRoute082.Encode(path))==path,"Package route retains spaces, Unicode and long paths");
        foreach(var bad in new[]{@"file:..\unexpected.miu",@"file:\\server\share\test.miu","file:"+path+"\r\nquit","file:"+path+".exe","file:"+path+":secret.miu"})
            Check(PackageRoute082.Decode(bad)==null,"Reject malformed open command");
        desk.Select("首页");desk.PlayWelcome(true);await Task.Delay(460);
        Press(Find<Button>(desk,"跳过动画"));
        await Until(()=>ButtonNamed("直接开始"),"Welcome to import options");
        await Capture(desk,dir,"first-use");
        Press(Find<Button>(desk,"从其他 AI 导入记忆"));
        await Until(()=>ButtonNamed("复制模板"),"Onboarding to AI import");
        await Capture(desk,dir,"first-use-template");
        Press(Find<Button>(desk,"关闭"));
        desk.Select("首页");desk.PlayWelcome();await Task.Delay(420);
        Press(Find<Button>(desk,"跳过动画"));await Task.Delay(620);
        Check(!ButtonNamed("直接开始"),"Replay leaves onboarding closed");

        string pipeName="MIU-AI-PET-"+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(e.S.Config.ToUpperInvariant())))[..18];
        await Task.Run(()=>{
            using var pipe=new NamedPipeClientStream(".",pipeName,PipeDirection.Out);pipe.Connect(3000);
            using var writer=new StreamWriter(pipe);writer.WriteLine(PackageRoute082.Encode(path));
        });
        await Until(()=>ButtonNamed("确认导入"),"Second launch opens verified preview");
        Check(e.Books.MemoryItems().Count==0,"File activation never imports automatically");
        Press(Find<Button>(desk,"取消"));await Task.Delay(150);
        desk.OpenPackage082(path);
        await Until(()=>ButtonNamed("确认导入"),"Direct activation opens preview");
        Press(Find<Button>(desk,"取消"));
        Check(e.Books.MemoryItems().Count==0,"Cancellation leaves profile intact");
        DragEventArgs Drag(RoutedEvent action,params string[] files){
            var data=new DataObject(DataFormats.FileDrop,files);
            var args=(DragEventArgs)Activator.CreateInstance(typeof(DragEventArgs),
                System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic,null,
                new object[]{data,DragDropKeyStates.LeftMouseButton,DragDropEffects.Copy,desk,new Point(350,200)},null);
            args.RoutedEvent=action;desk.RaiseEvent(args);return args;
        }
        Check(!Drag(DragDrop.PreviewDragOverEvent,"image.png").Handled,"Image drop remains available for attachments");
        Check(Drag(DragDrop.PreviewDragOverEvent,path,path).Effects==DragDropEffects.None,"Do not mix packages");
        Check(Drag(DragDrop.PreviewDragOverEvent,@"\\server\share\folder.miu").Effects==DragDropEffects.None,"Use local packages on drop");
        Check(Drag(DragDrop.PreviewDragOverEvent,path).Effects==DragDropEffects.Copy,"Local file accepted for preview");
        Check(Drag(DragDrop.PreviewDropEvent,path).Handled,"Drop reaches the transfer handler");
        await Until(()=>ButtonNamed("确认导入"),"Drop opens verified preview");
        Press(Find<Button>(desk,"取消"));
        Check(e.Books.MemoryItems().Count==0,"Dropping a transfer never writes without confirmation");
    }
}
