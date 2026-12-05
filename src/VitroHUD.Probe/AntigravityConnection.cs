using System.Diagnostics;
using System.Globalization;
using System.IO;

namespace VitroHUD.Probe;

internal sealed class AntigravityConnection(string? conversationRoot = null)
{
    private readonly string root = conversationRoot ?? AntigravityTranscript.ConversationRoot;
    private Guid conversationId;
    private string title = "";
    private AntigravityTranscript? transcript;
    private (long Length, DateTime Updated) version;
    private readonly AntigravitySendChannel sendChannel = new();

    internal bool IsConnected => conversationId != Guid.Empty;

    internal List<ConversationChoice> Recent()
    {
        if (!Directory.Exists(root)) return [];

        var files = new List<(Guid Id, FileInfo File)>();
        foreach (var directory in Directory.EnumerateDirectories(root))
        {
            if (!Guid.TryParseExact(Path.GetFileName(directory), "D", out var id) || id == Guid.Empty) continue;
            var file = new FileInfo(AntigravityTranscript.PathFor(root, id));
            if (file.Exists) files.Add((id, file));
        }

        var conversations = new List<ConversationChoice>();
        foreach (var (id, file) in files.OrderByDescending(item => item.File.LastWriteTimeUtc).Take(80))
        {
            try
            {
                var preview = Preview(file.FullName);
                if (preview.Length == 0)
                {
                    if (file.Length <= AntigravityTranscript.PreviewLimit) continue;
                    preview = FallbackTitle(id);
                }
                conversations.Add(new(id.ToString("D"), preview, file.LastWriteTimeUtc));
                if (conversations.Count == 20) break;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        return conversations;
    }

    internal SourceSnapshot? Connect(string value)
    {
        if (!Guid.TryParseExact(value, "D", out var id) || id == Guid.Empty) return null;
        var file = new FileInfo(AntigravityTranscript.PathFor(root, id));
        var fileVersion = (file.Length, file.LastWriteTimeUtc);
        var candidate = AntigravityTranscript.Read(file.FullName);
        if (candidate.Messages.Count == 0) return null;

        title = Preview(file.FullName);
        if (title.Length == 0) title = FallbackTitle(id);
        transcript = candidate;
        version = fileVersion;
        conversationId = id;
        sendChannel.Bind(id);
        return Snapshot(candidate);
    }

    internal void Disconnect()
    {
        sendChannel.Bind(Guid.Empty);
        conversationId = Guid.Empty;
        transcript = null;
        title = "";
    }

    internal SourceSnapshot Read()
    {
        var file = new FileInfo(AntigravityTranscript.PathFor(root, conversationId));
        var fileVersion = (file.Length, file.LastWriteTimeUtc);
        if (transcript == null || version != fileVersion)
        {
            transcript = AntigravityTranscript.Read(file.FullName);
            version = fileVersion;
        }
        return Snapshot(transcript);
    }

    internal BridgeReply Send(BridgeRequest request)
    {
        if (!IsConnected || request.SourceKey != SourceKey)
            return new(false, Error: "目标会话已变化，发送已取消。", Code: nameof(ResultCode.SourceChanged));
        if (string.IsNullOrWhiteSpace(request.Text) || request.Text.Length > 32_768)
            return new(false, Error: "请输入 1 至 32768 个字符。", Code: nameof(ResultCode.Rejected));
        if (!sendChannel.Connected)
            return new(false, Error: "请在选定的 Antigravity 会话中打开 VitroHUD 插件。", Code: nameof(ResultCode.ClientUnavailable));

        var path = AntigravityTranscript.PathFor(root, conversationId);
        var before = AntigravityTranscript.Read(path).UserInputs;
        var lastIndex = before.Keys.DefaultIfEmpty(-1).Max();
        var submitted = sendChannel.Submit(conversationId, request.Text);
        if (submitted == null)
            return new(false, Error: "原会话插件已断开。", Code: nameof(ResultCode.ClientUnavailable));
        if (submitted == true)
        {
            var text = request.Text.ReplaceLineEndings("\n");
            var elapsed = Stopwatch.StartNew();
            while (elapsed.Elapsed < TimeSpan.FromSeconds(5))
            {
                try
                {
                    var inputs = AntigravityTranscript.Read(path).UserInputs;
                    if (inputs.Any(input => input.Key > lastIndex && input.Value.ReplaceLineEndings("\n") == text)) return new(true);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
                Thread.Sleep(200);
            }
        }
        return new(false, Error: "提交结果待确认，请检查原会话。不会自动重发。", Code: nameof(ResultCode.SubmissionUnknown));
    }

    private string SourceKey => "antigravity:" + Wire.Hash(conversationId.ToString("D"));
    private static string FallbackTitle(Guid id) => "Antigravity 会话 " + id.ToString("D");

    private SourceSnapshot Snapshot(AntigravityTranscript value)
    {
        var canSend = sendChannel.Connected;
        return new()
        {
            Provider = "Antigravity",
            SourceKey = SourceKey,
            Title = title.Length > 0 ? title : "Antigravity 原会话",
            Status = canSend ? "connected-background" : "connected",
            Detail = canSend ? "已连接原会话插件 · 可发送" : "已读取本地会话记录 · 可在原会话中打开 VitroHUD 插件",
            BackgroundConnected = canSend,
            Capabilities = new(CanRead: true, CanSend: canSend),
            Partial = value.Partial,
            Messages = value.Messages
        };
    }

    private static string Preview(string path)
    {
        var text = AntigravityTranscript.Read(path, preview: true).Messages.FirstOrDefault()?.Text ?? "";
        var line = text.Trim().Split(['\r', '\n'], 2)[0].Trim();
        var characters = new StringInfo(line);
        return characters.LengthInTextElements > 64 ? characters.SubstringByTextElements(0, 64) + "…" : line;
    }
}
