using System.Text.RegularExpressions;
using System.Windows.Automation;
using System.Runtime.InteropServices;
using VitroHUD;
using VitroHUD.Probe;

internal static partial class Program
{
    private static bool Visible(AutomationElement element)
    {
        try { return !element.Current.IsOffscreen; }
        catch (ElementNotAvailableException) { return false; }
    }

    private static ModelQuota? ReadVisibleModelQuota(IEnumerable<AutomationElement> elements, string model)
    {
        if (model.Length == 0) return null;
        try { return ReadModelQuotaRows(elements, model); }
        catch (Exception ex) when (ex is ElementNotAvailableException or InvalidOperationException or COMException) { return null; }
    }

    private static ModelQuota? ReadModelQuotaRows(IEnumerable<AutomationElement> elements, string model)
    {
        var now = DateTimeOffset.UtcNow;
        var quotas = new List<ModelQuota>();
        foreach (var area in elements.Where(e => (Type(e, ControlType.Group) || Type(e, ControlType.Pane) || Type(e, ControlType.List) || Type(e, ControlType.Table))
            && Name(e).Trim() is "Model Quota" or "Model quota" or "Model quotas" or "模型额度" or "模型配额" or "Models & Quota" && Visible(e)).Take(4))
        {
            var children = Walk(area, 180, 7);
            foreach (var label in children.Where(e => Type(e, ControlType.Text) && string.Equals(Name(e).Trim(), model, StringComparison.OrdinalIgnoreCase) && Visible(e)))
            {
                var row = Walker.GetParent(label);
                for (var level = 0; row != null && !row.Equals(area) && level < 2; level++, row = Walker.GetParent(row))
                {
                    var fields = Walk(row, 30, 3).Where(e => (Type(e, ControlType.Text) || Type(e, ControlType.ProgressBar)) && Visible(e))
                        .Select(e => Name(e).Trim()).Where(name => name.Length is > 0 and <= 120).ToList();
                    if (fields.Any(field => AntigravityModelLabel().IsMatch(field) && !string.Equals(field, model, StringComparison.OrdinalIgnoreCase))) break;
                    if (ModelQuotaReader.VisibleRow(model, fields, now) is not { } quota) continue;
                    quotas.Add(quota);
                    break;
                }
            }
        }
        return quotas.OrderBy(q => q.Remaining).FirstOrDefault();
    }

    [GeneratedRegex(@"^(?:Gemini|Claude|GPT|DeepSeek)(?:[ -][\p{L}\p{N}][\p{L}\p{N}. ()+_/-]*)$", RegexOptions.IgnoreCase)]
    private static partial Regex AntigravityModelLabel();

    private static SourceSnapshot ReadAntigravity()
    {
        var windows = Windows().Where(window => !IsIconic(window.Current.NativeWindowHandle)).ToList();
        if (windows.Count != 1)
            return new() { Provider = "Antigravity", Detail = windows.Count == 0 ? "请打开 Google Antigravity 中的一段会话" : "检测到多个窗口 · 当前模型未读取" };
        var window = windows[0];
        var elements = Walk(window, 2400);
        var models = elements.Where(e => (Type(e, ControlType.Button) || Type(e, ControlType.ComboBox)) && Visible(e))
            .Select(e => ModelQuotaReader.ParseModel(Name(e)))
            .Where(value => AntigravityModelLabel().IsMatch(value.Model)).Distinct().Take(2).ToArray();
        var (model, effort) = models.Length == 1 ? models[0] : ("", "");
        // Antigravity exposes a model selector on some views. A recognized
        // window or selector alone cannot establish a writable conversation.
        return new()
        {
            Provider = "Antigravity", WindowHandle = window.Current.NativeWindowHandle,
            Status = model.Length == 0 ? "unrecognized" : "observed",
            Detail = model.Length == 0 ? "已识别 Google Antigravity 窗口 · 等待读取当前模型" : "已读取原客户端模型 · 会话尚未绑定",
            Model = model.Length == 0 ? Clients.UnknownModel : model + (effort.Length == 0 ? "" : " " + effort),
            ModelId = model, Effort = effort, Quota = ReadVisibleModelQuota(elements, model)
        };
    }

    private static bool ModelQuotaChecks()
    {
        var (model, effort) = ModelQuotaReader.ParseModel("Select model, current: Gemini 2.5 Pro Extra High");
        if (model != "Gemini 2.5 Pro" || effort != "Extra High" || !AntigravityModelLabel().IsMatch(model)) return false;
        var (zhModel, zhEffort) = ModelQuotaReader.ParseModel("GPT-6.2 Sol 轻度");
        if (zhModel != "GPT-6.2 Sol" || zhEffort != "轻度") return false;

        var now = DateTimeOffset.UtcNow;
        var quota = ModelQuotaReader.VisibleRow("Gemini 2.5 Flash", ["Gemini 2.5 Flash", "87% used"], now);
        if (quota?.Remaining != 13 || quota.Matches("Gemini 2.5 Pro", now)
            || quota.Matches("Gemini 2.5 Flash", now.AddMinutes(11))
            || ModelQuotaReader.VisibleRow("Gemini 2.5 Pro", ["Gemini 2.5 Flash", "87% used"], now) != null
            || ModelQuotaReader.VisibleRow("Gemini 2.5 Flash", ["Gemini 2.5 Flash", "100% context"], now) != null) return false;

        var turn = """{"type":"turn_context","payload":{"model":"gpt-test-a"}}""";
        var rateEvent = System.Text.Json.JsonSerializer.Serialize(new
        {
            type = "event_msg", timestamp = now.ToString("O"),
            payload = new
            {
                type = "token_count",
                rate_limits = new
                {
                    limit_id = "codex",
                    primary = new { used_percent = 26, window_minutes = 300, resets_at = now.AddHours(2).ToUnixTimeSeconds() },
                    secondary = new { used_percent = 95, window_minutes = 10080, resets_at = now.AddDays(2).ToUnixTimeSeconds() }
                }
            }
        });
        var changed = """{"type":"turn_context","payload":{"model":"gpt-test-b"}}""";
        return CodexQuotaReader.FromEvents([turn, rateEvent], "gpt-test-a", now)?.Remaining == 5
            && CodexQuotaReader.FromEvents([rateEvent], "gpt-test-a", now) == null
            && CodexQuotaReader.FromEvents([turn, rateEvent, changed], "gpt-test-a", now) == null
            && CodexQuotaReader.FromEvents([turn, rateEvent, changed], "gpt-test-b", now) == null;
    }
}
