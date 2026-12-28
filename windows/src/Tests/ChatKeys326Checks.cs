using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace Miu;

internal static class ChatKeys326Checks
{
    static void Check(bool pass,string why){if(!pass)throw new InvalidOperationException(why);}
    internal static void Logic()
    {
        var g=new ChatKeys326.Gate();ChatKeys326.Result Decide(Key key=Key.Return,ModifierKeys mods=0,bool repeat=false,bool ime=false,bool imm=false,bool ctrl=true)=>g.Decide(key,mods,repeat,ime,imm,ctrl);
        Check(Decide()==ChatKeys326.Result.Send && Decide(mods:ModifierKeys.Shift)==ChatKeys326.Result.Break,"return/shift");
        Check(Decide(mods:ModifierKeys.Control)==ChatKeys326.Result.Send && Decide(mods:ModifierKeys.Control,ctrl:false)==ChatKeys326.Result.Break,"ctrl preference");
        Check(Decide(repeat:true)==ChatKeys326.Result.Consume && Decide(mods:ModifierKeys.Alt)==ChatKeys326.Result.Pass,"repeat/alt");
        foreach(var source in new[]{"wpf","imm","processed","preedit"}){g.Reset();g.Wpf=source=="wpf";g.Native=source=="imm";Check(Decide(ime:source=="processed",imm:source=="preedit")==ChatKeys326.Result.Pass,"IME must own key: "+source);g.Commit(true,true);g.Commit(false,true);Check(Decide()==ChatKeys326.Result.Consume,"same return crossed commit");g.Held=false;Check(Decide()==ChatKeys326.Result.Send,"fresh return swallowed");}
        g.Reset();g.Wpf=true;g.Commit(true,false);Check(Decide()==ChatKeys326.Result.Send,"mouse/space commit swallowed independent return");
    }
    [DllImport("user32")]static extern IntPtr GetForegroundWindow();
    [DllImport("user32")]static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32")]static extern uint SendInput(uint count,Input[] data,int size);
    [StructLayout(LayoutKind.Sequential)]struct Input { public uint type; public Data data; }
    [StructLayout(LayoutKind.Explicit)]struct Data { [FieldOffset(0)]public Keys keys;[FieldOffset(0)]public MousePadding mouse; }
    [StructLayout(LayoutKind.Sequential)]struct Keys{public ushort vk,scan;public uint flags,time;public UIntPtr extra;}
    [StructLayout(LayoutKind.Sequential)]struct MousePadding{public int x,y;public uint data,flags,time;public UIntPtr extra;}
    static void InputKeys(Window win,TextBox editor,params (ushort key,bool up)[] strokes){Check(GetForegroundWindow()==new WindowInteropHelper(win).Handle && editor.IsKeyboardFocused,"QA stopped: test editor lost foreground");var events=strokes.Select(k=>new Input{type=1,data=new Data{keys=new Keys{vk=k.key,flags=(k.up?2u:0u)|(k.key is 0x26 or 0x28 ? 1u : 0u)}}}).ToArray();Check(SendInput((uint)events.Length,events,Marshal.SizeOf<Input>())==events.Length,"SendInput not accepted");}
    static string Text(TextBox box)=>box.Text.ReplaceLineEndings("\n");
    internal static async Task Run(Engine e,string dir,List<string> checks)
    {
        Logic();checks.Add("键盘状态机（模拟）：IME start/update/commit、Win32 预编辑、候选确认尾随 Return、自动重复与新按键");
        var bubble=e.bubble;var peer=UIElementAutomationPeer.CreatePeerForElement(bubble.Primary);Check(peer.GetName()=="发送","send missing UI Automation name");
        if(Environment.GetEnvironmentVariable("MIU_BUBBLE_KEYS_QA")!="1")return;
        // Only this isolated --bubble-qa run may issue keyboard input. Every batch rechecks the target.
        Check(Path.GetFullPath(e.S.Root).StartsWith(Path.GetFullPath(dir).TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase),"isolated store required");
        var editor=bubble.Draft;var trace=new List<string>();bubble.Keys.Trace=trace.Add;
        var lang=InputLanguageManager.Current.CurrentInputLanguage;var ime=InputMethod.Current.ImeState;
        bool observed=false,committed=false,noSend=false,nextSend=false;string[] chineseTrace=Array.Empty<string>();string chinese="",why="";
        async Task Tap(ushort k){InputKeys(bubble,editor,(k,false),(k,true));await Task.Delay(100);}
        async Task Chord(ushort mod,ushort key){InputKeys(bubble,editor,(mod,false),(key,false),(key,true),(mod,true));await Task.Delay(100);}
        try{
            bubble.ShowNear();var h=new WindowInteropHelper(bubble).Handle;SetForegroundWindow(h);editor.Focus();await Task.Delay(220);
            File.WriteAllText(Path.Combine(dir,"keyboard-window.txt"),$"{Environment.ProcessId} {h}");
            for(int i=0;i<200&&(GetForegroundWindow()!=h||!editor.IsKeyboardFocused);i++)await Task.Delay(100);
            InputMethod.Current.ImeState=InputMethodState.Off;editor.Text="第一行";editor.CaretIndex=editor.Text.Length;await Chord(0x10,13);Check(Text(editor)=="第一行\n","Shift+Return didn't insert line break: "+Text(editor));
            var old=e.S.S[ChatKeys326.Setting]?.DeepClone();try{e.S.S[ChatKeys326.Setting]=false;await Chord(0x11,13);Check(Text(editor)=="第一行\n\n","Ctrl disabled");e.S.S[ChatKeys326.Setting]=true;editor.Text="/help";await Chord(0x11,13);Check(bubble.ReplyText.Contains("/settings"),"Ctrl enabled");}finally{if(old==null)e.S.S.Remove(ChatKeys326.Setting);else e.S.S[ChatKeys326.Setting]=old;}
            async Task History(ushort key){InputKeys(bubble,editor,(0x11,false),(0x10,false),(key,false),(key,true),(0x10,true),(0x11,true));await Task.Delay(120);}
            e.Books.Add("user","历史测试");editor.Text="未发送草稿";await History(0x26);Check(editor.Text=="历史测试","history recall: "+editor.Text+"; "+string.Join("/",ChatKeys326.Recent(e))+"; "+string.Join(",",trace));await History(0x28);Check(editor.Text=="未发送草稿","history draft restore");
            bubble.SetReply("等待命令",true);editor.Text="/help";await Tap(13);Check(bubble.ReplyText.Contains("/settings"),"physical path Return");checks.Add("实际气泡 HWND 的 SendInput：Enter、Shift+Enter、Ctrl+Enter 两种配置、历史前后和还原草稿（系统注入键盘）");
            try{
                InputLanguageManager.Current.CurrentInputLanguage=CultureInfo.GetCultureInfo("zh-CN");InputMethod.Current.ImeState=InputMethodState.On;InputMethod.Current.ImeConversionMode=ImeConversionModeValues.Native;editor.Clear();trace.Clear();await Task.Delay(220);
                foreach(char c in "NIHAO")await Tap((ushort)c);await Task.Delay(220);observed=bubble.Keys.IsComposing && (trace.Contains("imm:start")||trace.Any(x=>x.StartsWith("key:ImeProcessed/"))||trace.Contains("wpf:update"));
                if(observed){await Tap(0x20);chinese=editor.Text;chineseTrace=trace.ToArray();committed=chinese.Any(c=>c>=0x3400&&c<=0x9fff) && trace.Any(x=>x=="wpf:commit"||x=="imm:result"||x=="imm:end");}
                editor.Clear();trace.Clear();foreach(char c in "MIU")await Tap((ushort)c);bool second=bubble.Keys.IsComposing && (trace.Contains("imm:start")||trace.Any(x=>x.StartsWith("key:ImeProcessed/"))||trace.Contains("wpf:update"));if(second){await Tap(13);noSend=!trace.Contains("send")&&!bubble.Keys.IsComposing; // no network: only a local command may be sent by the following Return
                    if(noSend){editor.Text="/help";await Tap(13);nextSend=trace.Count(x=>x=="send")==1;}}
                if(!committed||!noSend||!nextSend)why="未完整采集到真实中文上屏、候选 Return 和下一次独立发送的事件链";
            }catch(Exception ex){why=ex.Message;}
            checks.Add(committed&&noSend&&nextSend?"本机真实中文 IME 组词与上屏、候选 Enter 不发送、下一次 Enter 发送（SendInput 驱动，非人工物理按键）":"中文 IME：证据不完整，见 ime-evidence.json");
        }finally{bubble.Keys.Trace=null;if(GetForegroundWindow()==new WindowInteropHelper(bubble).Handle&&editor.IsKeyboardFocused){if(bubble.Keys.IsComposing)await Tap(0x1B);InputLanguageManager.Current.CurrentInputLanguage=lang;if(ime!=InputMethodState.DoNotCare)InputMethod.Current.ImeState=ime;}editor.Clear();File.WriteAllText(Path.Combine(dir,"ime-evidence.json"),JsonSerializer.Serialize(new{driver="Win32 SendInput, actual WPF editor; not a hardware keyboard",observed,committed,noSend,nextSend,chinese,why,chineseTrace,trace},U.Opt));}
    }
}
