using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace VitroHUD.Desktop;

public sealed partial class MainWindow
{
    private Microsoft.UI.Xaml.Controls.Primitives.FlyoutBase? appearanceContextFlyout;
    private static bool IsContentPart(MessagePart part) => part.Kind is not ("timing" or "reasoning-status" or "activity" or "context");
    private void PureModeHotspot_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        e.Handled = true;
        TogglePureMode();
    }
    private void PureMode_Click(object sender, RoutedEventArgs e) => TogglePureMode();
    private void TogglePureMode()
    {
        if (!ready || collapsed || compactAnimating) return;
        HideEntryMenus(); CancelClientGesture(); StopEntryMotion();
        settings.PureMode = !settings.PureMode;
        ApplyPureMode(); ScheduleSave();
    }

    private void UpdateNoticeVisibility() =>
        Notice.Visibility = !settings.PureMode || (Notice.IsOpen && Notice.Severity == InfoBarSeverity.Warning)
            ? Visibility.Visible
            : Visibility.Collapsed;

    private void ApplyPureMode()
    {
        var pure = settings.PureMode;
        appearanceContextFlyout ??= Root.ContextFlyout;
        Root.ContextFlyout = pure ? null : appearanceContextFlyout;
        HeaderSection.Visibility = ComposerToolbar.Visibility = pure ? Visibility.Collapsed : Visibility.Visible;
        ComposerDivider.Visibility = pure ? Visibility.Collapsed : Visibility.Visible;
        UpdateNoticeVisibility();
        SendButton.Visibility = pure ? Visibility.Collapsed : Visibility.Visible;
        SendColumn.Width = pure ? new GridLength(0) : new GridLength(35);
        ComposerGrid.ColumnSpacing = pure ? 0 : 8;
        ComposerShell.Padding = pure ? new Thickness(13, 6, 13, 6) : new Thickness(13, 6, 6, 6);
        Composer.PlaceholderText = pure ? "" : "继续这段对话…";
        ConversationScroll.VerticalScrollBarVisibility = pure ? ScrollBarVisibility.Hidden : ScrollBarVisibility.Auto;
        ConversationScroll.Padding = pure ? new Thickness(3, 12, 3, 16) : new Thickness(3, 18, 3, 16);
        WindowDragHandle.SetPureMode(pure);
        // Keep the same input control and draft; only presentation changes.
        if (pure) NewContentButton.Visibility = EmptyState.Visibility = Visibility.Collapsed;
        else EmptyState.Visibility = snapshot?.Messages.Count is > 0 ? Visibility.Collapsed : Visibility.Visible;
        UpdateModeChrome(); RenderSubmissionReceipt();
        LayoutClientHandle();
        if (snapshot != null) RenderMessages(snapshot);
        SyncWindowGeometry();
    }

    private void UpdateModeChrome()
    {
        var expanded = !collapsed && !compactAnimating;
        PureModeHotspot.Visibility = WindowDragHandle.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
        ClientHandleLayer.Visibility = expanded && !settings.PureMode ? Visibility.Visible : Visibility.Collapsed;
        if (!expanded || settings.PureMode) HideFloatingEntries();
    }
}
