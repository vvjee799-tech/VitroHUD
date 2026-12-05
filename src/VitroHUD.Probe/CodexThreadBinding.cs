using System.IO;
using System.Text.Json;

namespace VitroHUD.Probe;

internal interface ICodexThread : IDisposable
{
    SourceSnapshot Read(bool overview = false);
    BridgeReply Handle(BridgeRequest request);
}

internal sealed class CodexPipeUnavailableException(string message, Exception? inner = null) : IOException(message, inner);

internal sealed class CodexThreadBinding(string path, Func<string, ICodexThread> open)
{
    private ICodexThread? thread;
    private string conversation = "";

    internal BridgeReply Connect(string value)
    {
        var selected = CodexPipe.ParseConversation(value);
        if (selected.Length == 0) return new(false, Error: "请粘贴现有 Codex 会话链接或完整会话 ID。");

        ICodexThread? candidate = null;
        try
        {
            candidate = open(selected);
            var source = candidate.Read();
            Save(selected);
            Reset();
            thread = candidate;
            conversation = selected;
            candidate = null;
            return new(true, source);
        }
        catch (CodexPipeUnavailableException)
        {
            return new(false, Error: "未检测到 Codex 后台管道（codex-ipc）。请确认官方客户端已运行；较新版本 Codex（如 26.1201+）可能已移除该管道，暂不支持后台会话绑定。");
        }
        catch { return new(false, Error: "未连接到选定会话，请先在原客户端打开该会话，再连接。"); }
        finally { Close(candidate); }
    }

    internal void Disconnect()
    {
        File.Delete(path);
        Reset();
    }

    // A saved binding owns the route even when its client or transcript is unavailable.
    // Only the absence of a binding permits normal client discovery.
    internal BridgeReply? Read(string expectedKey, bool overview)
    {
        var selected = ConfiguredConversation();
        if (selected == null)
        {
            Reset();
            return null;
        }
        var pipeUnavailable = false;
        try
        {
            if (selected.Length > 0)
            {
                if (thread == null || conversation != selected)
                {
                    Reset();
                    thread = open(selected);
                    conversation = selected;
                }
                var source = thread.Read(overview);
                return expectedKey.Length == 0 || expectedKey == source.SourceKey
                    ? new(true, source)
                    : new(false, Error: "原会话连接已变化，请重新核对。", Code: nameof(ResultCode.SourceChanged));
            }
        }
        catch (CodexPipeUnavailableException) { pipeUnavailable = true; }
        catch { }
        Reset();
        return new(true, new()
        {
            Provider = "ChatGPT",
            Status = SourceSnapshot.WaitingForCodexThread,
            Detail = pipeUnavailable
                ? "未检测到 Codex 后台管道（codex-ipc）；若官方客户端已升级并移除该管道，请点击“断开会话”恢复普通模式。"
                : "请在原客户端打开绑定的 Codex 会话，侧栏会继续尝试连接。"
        });
    }

    internal BridgeReply? Operate(BridgeRequest request)
    {
        var selected = ConfiguredConversation();
        if (selected == null) return null;
        if (thread == null || conversation != selected)
            return new(false, Error: "绑定的 Codex 会话暂不可用。", Code: nameof(ResultCode.ClientUnavailable));
        return thread.Handle(request);
    }

    private string? ConfiguredConversation()
    {
        try
        {
            if (new FileInfo(path).Length > 4096) return "";
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            return document.RootElement.TryGetProperty("conversationId", out var id) && id.ValueKind == JsonValueKind.String
                ? CodexPipe.ParseConversation(id.GetString() ?? "")
                : "";
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException) { return null; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException) { return ""; }
    }

    private void Save(string selected)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(new { conversationId = selected }, Wire.Json));
            File.Move(temporary, path, true);
        }
        catch
        {
            try { File.Delete(temporary); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            throw;
        }
    }

    private void Reset()
    {
        var previous = thread;
        thread = null;
        conversation = "";
        Close(previous);
    }

    private static void Close(ICodexThread? connection)
    {
        try { connection?.Dispose(); } catch { }
    }
}
