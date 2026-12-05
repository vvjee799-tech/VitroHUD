using System.IO.Compression;
using System.Text.Json;
using VitroHUD;

var count = 0;
void Check(bool value, string label) { count++; if (!value) throw new Exception(label); }
var receipts = new SubmissionReceipts();
var first = receipts.Begin("DeepSeek", "session-a");
Check(receipts.For("DeepSeek", "session-a")!.Text == "正在提交客户端…" && !receipts.For("DeepSeek", "session-a")!.IsWarning, "pending is not a successful receipt");
Check(receipts.For("DeepSeek", "session-b") == null && receipts.For("Claude", "session-a") == null, "receipt follows exact source and provider");
receipts.Complete("DeepSeek", "session-a", first, new(true));
Check(receipts.For("DeepSeek", "session-a")!.Text == "已提交客户端" && !receipts.For("DeepSeek", "session-a")!.IsWarning, "acknowledged send shows receipt");
var second = receipts.Begin("DeepSeek", "session-a");
receipts.Complete("DeepSeek", "session-a", first, new(true));
Check(receipts.For("DeepSeek", "session-a")!.Request == second && receipts.For("DeepSeek", "session-a")!.Text == "正在提交客户端…", "late result cannot replace newer send");
receipts.Complete("DeepSeek", "session-a", second, new(false, Code: nameof(ResultCode.SubmissionUnknown)));
Check(receipts.For("DeepSeek", "session-a")!.Text.Contains("待确认") && receipts.For("DeepSeek", "session-a")!.IsWarning, "ambiguous send never reports submitted and sets warning");
var third = receipts.Begin("DeepSeek", "session-a"); receipts.Complete("DeepSeek", "session-a", third, new(false, Error: "原客户端已有草稿"));
Check(receipts.For("DeepSeek", "session-a")!.Text.StartsWith("未提交成功") && receipts.For("DeepSeek", "session-a")!.IsWarning, "draft conflict is rejected with warning");
Check(ReplyResult.Code(new(false, Error: "提交结果待确认")) == ResultCode.SubmissionUnknown, "legacy unknown receipt classification");
Check(ReplyResult.Code(new(false, Error: "尚未核对到提交回执，请检查原客户端。不会自动重发，侧栏草稿已保留。")) == ResultCode.SubmissionUnknown, "codex timeout text with draft word is still unknown");
var codexTimeout = receipts.Begin("ChatGPT", "thread-a");
receipts.Complete("ChatGPT", "thread-a", codexTimeout, new(false, Error: "尚未核对到提交回执，请检查原客户端。不会自动重发，侧栏草稿已保留。", Code: nameof(ResultCode.SubmissionUnknown)));
Check(receipts.For("ChatGPT", "thread-a")!.Text.Contains("待确认"), "codex timeout receipt prompts confirmation");
Check(ReplyResult.Code(new(false, Error: "会话已变更；消息保留在原客户端草稿中")) == ResultCode.SourceChanged, "source change mentioning draft is not draft conflict");
Check(ReplyResult.Code(new(false, Error: "原客户端已有草稿", Code: nameof(ResultCode.SubmissionUnknown))) == ResultCode.SubmissionUnknown, "explicit code overrides fallback text");
Check(ReplyResult.Code(new(false, Code: "made-up-code")) == ResultCode.Rejected, "unknown wire code is not treated as success");
var settings = JsonSerializer.Deserialize<AppearanceSettings>("{}")!;
Check(settings.TextSize == AppearanceSettings.DefaultTextSize, "settings use unified default font size");
Check(settings.CornerRadius == AppearanceSettings.DefaultCornerRadius, "settings use unified default corner radius");
settings.TextSize = 1; Check(settings.TextSize == 12, "font floor"); settings.TextSize = 99; Check(settings.TextSize == 28, "font ceiling");
settings.TextSize = double.NaN; Check(settings.TextSize == AppearanceSettings.DefaultTextSize, "nonfinite setting is safe"); settings.TextSize = 24;
Check(JsonSerializer.Deserialize<AppearanceSettings>(JsonSerializer.Serialize(settings))!.TextSize == 24, "font size persists");
var root = Path.Combine(Path.GetTempPath(), "VitroHUD-log-tests-" + Guid.NewGuid().ToString("N"));
try
{
    var journal = new DiagnosticJournal(root, maxFileBytes: 1, maxFiles: 3, maxTotalBytes: 8192);
    var secret = "private-prompt sk-test-only-token https://example.invalid/?secret=abc C:\\Users\\private-name";
    var request = Guid.NewGuid().ToString("N");
    DiagnosticLog.Write(LogEvent.ProbeError, provider: secret, operation: secret, request: secret, source: secret, state: secret, exception: new InvalidOperationException(secret), sink: journal);
    var raw = string.Join("\n", Directory.GetFiles(root).Select(File.ReadAllText));
    Check(!raw.Contains(secret) && !raw.Contains("sk-test-only") && !raw.Contains("private-name"), "error, path, title, prompt and credential text are never stored");
    Check(raw.Contains("InvalidOperationException") && raw.Contains("HResult"), "safe exception metadata retained");
    DiagnosticLog.Write(LogEvent.ConnectionState, "Antigravity", "read", ResultCode.Accepted, state: "observed", sink: journal);
    Check(journal.Recent().Contains("observed"), "model-only connection state retained in diagnostics");
    DiagnosticLog.Write(LogEvent.RequestStarted, "DeepSeek", "send", request: request, sink: journal);
    DiagnosticLog.Write(LogEvent.SendAcknowledged, "DeepSeek", "send", ResultCode.Accepted, request, sink: journal);
    Check(journal.Recent().Contains(request), "request correlation survives viewer formatting");
    var old = Directory.GetFiles(root).First(); File.SetLastWriteTimeUtc(old, DateTime.UtcNow.AddDays(-9));
    for (var i = 0; i < 10; i++) DiagnosticLog.Write(LogEvent.RequestFinished, "DeepSeek", "send", ResultCode.Accepted, request, sink: journal);
    Check(Directory.GetFiles(root, "vitrohud-*.jsonl").Length <= 3, "file rotation is bounded");
    Check(!File.Exists(old), "expired files removed");
    var sameTickRoot = Path.Combine(root, "same-tick");
    var sameTickJournal = new DiagnosticJournal(sameTickRoot, maxFileBytes: 1, maxFiles: 3, maxTotalBytes: 8192);
    var fixedTick = DateTime.UtcNow;
    for (var i = 0; i < 8; i++)
    {
        DiagnosticLog.Write(LogEvent.RequestFinished, "DeepSeek", "send", ResultCode.Accepted, request, sink: sameTickJournal);
        var rotated = Directory.GetFiles(sameTickRoot, "vitrohud-*.jsonl");
        Check(rotated.Length <= 3, "same-timestamp rotation stays bounded");
        foreach (var path in rotated) File.SetLastWriteTimeUtc(path, fixedTick);
    }
    Check(Directory.GetFiles(sameTickRoot, "vitrohud-*.jsonl").Length <= 3, "same-timestamp rotation stays bounded");
    var zip = Path.Combine(root, "export.zip"); journal.Export(zip);
    using var archive = ZipFile.OpenRead(zip);
    Check(archive.Entries.Any(e => e.Name == "README.txt") && archive.Entries.Any(e => e.Name.EndsWith(".jsonl")), "diagnostic export is usable");
    Check(archive.Entries.All(e => !e.FullName.Contains("..") && !Path.IsPathRooted(e.FullName)), "export contains only local log basenames");
    Check(!new DiagnosticJournal(root).SourceTag("session-a").Equals(journal.SourceTag("session-a")), "source identifiers are salted per run");
    var activeLog = Directory.GetFiles(root, "vitrohud-*.jsonl").First();
    using (var writerLock = new FileStream(activeLog, FileMode.Open, FileAccess.Write, FileShare.ReadWrite))
    {
        Check(journal.Recent().Contains(request), "recent logs remain readable while another process holds write share");
    }
    var trailingRoot = Path.Combine(root, "trailing") + Path.DirectorySeparatorChar;
    var trailingJournal = new DiagnosticJournal(trailingRoot, maxFileBytes: 1, maxFiles: 2, maxTotalBytes: 8192);
    DiagnosticLog.Write(LogEvent.AppStarted, sink: trailingJournal);
    var expiredTrailing = Directory.GetFiles(trailingRoot, "vitrohud-*.jsonl").First();
    File.SetLastWriteTimeUtc(expiredTrailing, DateTime.UtcNow.AddDays(-9));
    for (var i = 0; i < 4; i++) DiagnosticLog.Write(LogEvent.AppStopped, sink: trailingJournal);
    Check(!File.Exists(expiredTrailing), "trailing separator root still trims expired logs");
    var blocked = Path.Combine(root, "not-a-folder"); File.WriteAllText(blocked, "fixture");
    DiagnosticLog.Write(LogEvent.AppError, sink: new DiagnosticJournal(blocked));
    Check(true, "log I/O failure cannot crash the operation");
}
finally { Directory.Delete(root, true); }
Console.WriteLine($"Diagnostics, submission receipt and text setting checks passed: {count}");
