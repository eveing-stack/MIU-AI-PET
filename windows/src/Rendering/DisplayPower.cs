using System;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace Miu;

// Window notifications only. Never change the current power plan or the system timer.
internal sealed class DisplayPower:IDisposable
{
    [DllImport("user32.dll")] static extern IntPtr RegisterPowerSettingNotification(IntPtr recipient,ref Guid setting,uint flags);
    [DllImport("user32.dll")] static extern bool UnregisterPowerSettingNotification(IntPtr handle);
    internal static volatile bool Locked;
    static volatile bool off;
    internal static bool Paused=>Locked||off;
    readonly HwndSource source;
    readonly IntPtr registration;
    static readonly Guid console=new("6fe69556-704a-47a0-8f24-c28d936fda47");
    internal DisplayPower(IntPtr window){
        source=HwndSource.FromHwnd(window);
        source?.AddHook(Notice);
        var setting=console;
        registration=RegisterPowerSettingNotification(window,ref setting,0);
    }
    IntPtr Notice(IntPtr hwnd,int message,IntPtr arg,IntPtr data,ref bool handled){
        if(message==0x218&&arg.ToInt64()==0x8013&&data!=IntPtr.Zero&&
           Marshal.PtrToStructure<Guid>(data)==console&&Marshal.ReadInt32(data,16)==4)
            off=Marshal.ReadInt32(data,20)==0;
        return IntPtr.Zero;
    }
    public void Dispose(){
        if(source!=null&&!source.IsDisposed)source.RemoveHook(Notice);
        if(registration!=IntPtr.Zero)UnregisterPowerSettingNotification(registration);
    }
}
