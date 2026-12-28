using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace Miu;
// A WPF parent usually has no console. Create a visible native console for the user's TUI,
// with an explicit executable and a quoted argv (never cmd /c or PowerShell).
internal static class BridgeConsole326
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Startup
    {
        public int cb;
        public string reserved, desktop, title;
        public uint x, y, cx, cy, charsX, charsY, fill, flags;
        public ushort show, cb2;
        public IntPtr reserved2, input, output, error;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct Proc
    {
        public IntPtr process, thread;
        public uint pid, tid;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool CreateProcessW(string exe, StringBuilder cmd, IntPtr ps, IntPtr ts, bool inherit, uint flags, IntPtr env, string cwd, ref Startup startup, out Proc pi);
    [DllImport("kernel32.dll")]
    static extern bool CloseHandle(IntPtr h);
    internal static string Quote(string arg)
    {
        var b = new StringBuilder("\"");
        int n = 0;
        foreach (char c in arg)
        {
            if (c == '\\')
            {
                n++;
                continue;
            }

            if (c == '"')
                b.Append('\\', 2 * n + 1).Append(c);
            else
                b.Append('\\', n).Append(c);
            n = 0;
        }

        return b.Append('\\', 2 * n).Append('"').ToString();
    }

    internal static void Start(ProcessStartInfo info)
    {
        var cmd = new StringBuilder(string.Join(" ", new[] { info.FileName }.Concat(info.ArgumentList).Select(Quote)));
        var environment = string.Join('\0', info.Environment.OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase).Select(x => x.Key + "=" + x.Value)) + "\0\0";
        var env = Marshal.StringToHGlobalUni(environment);
        try
        {
            var start = new Startup
            {
                cb = Marshal.SizeOf<Startup>(),
                title = "MIU · 独立 Codex"
            };
            if (!CreateProcessW(info.FileName, cmd, IntPtr.Zero, IntPtr.Zero, false, 0x410, env, info.WorkingDirectory, ref start, out var proc))
                throw new Win32Exception();
            CloseHandle(proc.thread);
            CloseHandle(proc.process);
        }
        finally
        {
            Marshal.FreeHGlobal(env);
        }
    }
}
