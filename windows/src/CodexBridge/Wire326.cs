using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace Miu;
// One private stdio connection; no daemon discovery, --remote, shell interpreter or arbitrary RPC hook.
internal sealed class BridgeWire326 : IDisposable
{
    readonly Process child;
    readonly SemaphoreSlim writer = new(1);
    readonly CancellationTokenSource lifetime = new();
    readonly ConcurrentDictionary<long, TaskCompletionSource<JsonNode>> replies = new();
    long seq;
    int closed;
    readonly Action<string, JsonNode> notify;
    readonly Func<string, JsonNode, JsonNode, CancellationToken, Task<JsonNode>> request;
    readonly Action<string> lost;
    internal bool Alive => Volatile.Read(ref closed) == 0;

    internal BridgeWire326(ProcessStartInfo info, Action<string, JsonNode> notify, Func<string, JsonNode, JsonNode, CancellationToken, Task<JsonNode>> request, Action<string> lost)
    {
        this.notify = notify;
        this.request = request;
        this.lost = lost;
        child = Process.Start(info) ?? throw new IOException("Codex 未启动。");
        _ = Task.Run(Receive);
        _ = Drain(child.StandardError);
    }

    static async Task Drain(StreamReader s)
    {
        try
        {
            char[] buf = new char[2048];
            while (await s.ReadAsync(buf) > 0)
            {
            }
        }
        catch
        {
        }
    } // stderr may contain private data; never persist it.

    async Task Send(JsonObject frame)
    {
        await writer.WaitAsync(lifetime.Token);
        try
        {
            await child.StandardInput.WriteLineAsync(frame.ToJsonString().AsMemory(), lifetime.Token);
            await child.StandardInput.FlushAsync(lifetime.Token);
        }
        finally
        {
            writer.Release();
        }
    }

    internal async Task<JsonNode> Call(string method, JsonObject args)
    {
        long id = Interlocked.Increment(ref seq);
        var t = new TaskCompletionSource<JsonNode>(TaskCreationOptions.RunContinuationsAsynchronously);
        replies[id] = t;
        try
        {
            await Send(new() { ["id"] = id, ["method"] = method, ["params"] = args });
            return await t.Task.WaitAsync(TimeSpan.FromSeconds(45), lifetime.Token);
        }
        catch (TimeoutException)
        {
            Close("Codex 请求超时：" + method + "；执行状态待重新查询。");
            throw;
        }
        finally
        {
            replies.TryRemove(id, out _);
        }
    }

    internal async Task Hello(string home)
    {
        var r = await Call("initialize", new() { ["clientInfo"] = new JsonObject { ["name"] = "miu_bridge_326", ["version"] = Program.Version }, ["capabilities"] = new JsonObject { ["experimentalApi"] = true } });
        if (!BridgePaths326.Same(home, r.S("codexHome")))
            throw new IOException("Codex 返回了不同的运行目录。");
        await Send(new() { ["method"] = "initialized", ["params"] = new JsonObject() });
    }

    async Task Receive()
    {
        try
        {
            var buf = new char[8192];
            var line = new StringBuilder();
            int n;
            while ((n = await child.StandardOutput.ReadAsync(buf.AsMemory(), lifetime.Token)) > 0)
            {
                int start = 0;
                for (int i = 0; i < n; i++)
                {
                    if (buf[i] != '\n')
                        continue;
                    line.Append(buf, start, i - start);
                    if (line.Length > 32 * 1024 * 1024)
                        throw new IOException("协议帧过大。");
                    if (line.Length != 0)
                        Frame(JsonNode.Parse(line.ToString()) as JsonObject ?? throw new IOException("无效的协议帧。"));
                    line.Clear();
                    start = i + 1;
                }

                line.Append(buf, start, n - start);
                if (line.Length > 32 * 1024 * 1024)
                    throw new IOException("协议帧过大。");
            }

            Close("独立 Codex 连接已关闭；未确认的任务状态待查询。");
        }
        catch (Exception e)
        {
            Close("Codex 连接中断：" + BridgeJson326.Clip(e.Message, 240));
        }
    }

    void Frame(JsonObject f)
    {
        var id = f["id"];
        var method = f.S("method");
        if (method != "")
        {
            if (id == null)
                notify(method, f["params"]);
            else
                _ = Answer(method, id.DeepClone(), f["params"]);
            return;
        }

        if (id is not JsonValue v || !v.TryGetValue<long>(out long i) || !replies.TryRemove(i, out var t))
            return;
        if (f["error"] is JsonObject e)
            t.TrySetException(new IOException(BridgeJson326.Clip(e.S("message"), 1000)));
        else if (f["result"] != null)
            t.TrySetResult(f["result"]);
        else
            t.TrySetException(new IOException("Codex 响应缺少 result。"));
    }

    async Task Answer(string method, JsonNode id, JsonNode p)
    {
        try
        {
            JsonNode result = null;
            try
            {
                result = await request(method, id, p, lifetime.Token);
            }
            catch
            {
            }

            var frame = new JsonObject
            {
                ["id"] = id
            };
            if (result == null)
                frame["error"] = new JsonObject
                {
                    ["code"] = -32601,
                    ["message"] = "Unsupported client operation"
                };
            else
                frame["result"] = result;
            await Send(frame);
        }
        catch (Exception e)
        {
            Close("审批回复未送达：" + BridgeJson326.Clip(e.Message, 200));
        }
    }

    void Close(string reason)
    {
        if (Interlocked.Exchange(ref closed, 1) != 0)
            return;
        foreach (var t in replies.Values)
            t.TrySetException(new IOException(reason));
        lifetime.Cancel();
        try
        {
            child.StandardInput.Close();
        }
        catch
        {
        }

        try
        {
            if (!child.HasExited)
                child.Kill(true);
        }
        catch
        {
        }

        lost(reason);
        child.Dispose();
    }

    public void Dispose()
    {
        Close("独立连接已释放。");
    }
}
