using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using VitroHUD;

namespace VitroHUD.Probe;

internal static partial class ModelQuotaReader
{
    [GeneratedRegex(@"^(.*?)[\s·，,]+(?:推理等级\s+)?(extra high|very high|xhigh|low|medium|high|max|ultra|default|auto|轻度|中等|深度|超高|标准|低|中|高|极高|最大|默认|自动)$", RegexOptions.IgnoreCase)]
    private static partial Regex EffortSuffix();
    [GeneratedRegex(@"(?:(?:remaining quota|quota remaining|remaining capacity|剩余额度|剩余)\s*[:：]?\s*(?<left>\d{1,3}(?:\.\d+)?)\s*%|(?<left>\d{1,3}(?:\.\d+)?)\s*%\s*(?:remaining\b|left\b|可用|剩余)|(?<used>\d{1,3}(?:\.\d+)?)\s*%\s*(?:used\b|已使用))", RegexOptions.IgnoreCase)]
    private static partial Regex Percentage();

    internal static (string Model, string Effort) ParseModel(string label)
    {
        foreach (var prefix in new[] { "选择模型，当前 ", "Choose model, current ", "Select model, current:", "Current model: ", "Model: ", "当前模型：" })
        {
            if (!label.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
            label = label[prefix.Length..];
            break;
        }
        label = label.Trim().TrimEnd('·').Trim();
        if (label.Length is 0 or > 96 || label == Clients.UnknownModel || label.Contains('%')) return ("", "");
        var match = EffortSuffix().Match(label);
        return match.Success ? (match.Groups[1].Value, match.Groups[2].Value) : (label, "");
    }

    // Only call this on rows from the native client's identified model quota
    // panel. The model label must be an exact field of the row.
    internal static ModelQuota? VisibleRow(string model, IReadOnlyList<string> fields, DateTimeOffset now)
    {
        if (model.Length == 0 || !fields.Any(f => string.Equals(f.Trim(), model, StringComparison.OrdinalIgnoreCase))) return null;
        var values = Percentage().Matches(string.Join(" ", fields)).Select(match =>
        {
            var used = match.Groups["used"].Success;
            if (!double.TryParse(match.Groups[used ? "used" : "left"].Value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var raw) || raw > 100)
                return double.NaN;
            return used ? 100 - raw : raw;
        }).Where(double.IsFinite).Distinct().ToArray();
        return values.Length == 1 ? new(model, values[0], "原客户端 · 模型额度", now) : null;
    }
}

// The bound Codex desktop thread provides the thread ID and selected model.
// Read only the rate-limit windows in its own recent local event records.
internal sealed class CodexQuotaReader(string thread)
{
    private string? path;
    private DateTimeOffset lastAttempt;
    private DateTime lastWrite;
    private long lastLength;
    private string lastModel = "";
    private ModelQuota? lastQuota;

    internal ModelQuota? Read(string model, DateTimeOffset now)
    {
        if (model.Length == 0 || !Guid.TryParseExact(thread, "D", out _)) return null;
        try
        {
            if (path == null && now - lastAttempt >= TimeSpan.FromSeconds(20))
            {
                lastAttempt = now;
                var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".codex", "sessions");
                var matches = Directory.EnumerateFiles(folder, $"rollout-*-{thread}.jsonl", new EnumerationOptions
                {
                    RecurseSubdirectories = true, MaxRecursionDepth = 3, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint
                }).Take(2).ToArray();
                path = matches.Length == 1 ? matches[0] : null;
            }
            if (path == null) return null;
            var file = new FileInfo(path);
            if ((file.Attributes & FileAttributes.ReparsePoint) != 0) return null;
            if (model != lastModel || file.LastWriteTimeUtc != lastWrite || file.Length != lastLength)
            {
                lastQuota = null;
                lastModel = model;
                lastWrite = file.LastWriteTimeUtc;
                lastLength = file.Length;
                using var stream = file.Open(FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                const int maxBytes = 512 * 1024;
                var head = new byte[(int)Math.Min(64 * 1024, stream.Length)];
                stream.ReadExactly(head);
                var firstBreak = Array.IndexOf(head, (byte)'\n');
                if (firstBreak < 0 || !MatchesThread(Encoding.UTF8.GetString(head, 0, firstBreak), thread)) return null;
                var length = stream.Length;
                var offset = Math.Max(0, length - maxBytes);
                var tail = new byte[(int)(length - offset)];
                stream.Position = offset;
                stream.ReadExactly(tail);
                var lines = Encoding.UTF8.GetString(tail).Split('\n');
                lastQuota = FromEvents(lines.Skip(offset == 0 ? 0 : 1).Take(Math.Max(0, lines.Length - (offset == 0 ? 1 : 2))), model, now);
            }
            return lastQuota?.Matches(model, now) == true ? lastQuota : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            path = null;
            lastQuota = null;
            lastModel = "";
            return null;
        }
    }

    private static bool MatchesThread(string line, string expected)
    {
        using var first = JsonDocument.Parse(line);
        var entry = first.RootElement;
        return String(entry, "type") == "session_meta" && entry.TryGetProperty("payload", out var meta)
            && (String(meta, "id") == expected || String(meta, "thread_id") == expected)
            && String(meta, "model_provider") is "" or "openai";
    }

    internal static ModelQuota? FromEvents(IEnumerable<string> lines, string model, DateTimeOffset now)
    {
        var turnModel = "";
        ModelQuota? quota = null;
        foreach (var line in lines)
        {
            if (!line.Contains("\"turn_context\"", StringComparison.Ordinal) && !line.Contains("\"token_count\"", StringComparison.Ordinal)) continue;
            try
            {
                using var record = JsonDocument.Parse(line.Trim());
                var entry = record.RootElement;
                if (!entry.TryGetProperty("payload", out var payload)) continue;
                if (String(entry, "type") == "turn_context")
                {
                    turnModel = String(payload, "model");
                    if (!string.Equals(turnModel, model, StringComparison.OrdinalIgnoreCase)) quota = null;
                    continue;
                }
                if (String(entry, "type") != "event_msg" || String(payload, "type") != "token_count"
                    || !payload.TryGetProperty("rate_limits", out var rates) || rates.ValueKind != JsonValueKind.Object) continue;
                if (!string.Equals(turnModel, model, StringComparison.OrdinalIgnoreCase)
                    || !DateTimeOffset.TryParse(String(entry, "timestamp"), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var observed)) continue;
                var bucket = String(rates, "limit_id");
                var modelSlug = String(rates, "normal_model_slug");
                if (bucket.Length == 0 || modelSlug.Length > 0 && !string.Equals(modelSlug, model, StringComparison.OrdinalIgnoreCase)) { quota = null; continue; }
                var windows = new[] { "primary", "secondary" }.Select(name => Window(rates, name, model, observed, now))
                    .OfType<ModelQuota>().OrderBy(q => q.Remaining).ToArray();
                quota = windows.FirstOrDefault();
            }
            catch (JsonException) { }
            catch (InvalidOperationException) { }
        }
        return quota;
    }

    private static ModelQuota? Window(JsonElement rates, string key, string model, DateTimeOffset observed, DateTimeOffset now)
    {
        if (!rates.TryGetProperty(key, out var window) || window.ValueKind != JsonValueKind.Object
            || !window.TryGetProperty("used_percent", out var percent) || percent.ValueKind != JsonValueKind.Number
            || !percent.TryGetDouble(out var used) || !double.IsFinite(used) || used < 0
            || !window.TryGetProperty("resets_at", out var reset) || reset.ValueKind != JsonValueKind.Number
            || !reset.TryGetInt64(out var seconds) || seconds is < 0 or > 253402300799) return null;
        var period = window.TryGetProperty("window_minutes", out var minutes) && minutes.ValueKind == JsonValueKind.Number && minutes.TryGetInt32(out var n)
            ? n switch { 300 => " · 5 小时", 10080 => " · 7 天", _ => $" · {n} 分钟" } : "";
        var quota = new ModelQuota(model, Math.Max(0, 100 - used), "Codex 会话用量" + period, observed, DateTimeOffset.FromUnixTimeSeconds(seconds));
        return quota.Matches(model, now) ? quota : null;
    }

    private static string String(JsonElement json, string key) =>
        json.ValueKind == JsonValueKind.Object && json.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";
}
