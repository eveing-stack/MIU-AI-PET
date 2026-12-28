using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace Miu;
public static class Bridge326Checks
{
    static void Check(bool yes, string name)
    {
        if (!yes)
            throw new InvalidDataException(name);
    }

    public static async Task<string[]> LocalAsync(string emptyRoot)
    {
        if (Directory.Exists(emptyRoot) && Directory.EnumerateFileSystemEntries(emptyRoot).Any())
            throw new IOException("测试必须指定空目录。");
        Directory.CreateDirectory(emptyRoot);
        using var b = new CodexBridge326(Path.Combine(emptyRoot, "private"));
        var src = Path.Combine(emptyRoot, "chosen.txt");
        await File.WriteAllTextAsync(src, "selected");
        await File.WriteAllTextAsync(Path.Combine(emptyRoot, "other.txt"), "unselected");
        var k = await b.PrepareAsync("task A", new[] { src });
        var l = await b.PrepareAsync("task B", Array.Empty<string>());
        var a = b.Read(k);
        Check(File.Exists(Path.Combine(a.Workspace, "inputs/001/chosen.txt")) && !File.Exists(Path.Combine(a.Workspace, "inputs/other.txt")), "selection");
        Check(b.Query().Length == 2 && b.Query("task B").Single().Key == l, "lookup");
        Check(!Directory.EnumerateFiles(b.Read(l).Results).Any(), "isolation");
        var f = Path.Combine(a.Results, "real.txt");
        File.WriteAllText(f, "real");
        Check(b.ResultFiles(k).Single() == f && b.ResultFiles(l).Length == 0, "inventory");
        Check(BridgePaths326.FileIn(a.Results, "../inputs/001/chosen.txt") == null && BridgePaths326.FileIn(a.Results, "missing.png") == null, "traversal");
        foreach (var pair in new[]
        {
            ("item/commandExecution/requestApproval", "decline"),
            ("item/fileChange/requestApproval", "decline"),
            ("execCommandApproval", "abort")
        }

        )
            Check(CodexBridge326.DefaultReply(pair.Item1).S("decision") == pair.Item2, "deny");
        Check(CodexBridge326.DefaultReply("item/permissions/requestApproval")["permissions"] is JsonObject x && x.Count == 0 && CodexBridge326.DefaultReply("unknown") == null, "fail closed");
        var state = new BridgeTaskState326
        {
            Work = a.Workspace
        };
        void E(string method, string turn, string item, string delta)
        {
            state.Event(method, new JsonObject { ["turnId"] = turn, ["itemId"] = item, ["delta"] = delta });
        }

        E("item/agentMessage/delta", "a", "same", "前");
        E("item/agentMessage/delta", "b", "same", "另");
        E("item/agentMessage/delta", "a", "same", "后");
        Check(state.Items[("a", "same")].Text == "前后" && state.Items[("b", "same")].Text == "另", "turn/item correlation");
        state.Item("a", new JsonObject { ["type"] = "fileChange", ["id"] = "f", ["status"] = "completed", ["changes"] = new JsonArray(new JsonObject { ["path"] = f, ["kind"] = new JsonObject { ["type"] = "add" } }) }, true);
        Check(state.Items[("a", "f")].Files.Single() == f, "provenance");
        state.Item("history", new JsonObject { ["type"] = "userMessage", ["id"] = "live-id" }, true);
        state.Restore(new JsonObject { ["turns"] = new JsonArray(new JsonObject { ["id"] = "history", ["status"] = "completed", ["itemsView"] = "full", ["items"] = new JsonArray(new JsonObject { ["type"] = "userMessage", ["id"] = "persisted-id" }) }) });
        Check(state.Items.Keys.Count(k => k.Item1 == "history") == 1, "history reconciliation");
        state.Begin("a");
        state.Finish(new JsonObject { ["id"] = "a", ["status"] = "completed" });
        state.Begin("a");
        Check(state.Active == "", "late start response"); // Reducer fixtures exercise the decision boundary without executing a command, real or mocked.
        string tid = Guid.NewGuid().ToString();
        string turn = "fixture-turn";
        var own = (BridgeTaskState326)typeof(CodexBridge326).GetMethod("Get", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(b, new object[] { k });
        own.Id = tid;
        own.Begin(turn);
        var ids = (Dictionary<string, BridgeTaskState326>)typeof(CodexBridge326).GetField("byId", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(b);
        ids[tid] = own;
        var receive = typeof(CodexBridge326).GetMethod("OnEvent", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var ask = typeof(CodexBridge326).GetMethod("OnRequest", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        JsonObject request = new()
        {
            ["threadId"] = tid,
            ["turnId"] = turn,
            ["itemId"] = "patch"
        };
        JsonArray change = new(new JsonObject { ["path"] = f, ["kind"] = new JsonObject { ["type"] = "add" }, ["diff"] = "+sample" });
        void Patch(JsonArray c)
        {
            var evt = (JsonObject)request.DeepClone();
            evt["changes"] = c;
            receive.Invoke(b, new object[] { "item/fileChange/patchUpdated", evt });
        }

        Task<JsonNode> Ask(JsonObject req, int n) => (Task<JsonNode>)ask.Invoke(b, new object[] { "item/fileChange/requestApproval", JsonValue.Create(n), req, System.Threading.CancellationToken.None });
        Patch(change);
        var approval = Ask(request, 1);
        Check(!b.Decide(l, "1", true) && b.Decide(k, "1", true) && (await approval).S("decision") == "accept", "owned explicit approval");
        var stale = Ask(request, 2);
        Patch(new JsonArray(new JsonObject { ["path"] = src, ["diff"] = "outside" }));
        b.Decide(k, "2", true);
        Check((await stale).S("decision") == "decline" && (await Ask(request, 3)).S("decision") == "decline", "changed or out-of-scope patch");
        var unrelated = (JsonObject)request.DeepClone();
        unrelated["threadId"] = Guid.NewGuid().ToString();
        Check((await Ask(unrelated, 4)).S("decision") == "decline", "foreign approval");
        using var reopened = new CodexBridge326(b.Root);
        Check(reopened.Query().Length == 2, "persistent ownership");
        var dir1 = Directory.CreateDirectory(Path.Combine(emptyRoot, "source-B")).FullName;
        var dir2 = Directory.CreateDirectory(Path.Combine(emptyRoot, "source-A")).FullName;
        var first = Path.Combine(dir1, "same.txt"); var second = Path.Combine(dir2, "same.txt");
        File.WriteAllText(first, "B"); File.WriteAllText(second, "A");
        var ordered = await b.PrepareAsync("ordered", new[] {first, second, first});
        using var again = new CodexBridge326(b.Root);
        var mapped = again.SnapshotInputs(ordered);
        Check(mapped.Select(File.ReadAllText).SequenceEqual(new[]{"B","A","B"}) && mapped.Distinct().Count()==3, "same-name and repeat mapping after reopen");
        Check(!File.ReadAllText(Path.Combine(b.Root,"index",ordered+".json")).Contains("source-"), "no original paths in index");
        var before = Directory.GetDirectories(Path.Combine(b.Root,"tasks")).Length;
        try { await b.PrepareSnapshotAsync("reject directory as file",new[]{first,dir2},new[]{false,false}); throw new InvalidOperationException("folder unexpectedly expanded"); }
        catch(IOException) { Check(Directory.GetDirectories(Path.Combine(b.Root,"tasks")).Length == before,"no partial snapshot"); }
        return new[]
        {
            "selected snapshot",
            "multi-task query",
            "persisted ownership",
            "result confinement",
            "approval defaults",
            "turn/item attribution",
            "late response",
            "history reconciliation",
            "explicit, stale and foreign approvals",
            "ordered same-name and duplicate originals after reopen",
            "file-only scope and partial-copy cleanup"
        };
    }

    // Explicit manual test only. Must not be called on startup or from ordinary regression tests.
    public static async Task<JsonObject> LiveAsync(string emptyRoot)
    {
        if (Directory.Exists(emptyRoot) && Directory.EnumerateFileSystemEntries(emptyRoot).Any())
            throw new IOException("真实测试需要新的空目录。");
        using var b = new CodexBridge326(Path.Combine(emptyRoot, "private"));
        string k = await b.PrepareAsync("独立最小开发验证", Array.Empty<string>());
        var result = new JsonObject();
        try
        {
            await b.ResumeAsync(k);
            result["threadId"] = b.Read(k).ThreadId;
            result["skillsCount"] = (await b.SkillsAsync(k)).Length;
            result["turnId"] = await b.StartTurnAsync(k, "不要运行命令、不要访问文件，只用文字回答：C# 的 int 是多少位？");
            for (int i = 0; i < 120 && b.Read(k).ActiveTurn != ""; i++)
                await Task.Delay(500);
            var t = b.Read(k);
            if (t.ActiveTurn != "")
            {
                await b.InterruptAsync(k);
                result["interruptRequested"] = true;
                for (int i = 0; i < 16 && b.Read(k).ActiveTurn != ""; i++)
                    await Task.Delay(250);
            }

            t = b.Read(k);
            result["state"] = t.State;
            result["agentText"] = string.Join("\n", t.Entries.Where(e => e.Kind == "agentMessage").Select(e => e.Text));
            result["serverErrors"] = string.Join("\n", t.Entries.Where(e => e.Kind == "error").Select(e => e.Text));
            if (t.ActiveTurn == "")
            {
                try
                {
                    using var next = new CodexBridge326(b.Root);
                    b.Dispose();
                    await next.ResumeAsync(k);
                    result["resumedSameThread"] = next.Read(k).ThreadId == t.ThreadId;
                }
                catch (Exception e)
                {
                    result["resumeError"] = e.Message;
                }
            }
        }
        catch (Exception e)
        {
            result["error"] = e.Message;
        }

        return result;
    }
}
