using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Miu;

internal static class ChatCopy {
    internal static Action<string> Write=Clipboard.SetText;
    static int request;

    internal static Button Icon(string label,Action click,bool caption=false) {
        var b=new Button {
            Content=Words.T(label),ToolTip=Words.T(label),MinHeight=24,Height=26,
            Padding=new Thickness(5,0,5,0),Margin=new Thickness(1),VerticalAlignment=VerticalAlignment.Center
        };
        if(!caption)b.Width=27;
        b.SetResourceReference(FrameworkElement.StyleProperty,"auxBtn");
        b.SetResourceReference(ContentControl.ContentTemplateProperty,caption?"copyAction":"copyGlyph");
        AutomationProperties.SetName(b,Words.T(label));
        b.Click+=(_,a)=>{a.Handled=true;click();};
        return b;
    }

    internal static async void Text(string text,Action<string> notice) {
        if(string.IsNullOrEmpty(text))return;
        int id=++request;
        for(int i=0;id==request;i++){
            try{Write(text);notice("已复制到剪贴板。");return;}
            catch(COMException ex)when(ex.HResult==unchecked((int)0x800401D0)&&i<6){
                await Task.Delay(60*(i+1));
            }
            catch(Exception ex)when(ex is COMException or System.Threading.ThreadStateException or InvalidOperationException){
                notice("剪贴板正被其他程序占用，请再复制一次。");return;
            }
        }
    }

    internal static async void Session(Books books,Action<string> notice,string target=null){
        string active=books.Session,sid=target??active;
        int id=++request;
        try{
            string user=Words.T("你");
            string message=await Task.Run(()=>{
                using var output=new StringWriter();
                Desk.WriteSession(books,sid,output,user,true);
                return output.ToString();
            });
            if(id!=request||books.Session!=active)return;
            if(message.Length==0)notice("还没有可复制的消息。");
            else Text(message,notice);
        }catch(Exception ex){if(id==request)notice(U.Safe(ex.Message));}
    }

    internal static void SaveMarkdown(Window owner,string text){
        var dialog=new SaveFileDialog{FileName="MIU-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".md",
            DefaultExt=".md",Filter="Markdown (*.md)|*.md",AddExtension=true,OverwritePrompt=true};
        if(dialog.ShowDialog(owner)!=true)return;
        try{U.Atomic(dialog.FileName,text);}
        catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or ArgumentException){
            Desk.Confirm(owner,"另存为 Markdown…",ex.Message,canConfirm:false);
        }
    }
}
