using System.IO;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace VitroHUD.Desktop;

public sealed partial class MainWindow
{
    private int codexBindingRevision;

    private async Task SelectCodexThreadAsync()
    {
        const string provider = "ChatGPT";
        var hasBinding = File.Exists(AppPaths.FilePath("chatgpt-connection.json"));
        var target = new TextBox
        {
            Header = "Codex 会话 ID 或链接",
            PlaceholderText = "codex://threads/…"
        };
        var dialog = new ContentDialog
        {
            Title = hasBinding ? "更换绑定的 Codex 会话" : "连接 Codex 原会话",
            Content = new StackPanel
            {
                Spacing = 12,
                Children =
                {
                    new TextBlock
                    {
                        Text = "请在原客户端打开目标会话，再粘贴会话 ID 或链接。验证成功后将绑定这段会话。",
                        TextWrapping = TextWrapping.Wrap
                    },
                    target
                }
            },
            PrimaryButtonText = "验证并绑定",
            DefaultButton = ContentDialogButton.Primary,
            IsPrimaryButtonEnabled = false,
            SecondaryButtonText = hasBinding ? "断开会话" : "启动后台模式",
            CloseButtonText = "取消"
        };
        dialog.Resources["ContentDialogMaxWidth"] = Math.Clamp(ExpandedContent.ActualWidth - 2 * EntryLayout.Gutter - 24, 320, 440);
        target.TextChanged += (_, _) => dialog.IsPrimaryButtonEnabled = !string.IsNullOrWhiteSpace(target.Text);

        var choice = await ShowDialogAsync(dialog);
        if (!ready || settings.Provider != provider || choice == ContentDialogResult.None) return;
        if (choice == ContentDialogResult.Secondary && !hasBinding)
        {
            await LaunchBackgroundClientAsync(provider);
            return;
        }

        var request = choice == ContentDialogResult.Primary
            ? new BridgeRequest("connect-thread", Value: target.Text)
            : new BridgeRequest("disconnect-thread");
        var broker = BrokerFor(provider);
        var reply = await broker.RequestAsync(request);
        if (!reply.Ok)
        {
            if (ready && settings.Provider == provider) ShowNotice(reply.Error, InfoBarSeverity.Warning);
            return;
        }

        codexBindingRevision++;
        latest.Remove(provider);
        if (!ready || settings.Provider != provider) return;

        pinned = false;
        pinnedKey = "";
        PinButton.IsChecked = false;
        lastDigest = "";
        if (reply.Snapshot == null)
        {
            reply = await broker.RequestAsync(new("read"));
            if (!ready || settings.Provider != provider) return;
        }
        await PollAsync(reply, verifiedRead: true);
    }
}
