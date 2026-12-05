using System.Text.Json;
using System.Security.Cryptography;
using System.Text;

namespace VitroHUD;

public static class Wire
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = false };
    public static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)))[..24];
}

public sealed record FormattedInline(string Text, bool Bold = false, bool Italic = false, bool Code = false, string? Link = null);
public sealed record FormattedBlock(string Kind, string Text, List<FormattedInline>? Inlines = null, int Level = 0, string? Language = null, string? Marker = null);
public sealed record MessagePart(string Kind, string Text, List<FormattedBlock>? Blocks = null);
public sealed record MessageBlock(string Id, string Role, string Text, List<MessagePart>? Parts = null);
public sealed record SourceCapabilities(bool CanRead = false, bool CanSend = false, bool CanStop = false, bool CanSelectModel = false);
public sealed record ModelQuota(string Model, double Remaining, string Source, DateTimeOffset ObservedAt, DateTimeOffset? ResetsAt = null)
{
    public bool Matches(string model, DateTimeOffset now) =>
        string.Equals(Model, model, StringComparison.OrdinalIgnoreCase) && Remaining is >= 0 and <= 100
        && ObservedAt <= now.AddSeconds(15) && now - ObservedAt <= TimeSpan.FromMinutes(10)
        && (ResetsAt == null || ResetsAt > now);
}

internal static class Clients
{
    internal static readonly string[] All = ["ChatGPT", "Claude", "DeepSeek", "Antigravity"];
    internal const string UnknownModel = "由客户端控制";
    internal static string Name(string provider) => provider switch
    {
        "ChatGPT" => "ChatGPT / Codex",
        "Claude" => "Claude Code",
        "DeepSeek" => "DeepSeek Harness",
        "Antigravity" => "Google Antigravity",
        _ => provider
    };
}

public sealed record SourceSnapshot
{
    internal const string WaitingForCodexThread = "waiting-codex-thread";
    public string Provider { get; init; } = "ChatGPT";
    public string Status { get; init; } = "disconnected";
    public string Detail { get; init; } = "等待官方客户端";
    public string SourceKey { get; init; } = "";
    public long WindowHandle { get; init; }
    public string Title { get; init; } = "";
    public string Model { get; init; } = Clients.UnknownModel;
    public string ModelId { get; init; } = "";
    public string Effort { get; init; } = "";
    public ModelQuota? Quota { get; init; }
    public string Draft { get; init; } = "";
    public bool IsGenerating { get; init; }
    public bool Partial { get; init; }
    public bool BackgroundConnected { get; init; }
    public bool ClientMinimized { get; init; }
    public SourceCapabilities Capabilities { get; init; } = new();
    public List<MessageBlock> Messages { get; init; } = [];
    public DateTimeOffset ObservedAt { get; init; } = DateTimeOffset.UtcNow;
}
public sealed record BridgeRequest(string Op, string SourceKey = "", string Text = "", string Value = "", bool AllowForegroundInput = false, long OriginWindow = 0, List<string>? MenuPath = null, string TraceId = "");
public sealed record ConversationChoice(string Id, string Preview, DateTimeOffset UpdatedAt);
public sealed record BridgeReply(bool Ok, SourceSnapshot? Snapshot = null, string Error = "", List<string>? Choices = null, string Code = "", List<ConversationChoice>? Conversations = null);

public sealed class AppearanceSettings
{
    public bool PureMode { get; set; }
    public const double DefaultTextSize = 17;
    private double textSize = DefaultTextSize;
    public double TextSize { get => textSize; set => textSize = double.IsFinite(value) ? Math.Clamp(value, 12, 28) : DefaultTextSize; }
    public const double DefaultCornerRadius = 22;
    private double cornerRadius = DefaultCornerRadius;
    public double Transparency { get; set; } = 70;
    public double Frosting { get; set; } = 45;
    public double EdgeHighlight { get; set; } = 60;
    public double CornerRadius
    {
        get => cornerRadius;
        set => cornerRadius = double.IsFinite(value) ? Math.Clamp(value, 0, 80) : DefaultCornerRadius;
    }
    public bool AlwaysOnTop { get; set; }
    public bool AllowForegroundInput { get; set; }
    public string Provider { get; set; } = "ChatGPT";
    public int Width { get; set; } = 434;
    public int Height { get; set; } = 752;
    public int? X { get; set; }
    public int? Y { get; set; }
    public int? CompactWidgetX { get; set; }
    public int? CompactWidgetY { get; set; }
    public int ClientHandleDock { get; set; } = 1;
    public double ClientHandleX { get; set; } = 1;
    public double ClientHandleY { get; set; } = .46;
    public EntryPosition? ClientEntry { get; set; }
    public EntryPosition ModelEntry { get; set; } = new(EntryDock.Home);
}

public enum EntryDock { Home, Left, Right, Free }
public sealed record EntryPosition(EntryDock Dock, double Along = .44, int ScreenX = 0, int ScreenY = 0);
