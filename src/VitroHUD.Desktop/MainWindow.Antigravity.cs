using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace VitroHUD.Desktop;

public sealed partial class MainWindow
{
    private async Task SelectAntigravityConversationAsync()
    {
        const string provider = "Antigravity";
        var broker = BrokerFor(provider);
        var listing = await broker.RequestAsync(new("list-antigravity"));
        if (!ready || settings.Provider != provider) return;
        if (!listing.Ok)
        {
            ShowNotice(listing.Error, InfoBarSeverity.Warning);
            return;
        }

        var choices = listing.Conversations ?? [];
        var selection = new ListView { MaxHeight = 300, MinWidth = 300, SelectionMode = ListViewSelectionMode.Single };
        foreach (var conversation in choices)
        {
            var label = new TextBlock
            {
                Text = conversation.UpdatedAt.ToLocalTime().ToString("MM-dd HH:mm") + "  " + conversation.Preview,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            selection.Items.Add(new ListViewItem { Content = label, Tag = conversation.Id });
        }
        var instructions = new TextBlock
        {
            Text = choices.Count > 0 ? "按最后更新时间和首条消息选择原会话。要发送消息，请同时打开该会话里的 VitroHUD 插件。" : "还没有可读取的本地会话。请先在 Antigravity 中使用一段会话。",
            TextWrapping = TextWrapping.Wrap
        };
        var content = new StackPanel { Spacing = 10 };
        content.Children.Add(instructions);
        if (choices.Count > 0) content.Children.Add(selection);
        var dialog = new ContentDialog
        {
            XamlRoot = Root.XamlRoot, Title = "连接 Antigravity 原会话", Content = content,
            PrimaryButtonText = "读取会话", IsPrimaryButtonEnabled = false, CloseButtonText = "返回",
            SecondaryButtonText = snapshot?.SourceKey.StartsWith("antigravity:", StringComparison.Ordinal) == true ? "断开会话" : ""
        };
        selection.SelectionChanged += (_, _) => dialog.IsPrimaryButtonEnabled = selection.SelectedItem != null;
        var choice = await ShowDialogAsync(dialog);
        if (!ready || settings.Provider != provider || choice == ContentDialogResult.None) return;

        var reply = choice == ContentDialogResult.Secondary
            ? await broker.RequestAsync(new("disconnect-antigravity"))
            : await broker.RequestAsync(new("connect-antigravity", Value: (string)((ListViewItem)selection.SelectedItem).Tag));
        if (!ready || settings.Provider != provider) return;
        if (!reply.Ok)
        {
            ShowNotice(reply.Error, InfoBarSeverity.Warning);
            return;
        }
        pinned = false;
        pinnedKey = "";
        PinButton.IsChecked = false;
        latest.Remove(provider);
        lastDigest = "";
        await PollAsync(reply, verifiedRead: true);
    }
}
