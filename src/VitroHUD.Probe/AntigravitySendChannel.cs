using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace VitroHUD.Probe;

internal sealed class AntigravitySendChannel
{
    private sealed record PluginRequest(string Op, Guid ConversationId, Guid SubmissionId = default, bool Accepted = false);
    private sealed record PluginReply(bool Connected = false, Guid? SubmissionId = null, string? Text = null);
    private sealed record Submission(Guid Id, string Text, TaskCompletionSource<bool> Receipt)
    {
        internal bool Claimed { get; set; }
    }

    private readonly object gate = new();
    private readonly string pipeName = "VitroHUD-Antigravity-" + Wire.Hash(Environment.GetEnvironmentVariable("LOCALAPPDATA")
        ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
    private Guid boundConversation;
    private long lastPoll;
    private bool listening;
    private Submission? pending;

    internal void Bind(Guid conversation)
    {
        lock (gate)
        {
            if (boundConversation != conversation)
            {
                boundConversation = conversation;
                lastPoll = 0;
                pending?.Receipt.TrySetResult(false);
                pending = null;
            }
            if (listening || conversation == Guid.Empty) return;
            listening = true;
            _ = Task.Run(ListenAsync);
        }
    }

    internal bool Connected
    {
        get
        {
            lock (gate)
                return boundConversation != Guid.Empty && lastPoll != 0 && Environment.TickCount64 - lastPoll < 5_000;
        }
    }

    internal bool? Submit(Guid conversation, string text)
    {
        Submission submission;
        lock (gate)
        {
            if (conversation != boundConversation || !Connected || pending != null) return null;
            submission = new(Guid.NewGuid(), text, new(TaskCreationOptions.RunContinuationsAsynchronously));
            pending = submission;
        }
        try { return submission.Receipt.Task.WaitAsync(TimeSpan.FromSeconds(9)).GetAwaiter().GetResult(); }
        catch (TimeoutException) { return false; }
        finally
        {
            lock (gate)
                if (ReferenceEquals(pending, submission)) pending = null;
        }
    }

    private async Task ListenAsync()
    {
        while (true)
        {
            try
            {
                await using var pipe = new NamedPipeServerStream(pipeName, PipeDirection.InOut, 1,
                    PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync();
                using var reader = new StreamReader(pipe, Encoding.UTF8, leaveOpen: true);
                await using var writer = new StreamWriter(pipe, new UTF8Encoding(false), leaveOpen: true);
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
                var line = await reader.ReadLineAsync(timeout.Token);
                if (line is not { Length: > 0 and <= 1024 }) continue;
                var request = JsonSerializer.Deserialize<PluginRequest>(line, Wire.Json);
                if (request == null) continue;
                await writer.WriteLineAsync(JsonSerializer.Serialize(Handle(request), Wire.Json).AsMemory(), timeout.Token);
                await writer.FlushAsync(timeout.Token);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or OperationCanceledException)
            {
                await Task.Delay(200);
            }
        }
    }

    private PluginReply Handle(PluginRequest request)
    {
        lock (gate)
        {
            if (request.ConversationId == Guid.Empty || request.ConversationId != boundConversation) return new();
            if (request.Op == "poll")
            {
                lastPoll = Environment.TickCount64;
                if (pending is not { Claimed: false } submission) return new(true);
                submission.Claimed = true;
                return new(true, submission.Id, submission.Text);
            }
            if (request.Op == "receipt" && pending is { Claimed: true } sent && sent.Id == request.SubmissionId)
                sent.Receipt.TrySetResult(request.Accepted);
            return new();
        }
    }
}
