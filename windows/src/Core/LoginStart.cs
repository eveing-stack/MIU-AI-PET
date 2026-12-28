using System;
using System.IO;
using Microsoft.Win32;

namespace Miu;

internal static class LoginStart {
    const string Run=@"Software\Microsoft\Windows\CurrentVersion\Run";
    const string Approval=@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    const string Name="EVEING.MIU.AIPet";
    internal static string Command(string exe) => "\""+exe+"\" --login";
    internal static bool Matches(string value,string exe) =>
        string.Equals(value?.Trim(),Command(exe),StringComparison.OrdinalIgnoreCase) ||
        string.Equals(value?.Trim(),"\""+exe+"\"",StringComparison.OrdinalIgnoreCase);
    internal static bool Enabled(){
        using var k=Registry.CurrentUser.OpenSubKey(Run);
        return Matches(k?.GetValue(Name) as string,Environment.ProcessPath);
    }
    internal static bool Blocked(){
        using var k=Registry.CurrentUser.OpenSubKey(Approval);
        return k?.GetValue(Name) is byte[] data && data.Length>0 && data[0] is 3 or 7;
    }
    internal static void Set(bool on){
        string exe=Environment.ProcessPath;
        if(on&&(!File.Exists(exe)||Command(exe).Length>260))throw new IOException("程序路径不可用于 Windows 登录启动。");
        using var k=Registry.CurrentUser.CreateSubKey(Run);
        if(on)k.SetValue(Name,Command(exe),RegistryValueKind.String);
        else if(Enabled())k.DeleteValue(Name,false);
        if(Enabled()!=on)throw new IOException("Windows 未保存启动项。");
    }
}

// Written only by a new installation. A background login never consumes the first visit.
internal static class WelcomeStart {
    const string Entry=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\EVEING.MIU.AIPet";
    internal static bool Pending{get;private set;}
    internal static bool Matches(string location,string exe,object pending)=>
        pending is 1&&!string.IsNullOrWhiteSpace(location)&&string.Equals(Path.Combine(location,"app","MIU-AI-PET.exe"),exe,StringComparison.OrdinalIgnoreCase);
    static bool Read(bool consume){
        try{
            using var key=Registry.CurrentUser.OpenSubKey(Entry,consume);
            if(key==null||!Matches(key.GetValue("InstallLocation") as string,Environment.ProcessPath,key.GetValue("WelcomePending")))return false;
            if(consume)key.DeleteValue("WelcomePending");
            return true;
        }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or ArgumentException){return false;}
    }
    internal static void Initialize(bool installed)=>Pending=installed&&Read(false);
    internal static bool Claim(){
        if(!Pending)return false;
        Pending=false;
        return Read(true);
    }
}
