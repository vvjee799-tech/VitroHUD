using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace VitroHUD.Desktop;

public sealed partial class MainWindow
{
    private sealed record ClientRow(Button Button, TextBlock Model, TextBlock Status, TextBlock Value, Border Meter);
    private readonly Dictionary<string, ClientRow> clientRows = [];
    private readonly Dictionary<string, SourceSnapshot> clientReadouts = [];
    private readonly Dictionary<string, DateTimeOffset> nextOverview = [];
    private readonly Brush menuText = Solid(0xFF283B2D);
    private readonly Brush menuSecondary = Solid(0xFF566658);
    private readonly Brush menuAccent = Solid(0xFF4F805F);
    private readonly Brush menuWarning = Solid(0xFF875624);
    private readonly Brush menuSelected = Solid(0xFFE1EBDB);
    private readonly Brush menuTrack = Solid(0xFFCCDAC9);
    private long modelMenuSequence;
    private bool choosingModel;

    private static Brush Solid(uint rgba) => new SolidColorBrush(Color.FromArgb((byte)(rgba >> 24), (byte)(rgba >> 16), (byte)(rgba >> 8), (byte)rgba));

    private SourceSnapshot? CurrentReadout(string provider)
    {
        return clientReadouts.TryGetValue(provider, out var source) && DateTimeOffset.UtcNow - source.ObservedAt < TimeSpan.FromSeconds(24)
            ? source : null;
    }

    private static ModelQuota? MatchingQuota(SourceSnapshot? source) => source is { ModelId.Length: > 0, Quota: { } quota }
        && source.Status is "connected" or "connected-background" or "observed" or "unrecognized"
        && quota.Matches(source.ModelId, DateTimeOffset.UtcNow) ? quota : null;
    private static bool IsLow(ModelQuota? quota) => quota?.Remaining <= 20;
    private static string QuotaLabel(ModelQuota? quota) => quota is { } value
        ? (value.Remaining is > 0 and < 1 ? "<1%" : $"{Math.Floor(value.Remaining):0}%") : "未读取";
    private static string ConnectionLabel(SourceSnapshot? source) => source?.Status switch
    {
        "connected" or "connected-background" => "已连接",
        "observed" => "已读模型",
        "unrecognized" => "已识别窗口",
        "paused" => "已暂停",
        SourceSnapshot.WaitingForCodexThread => "等待绑定会话",
        "client-error" or "upstream-error" => "客户端异常",
        _ => "未读取"
    };

    private static string QuotaDetail(ModelQuota quota) => quota.Source + " · " + quota.ObservedAt.ToLocalTime().ToString("HH:mm")
        + (quota.ResetsAt is { } reset ? $" · {reset.ToLocalTime():MM/dd HH:mm} 重置" : "");

    private void SetReadout(string provider, SourceSnapshot? source)
    {
        if (source?.Provider == provider) clientReadouts[provider] = source;
        else clientReadouts.Remove(provider);
        UpdateClientHandle();
    }

    private void UpdateClientHandle()
    {
        UpdateEntryLabels(clientEntry);
        if (clientFlyout != null) UpdateClientRows();
    }

    private void UpdateEntryLabels(HudEntry entry)
    {
        if (entry.Model)
        {
            foreach (var label in new[] { ModelText, entry.Caption, entry.FloatingCaption })
            {
                if (label == null) continue;
                label.Inlines.Clear();
                label.Inlines.Add(new Run { Text = modelTitle });
                if (modelEffort.Length > 0)
                    label.Inlines.Add(new Run { Text = " · " + modelEffort, Foreground = (Brush)Root.Resources["SecondaryTextBrush"] });
            }
            foreach (var button in new[] { ModelButton, entry.Button, entry.Floating?.Button })
            {
                if (button == null) continue;
                AutomationProperties.SetName(button, "模型与推理等级，" + modelLabel);
                AutomationProperties.SetHelpText(button, "单击打开模型菜单。按住可自由拖动，或按 Ctrl 加左右键吸附。");
                ToolTipService.SetToolTip(button, modelLabel);
            }
            return;
        }

        var source = CurrentReadout(settings.Provider);
        var quota = MatchingQuota(source);
        var low = IsLow(quota);
        var value = QuotaLabel(quota);
        foreach (var text in new[] { entry.Value, entry.FloatingValue })
        {
            if (text == null) continue;
            text.Text = value;
            text.FontSize = quota == null ? 11 : 15;
            text.Foreground = (Brush)Root.Resources[low ? "WarningTextBrush" : "MainTextBrush"];
        }
        foreach (var meter in new[] { entry.Meter, entry.FloatingMeter })
        {
            if (meter == null) continue;
            meter.Width = 30 * (quota?.Remaining ?? 0) / 100;
            meter.Background = (Brush)Root.Resources[low ? "WarningTextBrush" : "AccentTextBrush"];
        }
        var full = $"{Clients.Name(settings.Provider)} · 剩余额度 {value}" + (low ? " · 额度偏低" : "");
        foreach (var button in new[] { entry.Button, entry.Floating?.Button })
        {
            if (button == null) continue;
            AutomationProperties.SetName(button, "切换客户端，" + full);
            AutomationProperties.SetHelpText(button, "单击比较各客户端的模型额度。按住可自由拖动，或按 Ctrl 加左右键吸附。");
            ToolTipService.SetToolTip(button, full + (quota == null ? "" : "\n" + QuotaDetail(quota)));
        }
    }

    private Flyout MakeEntryFlyout(StackPanel content, FlyoutPlacementMode placement)
    {
        content.RequestedTheme = ElementTheme.Light;
        var style = new Style(typeof(FlyoutPresenter));
        style.Setters.Add(new Setter(Control.BackgroundProperty, Solid(0xFFF6F8F1)));
        style.Setters.Add(new Setter(Control.BorderBrushProperty, Solid(0xFFAEBDAB)));
        style.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));
        style.Setters.Add(new Setter(Control.CornerRadiusProperty, new CornerRadius(16)));
        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(10)));
        return new() { Content = content, Placement = placement, FlyoutPresenterStyle = style, ShouldConstrainToRootBounds = false };
    }

    private TextBlock MenuHeading(string title) => new()
    {
        Text = title, Foreground = menuText, FontSize = 16, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Margin = new Thickness(7, 4, 7, 6)
    };

    private Button MenuButton(object content) => new()
    {
        Content = content, Foreground = menuText, Background = clearEntryFace, BorderThickness = new Thickness(0),
        HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
        CornerRadius = new CornerRadius(9), Padding = new Thickness(9, 8, 9, 8)
    };

    private void ShowClientMenu()
    {
        if (!EntriesVisible || pressedEntry != null) return;
        HideEntryMenus();
        clientRows.Clear();
        var list = new StackPanel { Spacing = 3, Width = 302, Children = { MenuHeading("切换客户端") } };
        foreach (var provider in Clients.All)
        {
            var (glyph, foreground, mark) = provider switch
            {
                "Claude" => ("\uE735", 0xFF96593Du, 0xFFF1DFD2u),
                "DeepSeek" => ("\uE774", 0xFF426582u, 0xFFDFE8EDu),
                "Antigravity" => ("\uE945", 0xFF475F93u, 0xFFE0E5F4u),
                _ => ("\uE8BD", 0xFF385541u, 0xFFE1E8DEu)
            };
            var row = new Grid { ColumnSpacing = 10 };
            row.ColumnDefinitions.Add(new() { Width = new GridLength(32) });
            row.ColumnDefinitions.Add(new());
            row.ColumnDefinitions.Add(new() { Width = new GridLength(53) });
            row.Children.Add(new Border { Width = 32, Height = 32, VerticalAlignment = VerticalAlignment.Center,
                CornerRadius = new CornerRadius(10), Background = Solid(mark),
                Child = new FontIcon { Glyph = glyph, FontSize = 15, Foreground = Solid(foreground), FontFamily = new FontFamily("Segoe Fluent Icons") } });
            var name = new TextBlock { Text = Clients.Name(provider), FontSize = 14, Foreground = menuText, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold };
            var model = new TextBlock { FontSize = 11, Foreground = menuSecondary, TextTrimming = TextTrimming.CharacterEllipsis };
            var status = new TextBlock { FontSize = 11, Foreground = menuSecondary };
            var info = new StackPanel { Spacing = 2, Children = { name, model, status } };
            Grid.SetColumn(info, 1);
            row.Children.Add(info);
            var value = new TextBlock { FontSize = 13, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Right };
            var meter = new Border { Height = 3, CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Left };
            var amount = new StackPanel { Spacing = 5, VerticalAlignment = VerticalAlignment.Center, Children =
                { value, new Border { Height = 3, Background = menuTrack, CornerRadius = new CornerRadius(2), Child = meter } } };
            Grid.SetColumn(amount, 2);
            row.Children.Add(amount);
            var button = MenuButton(row);
            button.Tag = provider;
            button.Click += (s, e) => { clientFlyout?.Hide(); Provider_Click(s, e); };
            clientRows.Add(provider, new(button, model, status, value, meter));
            list.Children.Add(button);
        }
        var placement = clientEntry.Center.X < Sidebar.Width / 2 ? FlyoutPlacementMode.Right : FlyoutPlacementMode.Left;
        var flyout = MakeEntryFlyout(list, placement);
        clientFlyout = flyout;
        flyout.Closed += (_, _) => { if (clientFlyout == flyout) { clientFlyout = null; clientRows.Clear(); } };
        UpdateClientRows();
        flyout.ShowAt(EntryAnchor(clientEntry));
        _ = PollInactiveAsync();
    }

    private void UpdateClientRows()
    {
        foreach (var (provider, row) in clientRows)
        {
            var source = CurrentReadout(provider);
            var quota = MatchingQuota(source);
            var selected = provider == settings.Provider;
            var low = IsLow(quota);
            var model = source is { ModelId.Length: > 0 } ? source.ModelId : "模型未读取";
            row.Model.Text = model;
            row.Status.Text = ConnectionLabel(source) + (selected ? " · 当前" : "") + (low ? " · 额度偏低" : "");
            row.Status.Foreground = low ? menuWarning : menuSecondary;
            row.Button.Background = selected ? menuSelected : clearEntryFace;
            row.Value.Text = QuotaLabel(quota);
            row.Value.Foreground = low ? menuWarning : quota == null ? menuSecondary : menuAccent;
            row.Meter.Width = 53 * (quota?.Remaining ?? 0) / 100;
            row.Meter.Background = low ? menuWarning : menuAccent;
            AutomationProperties.SetName(row.Button, $"{Clients.Name(provider)}，{model}，{row.Status.Text}，剩余额度 {row.Value.Text}");
            ToolTipService.SetToolTip(row.Button, quota != null ? QuotaDetail(quota) : source?.Detail ?? "未读取");
        }
    }

    private void HideEntryMenus()
    {
        modelMenuSequence++;
        modelFlyout?.Hide();
        clientFlyout?.Hide();
        Root.ContextFlyout?.Hide();
    }

    private async void OpenModelMenu()
    {
        if (!EntriesVisible || pressedEntry != null || choosingModel || dialogOpen) return;
        HideEntryMenus();
        if (snapshot is not { Capabilities.CanSelectModel: true } source)
        {
            ShowModelChoices([], null, null, "请在原客户端选择模型与推理等级。");
            return;
        }
        var sequence = modelMenuSequence;
        var broker = Broker;
        NativeWindow.Topmost(hwnd, true);
        var reply = await broker.RequestAsync(new("model-menu", source.SourceKey));
        if (sequence != modelMenuSequence || !SameModelSource(source))
        {
            NativeWindow.Topmost(hwnd, settings.AlwaysOnTop || collapsed);
            return;
        }
        if (reply.Snapshot is { } next && next.SourceKey == source.SourceKey && next.Provider == source.Provider)
            SetReadout(source.Provider, next);
        ShowModelChoices(reply.Choices ?? [], source, broker, reply.Error);
    }

    private bool SameModelSource(SourceSnapshot source) => EntriesVisible && source.SourceKey == snapshot?.SourceKey && settings.Provider == source.Provider;

    private void ShowModelChoices(List<string> choices, SourceSnapshot? source, BrokerClient? broker, string notice = "", List<string>? path = null)
    {
        if (!EntriesVisible || source != null && !SameModelSource(source)) return;
        modelFlyout?.Hide();
        var panel = new StackPanel { Spacing = 3, Width = 272, Children = { MenuHeading(path?.LastOrDefault()?.TrimEnd(' ', '▸') ?? "模型与推理等级") } };
        if (choices.Count == 0)
            panel.Children.Add(new TextBlock { Text = string.IsNullOrWhiteSpace(notice) ? "未读取可选项，请在原客户端查看。" : notice,
                Foreground = menuSecondary, FontSize = 12, Margin = new Thickness(8, 2, 8, 6), TextWrapping = TextWrapping.Wrap });
        var flyout = MakeEntryFlyout(panel, FlyoutPlacementMode.TopEdgeAlignedLeft);
        modelFlyout = flyout;
        flyout.Closed += (_, _) =>
        {
            if (modelFlyout != flyout) return;
            modelFlyout = null;
            NativeWindow.Topmost(hwnd, settings.AlwaysOnTop || collapsed);
            glass.Sync();
        };
        foreach (var value in choices)
        {
            var item = MenuButton(new TextBlock { Text = value, Foreground = menuText, TextWrapping = TextWrapping.Wrap });
            item.Click += async (_, _) =>
            {
                if (source == null || broker == null || !SameModelSource(source) || choosingModel) return;
                flyout.Hide();
                await ChooseModelAsync(source, broker, value, path);
            };
            panel.Children.Add(item);
        }
        if (modelEntry.Position.Dock != EntryDock.Home)
        {
            var home = MenuButton(new TextBlock { Text = "入口归位", Foreground = menuAccent });
            home.Click += (_, _) => ReturnModelHome();
            panel.Children.Add(home);
        }
        if (modelEntry.IsOutside) modelEntry.Floating?.Activate();
        else { Activate(); NativeWindow.SetForegroundWindow(hwnd); }
        flyout.ShowAt(EntryAnchor(modelEntry));
    }

    private async Task ChooseModelAsync(SourceSnapshot source, BrokerClient broker, string value, List<string>? path)
    {
        var sequence = modelMenuSequence;
        choosingModel = true;
        if (CurrentReadout(source.Provider) is { } readout) SetReadout(source.Provider, readout with { Quota = null });
        NativeWindow.Topmost(hwnd, true);
        try
        {
            var result = await broker.RequestAsync(new("choose-model", source.SourceKey, Value: value, MenuPath: path));
            if (!SameModelSource(source) || sequence != modelMenuSequence) return;
            if (result.Choices?.Count > 0) ShowModelChoices(result.Choices, source, broker, path: [.. path ?? [], value]);
            else
            {
                if (!result.Ok) ShowNotice(result.Error, InfoBarSeverity.Warning);
                var verified = await broker.RequestAsync(new("read", source.SourceKey));
                if (SameModelSource(source)) await PollAsync(verified, verifiedRead: true);
            }
        }
        finally
        {
            choosingModel = false;
            if (modelFlyout == null) NativeWindow.Topmost(hwnd, settings.AlwaysOnTop || collapsed);
        }
    }
}
