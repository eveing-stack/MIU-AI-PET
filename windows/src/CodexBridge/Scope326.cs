using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

namespace Miu;
// The work tree is disposable task data. Metadata and the private Codex home are siblings,
// never included in the model's workspace roots. Never follow a reparse point on import/preview.
internal static class BridgePaths326
{
    internal static readonly StringComparison Win = StringComparison.OrdinalIgnoreCase;
    internal static bool Same(string a, string b) => a != null && b != null && string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(a)), Path.TrimEndingDirectorySeparator(Path.GetFullPath(b)), Win);
    internal static bool Within(string root, string file) => Path.GetFullPath(file).StartsWith(Path.TrimEndingDirectorySeparator(Path.GetFullPath(root)) + Path.DirectorySeparatorChar, Win);
    internal static string Local(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path) || path.StartsWith(@"\\") || path.Skip(2).Contains(':'))
            throw new IOException("需要本地磁盘上的绝对路径。");
        var p = Path.GetFullPath(path);
        if (p.StartsWith(@"\\") || p.Skip(2).Contains(':'))
            throw new IOException("不访问设备路径、网络路径或备用数据流。");
        if (new DriveInfo(Path.GetPathRoot(p)).DriveType == DriveType.Network)
            throw new IOException("不读取网络磁盘。");
        for (string check = p; check != null; check = Path.GetDirectoryName(check))
        {
            try
            {
                if ((File.GetAttributes(check) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("不访问链接或重解析点：" + check);
            }
            catch (FileNotFoundException)
            {
            }
            catch (DirectoryNotFoundException)
            {
            }
        }

        return p;
    }

    static bool PrivateName(string name) => name.Equals("auth.json", Win) || name.Equals(".env", Win) || name.StartsWith(".env.", Win) || name.EndsWith(".pem", Win) || name.EndsWith(".key", Win) || name.EndsWith(".pfx", Win) || name.Equals("credentials.json", Win) || name.StartsWith("id_rsa", Win) || name.StartsWith("id_ed25519", Win);
    [StructLayout(LayoutKind.Sequential)]
    struct FileInfoNative
    {
        public uint attributes;
        public System.Runtime.InteropServices.ComTypes.FILETIME created, accessed, written;
        public uint volume, sizeHigh, sizeLow, links, indexHigh, indexLow;
    }

    [DllImport("kernel32", SetLastError = true)]
    static extern bool GetFileInformationByHandle(SafeFileHandle h, out FileInfoNative info);
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern uint GetFinalPathNameByHandle(SafeFileHandle h, System.Text.StringBuilder text, uint size, uint flags);
    internal static FileStream OpenVerified(string path, long max)
    {
        path = Local(path);
        if (PrivateName(Path.GetFileName(path)))
            throw new IOException("不接收凭据文件。");
        var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        try
        {
            var s = new System.Text.StringBuilder(32768);
            var n = GetFinalPathNameByHandle(f.SafeFileHandle, s, (uint)s.Capacity, 0);
            if (n == 0 || n >= s.Capacity || !string.Equals(s.ToString(), @"\\?\" + path, Win) || !GetFileInformationByHandle(f.SafeFileHandle, out var info) || info.links != 1 || f.Length > max)
                throw new IOException("文件已变更、有其他链接或超过大小限制。");
            return f;
        }
        catch
        {
            f.Dispose();
            throw;
        }
    }

    internal static bool IsImage(string p) => new[]
    {
        ".png",
        ".jpg",
        ".jpeg",
        ".bmp",
        ".gif",
        ".tif",
        ".tiff"
    }.Contains(Path.GetExtension(p), StringComparer.OrdinalIgnoreCase);
    internal static string FileIn(string root, string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return null;
        try
        {
            var full = Path.GetFullPath(path, root);
            if (!Within(root, full) || PrivateName(Path.GetFileName(full)) || !File.Exists(Local(full)))
                return null;
            using var f = OpenVerified(full, long.MaxValue);
            return full;
        }
        catch
        {
            return null;
        }
    }

    internal static async Task<string[]> Stage(string dest, IReadOnlyList<string> picks, CancellationToken ct, IReadOnlyList<bool> folders = null)
    {
        if (picks.Count > 100)
            throw new IOException("一次最多选择 100 项。");
        long bytes = 0;
        int count = 0;
        Directory.CreateDirectory(dest);
        async Task Copy(string source, string target, int depth)
        {
            ct.ThrowIfCancellationRequested();
            source = Local(source);
            if (depth > 16)
                throw new IOException("项目层级超过 16 层。");
            var name = Path.GetFileName(source);
            if (PrivateName(name))
                throw new IOException("不导入凭据文件。");
            if (Directory.Exists(source))
            {
                if (name == "" || Same(Path.GetPathRoot(source), source) || Within(source, dest) || name.StartsWith('.'))
                    throw new IOException("请选择具体的项目文件夹。");
                Directory.CreateDirectory(target);
                foreach (var child in Directory.EnumerateFileSystemEntries(source))
                {
                    var leaf = Path.GetFileName(child);
                    if (leaf.StartsWith('.') || PrivateName(leaf) || new[]
                    {
                        "node_modules",
                        "bin",
                        "obj",
                        "__pycache__"
                    }.Contains(leaf, StringComparer.OrdinalIgnoreCase))
                        continue;
                    if ((File.GetAttributes(child) & (FileAttributes.ReparsePoint | FileAttributes.Hidden | FileAttributes.System)) != 0)
                        continue;
                    await Copy(child, Path.Combine(target, leaf), depth + 1);
                }
            }
            else
            {
                if (++count > 1500)
                    throw new IOException("素材超过 1500 个文件，请缩小选择。");
                using var input = OpenVerified(source, 128L << 20);
                bytes += input.Length;
                if (bytes > (256L << 20))
                    throw new IOException("素材合计超过 256 MB。");
                using var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                await input.CopyToAsync(output, ct);
            }
        }

        var ordered = new List<string>(picks.Count);
        for (int i = 0; i < picks.Count; i++)
        {
            string path = Path.TrimEndingDirectorySeparator(Local(picks[i]));
            string name = Path.GetFileName(path);
            if (name.Length == 0 || name is "." or "..") throw new IOException("请选择具体的项目文件或文件夹。");
            if (folders != null && Directory.Exists(path) != folders[i]) throw new IOException($"附件 {i+1} 的类型与审核列表不符，请重新选择。");
            string slot = (i+1).ToString("D3", System.Globalization.CultureInfo.InvariantCulture);
            Directory.CreateDirectory(Path.Combine(dest, slot));
            string relative = Path.Combine(slot, name);
            await Copy(path, Path.Combine(dest, relative), 0);
            ordered.Add(relative);
        }
        return ordered.ToArray();
    }
}

internal static class BridgeLaunch326
{
    internal const string Profile = "miu-selected-326";
    internal static string Exe()
    {
        string home = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string arch = RuntimeInformation.OSArchitecture == Architecture.Arm64 ? "arm64" : "x64";
        string triple = arch == "arm64" ? "aarch64" : "x86_64";
        string npm = Path.Combine(home, "npm/node_modules/@openai/codex/node_modules/@openai", "codex-win32-" + arch, "vendor", triple + "-pc-windows-msvc");
        foreach (var path in new[]
        {
            Path.Combine(npm, "bin/codex.exe"),
            Path.Combine(npm, "codex/codex.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".codex/bin/codex.exe")
        }.Concat((Environment.GetEnvironmentVariable("PATH") ?? "").Split(';').Where(p => Path.IsPathFullyQualified(p) && !p.StartsWith(@"\\")).Select(p => Path.Combine(p, "codex.exe"))))
            if (File.Exists(path))
                return Path.GetFullPath(path);
        throw new FileNotFoundException("未找到官方 codex.exe。请安装 Codex CLI 后重试。");
    }

    internal static ProcessStartInfo Info(string cwd, string home, string mode)
    {
        Directory.CreateDirectory(BridgePaths326.Local(home));
        var p = new ProcessStartInfo(Exe())
        {
            WorkingDirectory = BridgePaths326.Local(cwd),
            UseShellExecute = false,
            CreateNoWindow = mode == "server"
        };
        p.Environment.Clear();
        foreach (var k in new[]
        {
            "SystemRoot",
            "WINDIR",
            "ComSpec",
            "PATH",
            "PATHEXT",
            "SystemDrive",
            "ProgramFiles",
            "ProgramFiles(x86)",
            "ProgramData",
            "USERPROFILE",
            "HOMEDRIVE",
            "HOMEPATH",
            "APPDATA",
            "LOCALAPPDATA",
            "USERNAME",
            "USERDOMAIN",
            "TEMP",
            "TMP",
            "PROCESSOR_ARCHITECTURE",
            "NUMBER_OF_PROCESSORS",
            "TERM",
            "LANG"
        }

        )
        {
            string v = Environment.GetEnvironmentVariable(k);
            if (v != null)
                p.Environment[k] = v;
        }

        p.Environment["CODEX_HOME"] = home;
        if (mode == "login")
        {
            p.ArgumentList.Add("login");
            return p;
        }

        if (mode == "server")
        {
            p.ArgumentList.Add("app-server");
            p.ArgumentList.Add("--stdio");
            p.RedirectStandardInput = p.RedirectStandardOutput = p.RedirectStandardError = true;
            p.StandardInputEncoding = new System.Text.UTF8Encoding(false);
            p.StandardOutputEncoding = System.Text.Encoding.UTF8;
        }

        void Config(string v)
        {
            p.ArgumentList.Add("-c");
            p.ArgumentList.Add(v);
        }

        Config("default_permissions=\"" + Profile + "\"");
        Config("permissions." + Profile + ".filesystem={ \":minimal\"=\"read\", \":workspace_roots\"={\".\"=\"read\",\"results\"=\"write\"} }");
        Config("permissions." + Profile + ".network.enabled=false");
        Config("approval_policy=\"on-request\"");
        Config("approvals_reviewer=\"user\"");
        Config("web_search=\"disabled\"");
        Config("shell_environment_policy.inherit=\"none\"");
        Config("mcp_servers={}");
        foreach (var flag in new[]
        {
            "shell_tool",
            "unified_exec",
            "hooks",
            "apps",
            "plugins",
            "computer_use",
            "browser_use",
            "in_app_browser",
            "code_mode",
            "code_mode_host",
            "multi_agent",
            "multi_agent_v2",
            "skill_mcp_dependency_install",
            "memories"
        }

        )
        {
            p.ArgumentList.Add("--disable");
            p.ArgumentList.Add(flag);
        }

        return p;
    }
}

internal static class BridgeJson326
{
    internal static string S(this JsonNode n, string key) => n?[key]?.ToString() ?? "";
    internal static IEnumerable<JsonNode> Rows(this JsonNode n, string key) => n?[key] is JsonArray a ? a.Where(x => x != null) : Enumerable.Empty<JsonNode>();
    internal static string Clip(string s, int n = 32000) => s.Length <= n ? s : s[..n] + "\n…（已截断）";
}
