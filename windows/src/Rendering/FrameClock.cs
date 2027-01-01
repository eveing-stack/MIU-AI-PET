using System;
using System.Threading;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using Microsoft.Win32.SafeHandles;

namespace Miu;

// DirectComposition presents independently of WPF. Keep at most one UI-thread tick queued.
sealed class FrameClock : WaitHandle
{
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
    static extern SafeWaitHandle CreateWaitableTimerExW(IntPtr attributes,string name,uint flags,uint access);
    [DllImport("kernel32.dll")]
    static extern bool SetWaitableTimer(SafeWaitHandle h,ref long due,int period,IntPtr callback,IntPtr context,bool resume);
    readonly RegisteredWaitHandle registration;
    readonly Dispatcher dispatcher;
    readonly Action step,advance;
    readonly DispatcherPriority priority;
    volatile bool ended;
    int queued;
    internal FrameClock(Dispatcher target,Action callback,DispatcherPriority priority=DispatcherPriority.Background){
        dispatcher=target;step=callback;advance=Advance;this.priority=priority;
        SafeWaitHandle=CreateWaitableTimerExW(IntPtr.Zero,null,2,0x100002);
        // Visible steps are at most 100 ms apart (200 ms while display output is paused).
        // A lost one-shot signal must never leave a visible pet frozen until the next user input.
        if(!SafeWaitHandle.IsInvalid)registration=ThreadPool.RegisterWaitForSingleObject(this,Signal,null,250,false);
    }
    void Signal(object state,bool timedOut){
        if(ended||dispatcher.HasShutdownStarted||Interlocked.Exchange(ref queued,1)!=0)return;
        // A slow outfit must not queue the next frame ahead of pending keyboard and mouse input.
        dispatcher.BeginInvoke(priority,advance);
    }
    void Advance(){
        Interlocked.Exchange(ref queued,0);
        if(!ended)step();
    }
    internal bool Schedule(double seconds){
        if(registration==null||ended)return false;
        long due=-(long)Math.Max(5000,seconds*10000000);
        return SetWaitableTimer(SafeWaitHandle,ref due,0,IntPtr.Zero,IntPtr.Zero,false);
    }
    protected override void Dispose(bool disposing){
        ended=true;
        if(disposing)registration?.Unregister(null);
        base.Dispose(disposing);
    }
}
