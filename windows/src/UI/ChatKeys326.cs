using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;

namespace Miu;

// One binding per editor. Only the focused editor observes messages for its own HWND.
// An IME-owned key must reach the input service; only a trailing *ordinary* Return is eaten.
internal sealed class ChatKeys326
{
    internal const string Setting = "ctrlEnter";
    internal const string Hint = "Enter 提交 · Shift+Enter 换行";
    internal static bool CtrlSends(Store s) => !bool.TryParse(s.Get(Setting), out bool on) || on;
    internal enum Result { Pass, Consume, Send, Break, Older, Newer, Stop }
    internal sealed class Gate
    {
        internal bool Wpf, Native, Held;
        internal bool Active => Wpf || Native;
        internal void Commit(bool wpf, bool returnDown) { if (wpf) Wpf = false; else Native = false; Held |= returnDown; }
        internal void Reset() => Wpf = Native = Held = false;
        internal Result Decide(Key key, ModifierKeys mods, bool repeat, bool imeKey, bool imm, bool ctrlSends)
        {
            if (imeKey || Active || imm) { if (key == Key.Return) Held = true; return Result.Pass; }
            if (key == Key.Return && (Held || repeat)) return Result.Consume;
            if (key == Key.Return && mods == ModifierKeys.None) return Result.Send;
            if (key == Key.Return && mods == ModifierKeys.Control) return ctrlSends ? Result.Send : Result.Break;
            if (key == Key.Return && mods == ModifierKeys.Shift) return Result.Break;
            if (mods == (ModifierKeys.Control|ModifierKeys.Shift) && key is Key.Up or Key.Down) return key == Key.Up ? Result.Older : Result.Newer;
            if (mods == ModifierKeys.Control && key == Key.OemPeriod) return Result.Stop;
            return Result.Pass;
        }
    }
    [DllImport("user32")] static extern short GetKeyState(int key);
    [DllImport("imm32")] static extern IntPtr ImmGetContext(IntPtr hwnd);
    [DllImport("imm32")] static extern bool ImmReleaseContext(IntPtr hwnd, IntPtr context);
    [DllImport("imm32", CharSet=CharSet.Unicode)] static extern int ImmGetCompositionStringW(IntPtr context, int index, IntPtr buffer, int length);
    readonly TextBox box;
    readonly Action submit, stop;
    readonly Func<bool> ctrl;
    readonly Func<string[]> history;
    string[] trail; int index; string scratch; bool recalling;
    HwndSource source;
    readonly Gate gate = new();
    internal bool IsComposing => gate.Active;
    internal bool OwnsEscape => gate.Active || HasPreedit();
    internal Action<string> Trace; // QA opt-in on this editor only; never logs typed text.
    internal static ChatKeys326 Bind(TextBox box, Store settings, Action submit, Func<string[]> history=null, Action stop=null)
        => new(box, () => CtrlSends(settings), submit, history, stop);
    internal ChatKeys326(TextBox editor, Func<bool> ctrlSends, Action action, Func<string[]> previous=null, Action cancel=null)
    {
        box=editor; ctrl=ctrlSends; submit=action; history=previous; stop=cancel;
        box.AcceptsReturn=true; box.ToolTip=Words.English ? "Enter to send · Shift+Enter for a new line" + (history==null ? "" : " · Ctrl+Shift+↑/↓ for draft history") + (stop==null ? "" : " · Ctrl+. to stop") : Hint + (history==null ? "" : "；Ctrl+Shift+↑/↓ 翻草稿历史") + (stop==null ? "" : "；Ctrl+. 停止");
        box.Loaded+=(_,_)=>Hook(); box.Unloaded+=(_,_)=>Unhook(); if(box.IsLoaded)Hook();
        box.LostKeyboardFocus+=(_,_)=>{gate.Reset(); trail=null;};
        box.TextChanged+=(_,_)=>{if(!recalling)trail=null;};
        box.AddHandler(TextCompositionManager.PreviewTextInputStartEvent,new TextCompositionEventHandler((_,a)=>{gate.Wpf=true;Trace?.Invoke("wpf:start");}),true);
        box.AddHandler(TextCompositionManager.PreviewTextInputUpdateEvent,new TextCompositionEventHandler((_,a)=>{gate.Wpf=true;Trace?.Invoke("wpf:update");}),true);
        box.AddHandler(TextCompositionManager.PreviewTextInputEvent,new TextCompositionEventHandler((_,a)=>{if(gate.Wpf){gate.Commit(true,Down());Trace?.Invoke("wpf:commit");}}),true);
        box.PreviewKeyDown+=KeyDown; box.AddHandler(Keyboard.PreviewKeyUpEvent,new KeyEventHandler((_,a)=>{if(Real(a)==Key.Return)gate.Held=false;}),true);
    }
    static bool Down() => GetKeyState(13)<0;
    static Key Real(KeyEventArgs a) => a.Key switch { Key.ImeProcessed=>a.ImeProcessedKey, Key.System=>a.SystemKey, Key.DeadCharProcessed=>a.DeadCharProcessedKey, _=>a.Key };
    void Hook(){var next=PresentationSource.FromVisual(box) as HwndSource;if(next==source)return;Unhook();source=next;source?.AddHook(OnMessage);}
    void Unhook(){if(source!=null&&!source.IsDisposed)source.RemoveHook(OnMessage);source=null;gate.Reset();}
    IntPtr OnMessage(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp,ref bool handled)
    {
        if(!box.IsKeyboardFocused || !box.IsVisible)return IntPtr.Zero;
        switch(msg){
            case 0x10D: gate.Native=true;Trace?.Invoke("imm:start");break;
            case 0x10F: if((lp.ToInt64()&8)!=0)gate.Native=true;if((lp.ToInt64()&0x800)!=0){gate.Commit(false,Down());Trace?.Invoke("imm:result");}break;
            case 0x10E: gate.Commit(false,Down());Trace?.Invoke("imm:end");break;
            case 0x101: case 0x105: if(wp.ToInt64()==13 || (wp.ToInt64()==229 && !Down()))gate.Held=false;break;
        }
        return IntPtr.Zero;
    }
    bool HasPreedit(){var h=source?.Handle??IntPtr.Zero;if(h==IntPtr.Zero)return false;var ctx=ImmGetContext(h);if(ctx==IntPtr.Zero)return false;try{return ImmGetCompositionStringW(ctx,8,IntPtr.Zero,0)>0;}finally{ImmReleaseContext(h,ctx);}}
    void KeyDown(object sender,KeyEventArgs a)
    {
        var key=Real(a); Trace?.Invoke($"key:{a.Key}/{key}/{Keyboard.Modifiers}/{gate.Active}/{gate.Held}"); if(key is not (Key.Return or Key.Up or Key.Down or Key.OemPeriod))return;
        var result=gate.Decide(key,Keyboard.Modifiers,a.IsRepeat,a.Key is Key.ImeProcessed or Key.DeadCharProcessed,HasPreedit(),ctrl());
        if(result==Result.Pass || (result==Result.Stop && stop==null) || ((result==Result.Older||result==Result.Newer)&&history==null))return;
        a.Handled=true;
        switch(result){case Result.Send:Trace?.Invoke("send");submit();break;
            case Result.Break: if(!box.IsReadOnly){int i=box.SelectionStart;box.SelectedText=Environment.NewLine;box.Select(Math.Min(i+Environment.NewLine.Length,box.Text.Length),0);}break;
            case Result.Older: case Result.Newer: Recall(result==Result.Older);break;
            case Result.Stop: if(!a.IsRepeat)stop();break;}
    }
    void Recall(bool older){if(trail==null){trail=history();index=-1;scratch=box.Text;}int next=Math.Clamp(index+(older?1:-1),-1,trail.Length-1);if(next==index)return;index=next;recalling=true;try{box.Text=index<0?scratch:trail[index];box.CaretIndex=box.Text.Length;}finally{recalling=false;}}
    internal static string[] Recent(Engine e) => e.Books.Read("select body from msgs where sid="+Db.Q(e.Books.Session)+" and role='user' order by id desc limit 32").Select(r=>r[0]).ToArray();
}

// Small adapters reuse the actual Desk composers, including their previews and permission prompts.
sealed partial class Desk
{
    string checkedSession326; bool hasPending326; bool watching326;
    long lastSelectionRevision326=-1;internal bool HasShared326(string sid) {
        if(sid==null || e.Attachments==null)return false;
        if(!watching326){watching326=true;e.Attachments.Changed+=()=>{checkedSession326=null;if(MountedChat)UpdateSendAvailability();e.bubble?.Sync();};}
        long rev=System.Threading.Interlocked.Read(ref e.Attachments.SelectionRevision);if(checkedSession326!=sid||lastSelectionRevision326!=rev){lastSelectionRevision326=rev;hasPending326=e.Attachments.Pending(sid).Any();checkedSession326=sid;}return hasPending326;
    }
    sealed record SharedSubmission(string Session,string Text,Action Accepted);
    SharedSubmission sharedSubmit326;
    internal async System.Threading.Tasks.Task<bool> SendShared326(string sid,string text,Action accepted)
    {
        if(sharedSubmit326!=null || sid!=e.Books.Session)return true;
        var call=sharedSubmit326=new(sid,text,accepted);
        try{return await SharedAttachments326.TrySendAsync(e,text);}finally{if(ReferenceEquals(sharedSubmit326,call))sharedSubmit326=null;}
    }
    public void AcceptShared326(string session,string text){var r=sharedSubmit326;if(r==null||r.Session!=session||r.Text!=text)return;sharedSubmit326=null;r.Accepted();}
    [DllImport("user32")]static extern bool IsClipboardFormatAvailable(uint format);
    // A WPF TextBox can reject an image-only clipboard before raising DataObject.Pasting.
    // Offer those formats to the same facade on Ctrl+V/Shift+Insert and on the Paste command.
    internal void BindShared326(TextBox box,UIElement zone,Panel strip){
        SharedAttachments326.Bind(e,box,zone,strip);
        bool MediaAvailable()=>IsClipboardFormatAvailable(15)||IsClipboardFormatAvailable(8)||IsClipboardFormatAvailable(17)||IsClipboardFormatAvailable(2)||ClipboardPicture.PngIds.Any(IsClipboardFormatAvailable);
        bool PasteMedia(){if(!MediaAvailable())return false;try{var data=Clipboard.GetDataObject();if(data==null)return false;string format=ClipboardPicture.Format(data);if(format==null)return false;box.RaiseEvent(new DataObjectPastingEventArgs(data,false,format));return true;}catch(COMException){e.Event("剪贴板正被占用，请稍后粘贴。");return true;}}
        box.PreviewKeyDown+=(_,a)=>{if((a.Key==Key.V&&Keyboard.Modifiers==ModifierKeys.Control||a.Key==Key.Insert&&Keyboard.Modifiers==ModifierKeys.Shift)&&PasteMedia())a.Handled=true;};
        CommandManager.AddPreviewCanExecuteHandler(box,(_,a)=>{if(a.Command==ApplicationCommands.Paste&&MediaAvailable()){a.CanExecute=true;a.Handled=true;}});
        CommandManager.AddPreviewExecutedHandler(box,(_,a)=>{if(a.Command==ApplicationCommands.Paste&&PasteMedia())a.Handled=true;});
    }
    static void FocusWhenReady326(TextBox box){if(box.IsLoaded){box.Focus();return;}RoutedEventHandler loaded=null;loaded=(_,_)=>{box.Loaded-=loaded;box.Focus();};box.Loaded+=loaded;}
    internal void FromBubble326(string text,string target)
    {
        if(target=="Codex") { e.Open(target);if(taskEditor326!=null){if(text.Length>0)taskEditor326.AppendText((taskEditor326.Text.Length>0?"\n":"")+text);taskEditor326.CaretIndex=taskEditor326.Text.Length;FocusWhenReady326(taskEditor326);}return; }
        e.Open("聊天"); if(text.Length>0)ComposeV4(text);FocusWhenReady326(conversationEditor);
        if(target=="历史"){showingHistory=true;ArrangeChat();conversationQuery.Focus();}
    }
    internal void HomeSubmit326(){
        string text=homeDraft.Text;
        bool empty=string.IsNullOrWhiteSpace(text);
        if(empty&&!HasShared326(e.Books.Session)){e.Open("聊天");return;}
        e.Mode="Chat";
        var draft=DraftFor(e.Books.Session);
        bool existing=draft.File!=null||!string.IsNullOrWhiteSpace(draft.Text);
        if(empty)Select("聊天");else ComposeV4(text);
        if(!MountedChat)return;
        homeDraft.Clear();
        // A draft left on the chat page may contain text the home editor never showed.
        if(!existing&&CanPreviewDraft())Run(()=>SubmitChat(false));
    }
    TextBox taskEditor326; string taskDraft326="";
    void BindTask326(TextBox editor,Button button){taskEditor326=editor;editor.Text=taskDraft326;editor.TextChanged+=(_,_)=>taskDraft326=editor.Text;ChatKeys326.Bind(editor,s,()=>{if(button.IsEnabled&&!string.IsNullOrWhiteSpace(editor.Text))button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));},stop:()=>{if(e.Agent is {HasExited:false})e.Dispatch("stop");});}
}

