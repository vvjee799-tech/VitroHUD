using System.IO;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace VitroHUD.Probe;

internal sealed record AntigravityTranscript(List<MessageBlock> Messages, Dictionary<int, string> UserInputs, bool Partial)
{
    private const int ReadLimit = 4 * 1024 * 1024;
    internal const int PreviewLimit = 64 * 1024;
    private const string UserRequestStart = "<USER_REQUEST>";
    private const string UserRequestEnd = "</USER_REQUEST>";

    internal static string ConversationRoot => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        ".gemini", "antigravity", "brain");

    internal static string PathFor(string root, Guid conversationId) => Path.Combine(
        root, conversationId.ToString("D"),
        ".system_generated", "logs", "transcript.jsonl");

    internal static AntigravityTranscript Read(string path, bool preview = false)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var length = preview ? Math.Min(file.Length, PreviewLimit) : file.Length;
        var offset = Math.Max(0, length - ReadLimit);
        if (offset > 0)
        {
            file.Position = offset - 1;
            // If the slice starts in the middle of a record, discard that record.
            while (file.Position < length && file.ReadByte() is not (-1 or '\n')) { }
        }
        var bytes = new byte[checked((int)(length - file.Position))];
        var count = file.ReadAtLeast(bytes, bytes.Length, false);
        using var reader = new StringReader(Encoding.UTF8.GetString(bytes, 0, count));
        return Parse(reader, offset > 0 || count < bytes.Length, preview);
    }

    internal static AntigravityTranscript Parse(TextReader reader, bool partial = false, bool preview = false)
    {
        var messages = new SortedDictionary<int, MessageBlock>();
        var userInputs = new Dictionary<int, string>();
        string? line;
        while ((line = reader.ReadLine()) != null)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            try
            {
                using var document = JsonDocument.Parse(line.TrimStart('\uFEFF'));
                var entry = document.RootElement;
                if (entry.ValueKind != JsonValueKind.Object) continue;
                var role = (Text(entry, "type"), Text(entry, "source")) switch
                {
                    ("USER_INPUT", "USER_EXPLICIT") => "user",
                    ("PLANNER_RESPONSE", "MODEL") => "assistant",
                    _ => ""
                };
                if (role.Length == 0 || !entry.TryGetProperty("step_index", out var step)
                    || step.ValueKind != JsonValueKind.Number || !step.TryGetInt32(out var index) || index < 0) continue;

                var text = Text(entry, "content");
                if (role == "user" && text.StartsWith(UserRequestStart, StringComparison.Ordinal))
                {
                    var metadata = text.LastIndexOf("\n<ADDITIONAL_METADATA>", StringComparison.Ordinal);
                    var body = metadata < 0 ? text.AsSpan() : text.AsSpan(0, metadata);
                    var end = body.LastIndexOf(UserRequestEnd, StringComparison.Ordinal);
                    if (end < UserRequestStart.Length) { partial = true; continue; }
                    var request = body[UserRequestStart.Length..end];
                    // The envelope contributes one line break on each side of the request.
                    var separator = request.StartsWith("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
                    if (request.Length >= separator.Length * 2 && request.StartsWith(separator, StringComparison.Ordinal)
                        && request.EndsWith(separator, StringComparison.Ordinal))
                        request = request[separator.Length..^separator.Length];
                    text = request.ToString();
                }
                if (string.IsNullOrWhiteSpace(text)) continue;

                var id = "antigravity:" + index.ToString(CultureInfo.InvariantCulture);
                if (preview)
                {
                    if (role == "user") return new([new(id, role, text)], userInputs, partial);
                    if (messages.Count == 0) messages.Add(index, new(id, role, text));
                    continue;
                }
                if (role == "user") userInputs[index] = text;
                var parts = new List<MessagePart>();
                TranscriptParts.AddBlocks(parts, "body", MarkdownBlocks.Parse(text, role == "assistant"));
                if (parts.Count > 0) messages[index] = TranscriptParts.Block(id, role, parts);
            }
            catch (JsonException) { partial = true; }
        }
        return new([.. messages.Values], userInputs, partial);
    }

    private static string Text(JsonElement value, string property) =>
        value.TryGetProperty(property, out var field) && field.ValueKind == JsonValueKind.String ? field.GetString() ?? "" : "";
}
