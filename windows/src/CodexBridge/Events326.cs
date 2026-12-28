using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;

namespace Miu;
public sealed record BridgeSkill326(string Name, string Path, string Description, string Scope)
{
    public override string ToString() => Name + " · " + Scope;
}

public sealed record BridgeEntry326(string TurnId, string ItemId, string Kind, string Text, string Status, string[] Files);
public sealed record BridgeTask326(string Key, string ThreadId, string Title, string Workspace, string Results, string State, string ActiveTurn, BridgeEntry326[] Entries)
{
    public override string ToString() => Title + "  ·  " + State;
}

public sealed record BridgeApproval326(string RequestId, string Key, string ThreadId, string TurnId, string ItemId, string Kind, string Details, bool CanAccept);
internal sealed class BridgeTaskState326
{
    internal string Home, Key, Id, Title, Work, State = "未连接", Active = "";
    internal string[] InputOrder; // relative paths only, null for tasks created before ordered snapshots
    internal bool Loaded;
    internal readonly System.Threading.SemaphoreSlim Operation = new(1);
    internal readonly Dictionary<(string, string), BridgeEntry326> Items = new();
    internal readonly HashSet<string> Ended = new();
    internal string Results => Path.Combine(Work, "results");

    internal BridgeTask326 Snapshot(bool entries = true) => new(Key, Id, Title, Work, Results, State, Active, entries ? Items.Values.ToArray() : Array.Empty<BridgeEntry326>());
    internal void Put(string turn, string item, string kind, string text, string status, string[] files = null)
    {
        if (turn == "" || item == "")
            return;
        Items[(turn, item)] = new(turn, item, kind, BridgeJson326.Clip(text), status, files ?? Array.Empty<string>());
        if (Items.Count > 2000)
            Items.Remove(Items.Keys.First());
    }

    internal void Begin(string turn)
    {
        if (turn == "" || Ended.Contains(turn))
            return;
        Active = turn;
        State = "进行中";
    }

    internal void Finish(JsonNode t)
    {
        var turn = t.S("id");
        if (turn == "")
            return;
        Ended.Add(turn);
        string status = t.S("status");
        if (Active == turn || Active == "")
        {
            Active = "";
            State = status switch
            {
                "completed" => "已完成",
                "interrupted" => "已中断",
                "failed" => "失败",
                _ => status
            };
        }

        if (t["error"] != null)
            Put(turn, "!error", "error", t["error"].S("message"), status);
    }

    internal void Restore(JsonNode thread)
    {
        foreach (var t in thread.Rows("turns"))
        {
            string turn = t.S("id");
            if (t.S("itemsView")is "" or "full" && t["items"] is JsonArray)
            {
                foreach (var old in Items.Keys.Where(k => k.Item1 == turn && Items[k].Kind is not ("approval" or "error")).ToArray())
                    Items.Remove(old);
            }

            foreach (var i in t.Rows("items"))
                Item(turn, i, true);
            if (t.S("status") == "inProgress")
                Begin(turn);
            else
                Finish(t);
        }
    }

    static string Content(JsonNode x, int depth = 0)
    {
        if (x == null)
            return "";
        if (depth > 5)
            return "…";
        if (x is JsonValue)
            return BridgeJson326.Clip(x.ToString(), 12000);
        if (x is JsonArray a)
            return BridgeJson326.Clip(string.Join("\n", a.Take(50).Select(v => Content(v, depth + 1))));
        var o = (JsonObject)x;
        return BridgeJson326.Clip(string.Join("\n", o.Where(k => k.Value != null && k.Key is not ("data" or "base64" or "blob" or "imageUrl" or "audioUrl" or "_meta")).Take(60).Select(k => k.Key + ": " + Content(k.Value, depth + 1))));
    }

    internal void Item(string turn, JsonNode it, bool done)
    {
        if (it is not JsonObject)
            return;
        string id = it.S("id"), kind = it.S("type"), status = it.S("status");
        var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Add(string p)
        {
            var f = BridgePaths326.FileIn(Results, Path.IsPathFullyQualified(p) ? p : Path.GetFullPath(p, Work));
            if (f != null)
                files.Add(f);
        }

        void ToolFiles(JsonNode n, int depth = 0)
        {
            if (depth > 5)
                return;
            if (n is JsonArray list)
            {
                foreach (var v in list.Take(100))
                    ToolFiles(v, depth + 1);
            }
            else if (n is JsonObject obj)
            {
                foreach (var k in obj.Take(80))
                {
                    if (k.Key is "path" or "savedPath" or "filePath" && k.Value is JsonValue val && val.TryGetValue<string>(out var path) && path.Length > 0)
                    {
                        try
                        {
                            Add(path);
                        }
                        catch
                        {
                        }
                    }
                    else if (k.Key is "uri" && Uri.TryCreate(k.Value?.ToString(), UriKind.Absolute, out var uri) && uri.IsFile && !uri.IsUnc)
                    {
                        try
                        {
                            Add(uri.LocalPath);
                        }
                        catch
                        {
                        }
                    }
                    else if (k.Value is JsonObject or JsonArray)
                        ToolFiles(k.Value, depth + 1);
                }
            }
        }

        string txt;
        switch (kind)
        {
            case "agentMessage":
            case "plan":
                txt = it.S("text");
                break;
            case "userMessage":
                txt = string.Join("\n", it.Rows("content").Select(v => v.S("type") == "text" ? v.S("text") : v.S("name") + " " + v.S("path")));
                break;
            case "commandExecution":
                txt = it.S("command") + "\n" + it.S("aggregatedOutput") + (it["exitCode"] == null ? "" : "\n退出码：" + it.S("exitCode"));
                break;
            case "fileChange":
                txt = Content(it["changes"]);
                if (done && status == "completed")
                    foreach (var ch in it.Rows("changes"))
                    {
                        var path = ch["kind"].S("move_path");
                        if (path == "")
                            path = ch.S("path");
                        if (path != "" && ch["kind"].S("type") != "delete")
                            try
                            {
                                Add(path);
                            }
                            catch
                            {
                            }
                    }

                break;
            case "mcpToolCall":
            case "dynamicToolCall":
                txt = it.S("server") + " " + it.S("tool") + "\n" + Content(it["arguments"]) + "\n" + Content(it["error"] ?? it["result"] ?? it["contentItems"]);
                if (done && it["error"] == null && status == "completed")
                    ToolFiles(it["result"] ?? it["contentItems"]);
                break;
            case "imageGeneration":
                txt = it["failure"] != null ? Content(it["failure"]) : it.S("savedPath");
                if (done && it["failure"] == null && txt != "")
                    try
                    {
                        Add(txt);
                        if (files.Count == 0 && Home != null && Guid.TryParse(Id, out _))
                        {
                            var src = BridgePaths326.FileIn(Path.Combine(Home, "generated_images", Id), txt);
                            if (src != null && BridgePaths326.IsImage(src))
                            {
                                var fileName = "codex-image-" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(turn + "/" + id)))[..24] + Path.GetExtension(src);
                                var dest = BridgePaths326.Local(Path.Combine(Results, fileName));
                                if (!File.Exists(dest))
                                {
                                    using var read = BridgePaths326.OpenVerified(src, 32L << 20);
                                    using var write = new FileStream(dest, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                                    read.CopyTo(write);
                                }

                                Add(dest);
                            }
                        }
                    }
                    catch (IOException)
                    {
                    }
                    catch (UnauthorizedAccessException)
                    {
                    }

                break;
            case "reasoning":
                txt = Content(it["summary"]);
                break;
            default:
                txt = Content(it);
                break;
        }

        Put(turn, id, kind, txt, status != "" ? status : done ? "completed" : "inProgress", files.ToArray());
    }

    internal void Event(string method, JsonNode p)
    {
        string turn = p.S("turnId"), item = p.S("itemId");
        if (method == "turn/started")
        {
            Begin(p["turn"].S("id"));
            return;
        }

        if (method == "turn/completed")
        {
            Finish(p["turn"]);
            return;
        }

        if (turn == "")
            return;
        if (method == "item/started" || method == "item/completed")
        {
            Item(turn, p["item"], method == "item/completed");
            return;
        }

        if (method == "error")
        {
            Put(turn, "!error", "error", p["error"].S("message"), p["willRetry"]?.GetValue<bool>() == true ? "retry" : "error");
            return;
        }

        if (item != "" && method is "item/agentMessage/delta" or "item/plan/delta" or "item/commandExecution/outputDelta" or "item/fileChange/outputDelta" or "item/mcpToolCall/progress" or "item/fileChange/patchUpdated")
        {
            Items.TryGetValue((turn, item), out var old);
            string text = method.EndsWith("patchUpdated") ? Content(p["changes"]) : (old?.Text ?? "") + (method.EndsWith("progress") ? "\n" + p.S("message") : p.S("delta"));
            Put(turn, item, old?.Kind ?? method.Split('/')[1], text, "inProgress");
        }
    }
}
