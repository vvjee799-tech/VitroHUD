using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using VitroHUD;
using VitroHUD.Probe;

var temp = Directory.CreateTempSubdirectory("VitroHUD-connection-tests-");
var previousLocalAppData = Environment.GetEnvironmentVariable("LOCALAPPDATA");
try
{
    CheckCodexBinding(Path.Combine(temp.FullName, "chatgpt-connection.json"));
    Environment.SetEnvironmentVariable("LOCALAPPDATA", temp.FullName);
    await CheckAntigravityAsync(temp.FullName);
}
finally
{
    Environment.SetEnvironmentVariable("LOCALAPPDATA", previousLocalAppData);
    temp.Delete(recursive: true);
}

static void CheckCodexBinding(string path)
{
    const string a = "a1111111-2222-4333-8444-555555555555";
    const string b = "b1111111-2222-4333-8444-555555555555";
    const string missing = "c1111111-2222-4333-8444-555555555555";
    var visibleB = Snapshot("visible-b", "fixture conversation B");
    var availableA = true;
    var availableB = false;
    var pipeUnavailable = false;
    var sourceA = "connected-a";
    string? bindingDuringBValidation = null;
    var binding = new CodexThreadBinding(path, id =>
    {
        if (pipeUnavailable) throw new CodexPipeUnavailableException("Fixture codex-ipc pipe is absent");
        return new FixtureThread(() =>
        {
            if (pipeUnavailable) throw new CodexPipeUnavailableException("Fixture codex-ipc pipe is absent");
            if (id == a && availableA) return Snapshot(sourceA, "fixture conversation A");
            if (id == b)
            {
                bindingDuringBValidation = SavedId();
                if (availableB) return Snapshot("connected-b", "fixture bound conversation B");
            }
            throw new IOException("Fixture thread is unavailable");
        });
    });

    BridgeReply Read(bool overview = false) => binding.Read("", overview) ?? new(true, visibleB);
    string? SavedId()
    {
        if (!File.Exists(path)) return null;
        using var config = JsonDocument.Parse(File.ReadAllText(path));
        return config.RootElement.GetProperty("conversationId").GetString();
    }

    Check(Read().Snapshot == visibleB, "Codex discovers visible B without a dedicated binding");
    Check(binding.Connect(a) is { Ok: true, Snapshot.SourceKey: "connected-a" } && SavedId() == a, "Codex first binding by ID");
    Check(!binding.Connect("invalid fixture").Ok && SavedId() == a, "Codex rejects a malformed replacement");
    Check(!binding.Connect(missing).Ok && SavedId() == a, "Codex rejects an unknown replacement");
    Check(!binding.Connect("codex://threads/" + b).Ok && SavedId() == a && Read().Snapshot?.SourceKey == sourceA,
        "Codex preserves A when the replacement cannot be read");

    availableA = false;
    foreach (var overview in new[] { false, true })
    {
        var waiting = Read(overview);
        Check(waiting is { Ok: true, Snapshot: { Status: SourceSnapshot.WaitingForCodexThread, SourceKey: "", Title: "",
            BackgroundConnected: false, Messages.Count: 0, Capabilities: { CanRead: false, CanSend: false, CanStop: false, CanSelectModel: false } } },
            overview ? "Codex overview excludes visible B while A is unavailable" : "Codex read waits for A without showing visible B");
    }
    Check(SavedId() == a, "Codex polling leaves the unavailable binding on disk");
    foreach (var op in new[] { "send", "stop", "model-menu", "choose-model" })
        Check(binding.Operate(new(op, visibleB.SourceKey)) is { Ok: false }, "Codex blocks B operation " + op);

    sourceA = "reconnected-a";
    availableA = true;
    Check(Read().Snapshot?.SourceKey == sourceA && SavedId() == a, "Codex reconnects to A when it returns");

    pipeUnavailable = true;
    Check(binding.Connect(missing) is { Ok: false, Error: { } pipeError }
        && pipeError.Contains("codex-ipc", StringComparison.Ordinal) && SavedId() == a,
        "Codex reports missing pipe without replacing A");
    foreach (var overview in new[] { false, true })
    {
        var waiting = Read(overview);
        Check(waiting is { Ok: true, Snapshot: { Status: SourceSnapshot.WaitingForCodexThread, SourceKey: "", Title: "",
            Detail: { } detail, BackgroundConnected: false, Messages.Count: 0,
            Capabilities: { CanRead: false, CanSend: false, CanStop: false, CanSelectModel: false } } }
            && detail.Contains("codex-ipc", StringComparison.Ordinal) && detail.Contains("断开会话", StringComparison.Ordinal),
            overview ? "Codex overview reports missing pipe without showing visible B" : "Codex read reports missing pipe without showing visible B");
    }
    Check(SavedId() == a, "Codex polling preserves binding while pipe is missing");
    foreach (var op in new[] { "send", "stop", "model-menu", "choose-model" })
        Check(binding.Operate(new(op, visibleB.SourceKey)) is { Ok: false }, "Codex blocks B operation when pipe missing " + op);

    pipeUnavailable = false;
    Check(Read().Snapshot?.SourceKey == sourceA && SavedId() == a, "Codex reconnects to A when pipe returns");
    Check(binding.Connect(missing) is { Ok: false, Error: { } missingError }
        && missingError.Contains("请先在原客户端打开该会话", StringComparison.Ordinal)
        && !missingError.Contains("codex-ipc", StringComparison.Ordinal),
        "Codex reports missing thread when pipe is present");

    availableB = true;
    Check(binding.Connect("codex://threads/" + b) is { Ok: true, Snapshot.SourceKey: "connected-b" }
        && bindingDuringBValidation == a && SavedId() == b, "Codex validates a new link before replacing A");
    binding.Disconnect();
    Check(SavedId() == null && Read().Snapshot == visibleB, "Codex explicit disconnect restores discovery");
}

static SourceSnapshot Snapshot(string key, string message) => new()
{
    SourceKey = key,
    Status = "connected",
    BackgroundConnected = true,
    Messages = [new("fixture", "user", message)],
    Capabilities = new(CanRead: true, CanSend: true, CanSelectModel: true)
};

static async Task CheckAntigravityAsync(string root)
{
    var shortId = Guid.NewGuid();
    var longId = Guid.NewGuid();
    var systemId = Guid.NewGuid();
    var emptyId = Guid.NewGuid();
    var shortPath = WriteTranscript(shortId, UserRecord(0, "fixture preview"));
    WriteTranscript(longId, UserRecord(0, new string('A', 70_000)));
    WriteTranscript(systemId, Record(0, "SYSTEM_MESSAGE", "SYSTEM", new string('S', 70_000)) + UserRecord(1, "fixture after system record"));
    WriteTranscript(emptyId, "");

    var connection = new AntigravityConnection(root);
    var listing = connection.Recent().ToDictionary(item => Guid.Parse(item.Id));
    Check(listing[shortId].Preview == "fixture preview" && !listing.ContainsKey(emptyId), "Antigravity keeps useful short previews and excludes empty logs");
    foreach (var id in new[] { longId, systemId })
    {
        Check(listing.TryGetValue(id, out var item) && item.Preview.Contains(id.ToString("D")),
            "Antigravity lists a fallback when the preview exceeds its read budget");
        Check(connection.Connect(id.ToString("D")) is { Messages.Count: 1 }, "Antigravity fallback remains readable by ID");
    }

    var source = connection.Connect(shortId.ToString("D"))!.SourceKey;
    var pipeName = "VitroHUD-Antigravity-" + Wire.Hash(root);
    var cases = new[]
    {
        (Name: "plain", Sent: "fixture one", Recorded: "fixture one", Separator: "\n", Accepted: true),
        (Name: "internal CRLF", Sent: "fixture\r\nmiddle", Recorded: "fixture\nmiddle", Separator: "\n", Accepted: true),
        (Name: "trailing LF", Sent: "fixture trailing\n", Recorded: "fixture trailing\n", Separator: "\n", Accepted: true),
        (Name: "leading LF", Sent: "\nfixture leading", Recorded: "\nfixture leading", Separator: "\r\n", Accepted: true),
        (Name: "both ends", Sent: "\n\nfixture both\r\n", Recorded: "\n\nfixture both\r\n", Separator: "\n", Accepted: true),
        (Name: "different trailing newline", Sent: "fixture near miss\n", Recorded: "fixture near miss", Separator: "\n", Accepted: false)
    };
    try
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var step = 1;
        foreach (var item in cases)
        {
            var channel = await PluginAsync(new { op = "poll", conversationId = shortId });
            Check(channel.GetProperty("connected").GetBoolean(), "Antigravity plugin connects to the selected fixture");
            var send = Task.Run(() => connection.Send(new("send", source, item.Sent)));
            JsonElement submission;
            do
            {
                await Task.Delay(20, deadline.Token);
                submission = await PluginAsync(new { op = "poll", conversationId = shortId });
            } while (submission.GetProperty("submissionId").ValueKind != JsonValueKind.String);
            Check(submission.GetProperty("text").GetString() == item.Sent, "Antigravity preserves plugin payload for " + item.Name);

            var index = step++;
            File.AppendAllText(shortPath, UserRecord(index, item.Recorded, item.Separator));
            var parsed = AntigravityTranscript.Read(shortPath);
            Check(parsed.UserInputs[index] == item.Recorded && parsed.Messages.Last().Text == item.Recorded, "Antigravity preserves record body for " + item.Name);
            await PluginAsync(new { op = "receipt", conversationId = shortId, submissionId = submission.GetProperty("submissionId").GetGuid(), accepted = true });
            var reply = await send.WaitAsync(deadline.Token);
            Check(item.Accepted ? reply.Ok : ReplyResult.Code(reply) == ResultCode.SubmissionUnknown, "Antigravity receipt for " + item.Name);
            var idle = await PluginAsync(new { op = "poll", conversationId = shortId });
            Check(idle.GetProperty("submissionId").ValueKind == JsonValueKind.Null, "Antigravity submits only once for " + item.Name);
        }

        async Task<JsonElement> PluginAsync(object request)
        {
            await using var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
            await pipe.ConnectAsync(deadline.Token);
            using var reader = new StreamReader(pipe, Encoding.UTF8, leaveOpen: true);
            await using var writer = new StreamWriter(pipe, new UTF8Encoding(false), leaveOpen: true);
            await writer.WriteLineAsync(JsonSerializer.Serialize(request, Wire.Json).AsMemory(), deadline.Token);
            await writer.FlushAsync(deadline.Token);
            using var document = JsonDocument.Parse((await reader.ReadLineAsync(deadline.Token))!);
            return document.RootElement.Clone();
        }
    }
    finally { connection.Disconnect(); }

    string WriteTranscript(Guid id, string content)
    {
        var path = AntigravityTranscript.PathFor(root, id);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        return path;
    }
}

static string UserRecord(int step, string text, string separator = "\n") =>
    Record(step, "USER_INPUT", "USER_EXPLICIT", "<USER_REQUEST>" + separator + text + separator + "</USER_REQUEST>\n<ADDITIONAL_METADATA>fixture</ADDITIONAL_METADATA>");

static string Record(int step, string type, string source, string content) =>
    JsonSerializer.Serialize(new { step_index = step, type, source, content }, Wire.Json) + "\n";

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException(name);
    Console.WriteLine("PASS " + name);
}

internal sealed class FixtureThread(Func<SourceSnapshot> read) : ICodexThread
{
    public SourceSnapshot Read(bool overview = false)
    {
        var source = read();
        return overview ? source with { Messages = [] } : source;
    }

    public BridgeReply Handle(BridgeRequest request) => new(request.SourceKey == Read().SourceKey);
    public void Dispose() { }
}
