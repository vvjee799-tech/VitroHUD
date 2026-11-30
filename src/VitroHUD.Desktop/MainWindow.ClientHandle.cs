using System.Diagnostics;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.Graphics;
using Windows.System;
using Windows.UI.Core;
using Windows.UI.ViewManagement;
using ShapePath = Microsoft.UI.Xaml.Shapes.Path;

namespace VitroHUD.Desktop;

public sealed partial class MainWindow
{
    private sealed class HudEntry(EntrySize size, bool model, EntryPosition position, ClientHandleButton button)
    {
        internal EntrySize Size { get; } = size;
        internal bool Model { get; } = model;
        internal EntryPosition Position = position;
        internal ClientHandleButton Button { get; } = button;
        internal ClientDragPreview? Floating;
        internal GlassPoint Center;
        internal TextBlock? Caption;
        internal TextBlock? Value;
        internal Border? Meter;
        internal TextBlock? FloatingCaption;
        internal TextBlock? FloatingValue;
        internal Border? FloatingMeter;
        internal bool IsOutside;
    }

    private readonly UISettings motionSettings = new();
    private readonly EntryDrag entryDrag = new();
    private readonly SolidColorBrush silhouetteRim = new();
    private HudEntry clientEntry = null!, modelEntry = null!;
    private HudEntry? pressedEntry, settlingEntry;
    private ClientHandleButton? captureButton;
    private uint entryPointer;
    private GlassPoint dragCenter, settleFrom;
    private long settleStarted;
    private IReadOnlyList<IReadOnlyList<GlassPoint>>? shellContours;
    private List<EntryContour> currentWings = [];
    private bool passThrough;
    private Flyout? clientFlyout;
    private string modelLabel = Clients.UnknownModel, modelTitle = Clients.UnknownModel, modelEffort = "";

    private EntryLayout Sidebar => new(Root.ActualWidth, Root.ActualHeight,
        Math.Min(settings.CornerRadius, Math.Min(Root.ActualHeight, Root.ActualWidth - 2 * EntryLayout.Gutter) / 2));
    private double SidebarScale => NativeWindow.GetDpiForWindow(hwnd) / 96d;
    private readonly Brush clearEntryFace = new SolidColorBrush(Microsoft.UI.Colors.Transparent);

    private void InitializeClientHandle()
    {
        var legacySide = settings.ClientHandleDock == 0
            ? settings.ClientHandleX < .5 ? EntryDock.Left : EntryDock.Right
            : settings.ClientHandleDock < 0 ? EntryDock.Left : EntryDock.Right;
        var legacyY = settings.ClientHandleY;
        clientEntry = new(EntryLayout.Client, false, settings.ClientEntry ?? new(legacySide, legacyY), MakeEntryButton(EntryLayout.Client));
        modelEntry = new(EntryLayout.Model, true, settings.ModelEntry, MakeEntryButton(EntryLayout.Model));
        ShellPath.Fill = tintBrush;
        ShellPath.Stroke = silhouetteRim;
        ConfigureEntry(clientEntry, clientEntry.Button, false);
        ConfigureEntry(modelEntry, modelEntry.Button, false);
        WireEntry(modelEntry, ModelButton, null);
        ClientHandleLayer.Children.Add(clientEntry.Button);
        ClientHandleLayer.Children.Add(modelEntry.Button);
        Root.SizeChanged += (_, _) => PaintClientHandle();
        ModelHomeSlot.SizeChanged += (_, _) => PaintClientHandle();
        UpdateClientHandle();
    }

    private ClientHandleButton MakeEntryButton(EntrySize size)
    {
        var button = new ClientHandleButton
        {
            Width = size.Width, Height = size.Height, Padding = new Thickness(0), CornerRadius = new CornerRadius(size.Radius),
            Background = clearEntryFace, Foreground = (Brush)Root.Resources["MainTextBrush"],
            BorderThickness = new Thickness(0), Style = (Style)Root.Resources["QuietButton"],
            HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center
        };
        foreach (var state in new[] { "PointerOver", "Pressed", "Disabled" })
            button.Resources["ButtonBackground" + state] = clearEntryFace;
        return button;
    }

    private void ConfigureEntry(HudEntry entry, ClientHandleButton button, bool floating)
    {
        if (entry.Model)
        {
            var label = new TextBlock { FontSize = 12, MaxWidth = 122, TextTrimming = TextTrimming.CharacterEllipsis,
                Foreground = (Brush)Root.Resources["MainTextBrush"], VerticalAlignment = VerticalAlignment.Center };
            button.Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7, IsHitTestVisible = false,
                Children = { EntryIcon("\uE950", 13, "AccentTextBrush"), label, EntryIcon("\uE70D", 9, "SecondaryTextBrush") } };
            if (floating) entry.FloatingCaption = label; else entry.Caption = label;
        }
        else
        {
            var label = new TextBlock { Text = "余量", FontSize = 10, Foreground = (Brush)Root.Resources["SecondaryTextBrush"] };
            var value = new TextBlock { Text = "未读取", FontSize = 11, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Foreground = (Brush)Root.Resources["MainTextBrush"], HorizontalAlignment = HorizontalAlignment.Center };
            var meter = new Border { HorizontalAlignment = HorizontalAlignment.Left, Width = 0, CornerRadius = new CornerRadius(2), Height = 2 };
            var track = new Border { Width = 30, Height = 2, HorizontalAlignment = HorizontalAlignment.Center,
                Background = (Brush)Root.Resources["DividerBrush"], CornerRadius = new CornerRadius(2), Child = meter };
            button.Content = new StackPanel { Spacing = 3, IsHitTestVisible = false,
                Children = { new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3, HorizontalAlignment = HorizontalAlignment.Center,
                    Children = { new Viewbox { Width = 11, Height = 11, Child = new SymbolIcon(Symbol.Switch)
                        { Foreground = (Brush)Root.Resources["SecondaryTextBrush"] } }, label } }, value, track } };
            if (floating) { entry.FloatingValue = value; entry.FloatingMeter = meter; }
            else { entry.Value = value; entry.Meter = meter; }
        }
        WireEntry(entry, button, floating ? entry.Floating : null);
        button.Click += (_, _) => OpenEntry(entry);
        UpdateEntryLabels(entry);
    }

    private FontIcon EntryIcon(string glyph, double size, string color) => new()
    {
        Glyph = glyph, FontSize = size, FontFamily = new FontFamily("Segoe Fluent Icons"),
        Foreground = (Brush)Root.Resources[color], VerticalAlignment = VerticalAlignment.Center
    };

    private void WireEntry(HudEntry entry, ClientHandleButton button, ClientDragPreview? host)
    {
        button.ManipulationMode = ManipulationModes.None;
        button.Pressed = e => EntryPressed(entry, button, host, e);
        button.Moved = e => EntryMoved(button, host, e);
        button.Released = e => EntryReleased(button, host, e);
        button.Cancelled = e => { if (captureButton == button && e.Pointer.PointerId == entryPointer) CancelClientGesture(); };
        button.Shortcut = e => EntryShortcut(entry, e);
    }

    private void OpenEntry(HudEntry entry)
    {
        if (entry.Model) OpenModelMenu();
        else ShowClientMenu();
    }

    private ClientHandleButton EntryAnchor(HudEntry entry) => entry.IsOutside && entry.Floating != null
        ? entry.Floating.Button : entry.Model && entry.Position.Dock == EntryDock.Home && pressedEntry != entry ? ModelButton : entry.Button;

    private void EntryPressed(HudEntry entry, ClientHandleButton button, ClientDragPreview? host, PointerRoutedEventArgs e)
    {
        if (!EntriesVisible || pressedEntry != null || !TryEntryPointer(host, e, out var point) || !button.CapturePointer(e.Pointer)) return;
        HideEntryMenus();
        StopEntryMotion();
        if (entry.Model && entry.Position.Dock == EntryDock.Home) entry.Center = ResolveEntry(entry);
        pressedEntry = entry;
        captureButton = button;
        entryPointer = e.Pointer.PointerId;
        dragCenter = entry.Center;
        entryDrag.Begin(point, entry.Center);
        button.Focus(FocusState.Pointer);
    }

    private bool TryEntryPointer(ClientDragPreview? host, PointerRoutedEventArgs e, out GlassPoint point)
    {
        PointInt32 screen;
        if (host != null && e.Pointer.PointerDeviceType == PointerDeviceType.Mouse && captureButton != null && NativeWindow.TryCursorPoint(out screen))
        {
            point = ScreenToSidebar(screen);
            return true;
        }
        var local = e.GetCurrentPoint(host == null ? Root : host.Surface).Position;
        var window = host?.Handle ?? hwnd;
        var scale = NativeWindow.GetDpiForWindow(window) / 96d;
        var ok = NativeWindow.TryScreenPoint(window, (int)Math.Round(local.X * scale), (int)Math.Round(local.Y * scale), out screen);
        point = ScreenToSidebar(screen);
        return ok;
    }

    private void EntryMoved(ClientHandleButton button, ClientDragPreview? host, PointerRoutedEventArgs e)
    {
        if (captureButton != button || e.Pointer.PointerId != entryPointer) return;
        if (TryEntryPointer(host, e, out var point) && entryDrag.Move(point) is { } center)
        {
            dragCenter = BoundedCenter(center, pressedEntry!.Size);
            PaintClientHandle();
        }
        e.Handled = true;
    }

    private void EntryReleased(ClientHandleButton button, ClientDragPreview? host, PointerRoutedEventArgs e)
    {
        if (captureButton != button || e.Pointer.PointerId != entryPointer) return;
        EntryMoved(button, host, e);
        var entry = pressedEntry!;
        var moved = entryDrag.Dragged;
        var inside = e.GetCurrentPoint(button).Position;
        var click = !moved && inside.X >= 0 && inside.Y >= 0 && inside.X <= button.ActualWidth && inside.Y <= button.ActualHeight;
        pressedEntry = null;
        captureButton = null;
        button.ReleasePointerCaptures();
        if (moved) PlaceEntry(entry, dragCenter);
        else if (click) OpenEntry(entry);
    }

    private void PlaceEntry(HudEntry entry, GlassPoint center)
    {
        if (entry.Model && IsOverModelSlot(center))
        {
            ReturnModelHome();
            return;
        }
        var side = Sidebar.SnapSide(center, entry.Size);
        if (side != 0)
        {
            var sibling = OtherEntry(entry);
            var sameEdge = DockSide(sibling.Position.Dock) == side;
            var dock = Sidebar.Dock(side, center.Y, entry.Size, sameEdge ? sibling.Center : null, sibling.Size);
            SaveEntry(entry, new(side < 0 ? EntryDock.Left : EntryDock.Right, dock.Y / Sidebar.Height));
            if (motionSettings.AnimationsEnabled && center != dock)
            {
                StopEntryMotion();
                settlingEntry = entry;
                settleFrom = center;
                settleStarted = Stopwatch.GetTimestamp();
                CompositionTarget.Rendering += SettleEntry;
            }
        }
        else
        {
            var screen = SidebarToScreen(BoundedCenter(center, entry.Size));
            SaveEntry(entry, new(EntryDock.Free, ScreenX: screen.X, ScreenY: screen.Y));
        }
        PaintClientHandle();
    }

    private void SettleEntry(object? sender, object e)
    {
        if (Stopwatch.GetElapsedTime(settleStarted).TotalMilliseconds >= 150) StopEntryMotion();
        PaintClientHandle();
    }

    private void StopEntryMotion()
    {
        if (settlingEntry == null) return;
        settlingEntry = null;
        CompositionTarget.Rendering -= SettleEntry;
    }

    private void CancelClientGesture()
    {
        if (pressedEntry == null) return;
        var button = captureButton;
        pressedEntry = null;
        captureButton = null;
        button?.ReleasePointerCaptures();
        PaintClientHandle();
    }

    private void SaveEntry(HudEntry entry, EntryPosition position)
    {
        entry.Position = position;
        if (entry.Model) settings.ModelEntry = position; else settings.ClientEntry = position;
        ScheduleSave();
    }

    private void ReturnModelHome()
    {
        StopEntryMotion();
        modelFlyout?.Hide();
        SaveEntry(modelEntry, new(EntryDock.Home));
        PaintClientHandle();
        ModelButton.Focus(FocusState.Programmatic);
    }

    private void EntryShortcut(HudEntry entry, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Escape && pressedEntry != null)
        {
            CancelClientGesture();
            e.Handled = true;
            return;
        }
        if (e.Key is not (VirtualKey.Left or VirtualKey.Right or VirtualKey.Up or VirtualKey.Down)) return;
        var ctrl = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control).HasFlag(CoreVirtualKeyStates.Down);
        if (ctrl && e.Key is VirtualKey.Left or VirtualKey.Right)
        {
            var left = e.Key == VirtualKey.Left;
            SaveEntry(entry, new(left ? EntryDock.Left : EntryDock.Right, Math.Clamp(entry.Center.Y / Sidebar.Height, 0, 1)));
        }
        else
        {
            var next = new GlassPoint(entry.Center.X + (e.Key == VirtualKey.Left ? -12 : e.Key == VirtualKey.Right ? 12 : 0),
                entry.Center.Y + (e.Key == VirtualKey.Up ? -12 : e.Key == VirtualKey.Down ? 12 : 0));
            if (e.Key is VirtualKey.Up or VirtualKey.Down && DockSide(entry.Position.Dock) != 0)
                SaveEntry(entry, entry.Position with { Along = Math.Clamp(next.Y / Sidebar.Height, 0, 1) });
            else
            {
                var point = SidebarToScreen(BoundedCenter(next, entry.Size));
                SaveEntry(entry, new(EntryDock.Free, ScreenX: point.X, ScreenY: point.Y));
            }
        }
        PaintClientHandle();
        EntryAnchor(entry).Focus(FocusState.Keyboard);
        e.Handled = true;
    }

    private HudEntry OtherEntry(HudEntry entry) => entry.Model ? clientEntry : modelEntry;
    private bool EntriesVisible => ready && !collapsed && !compactAnimating && !settings.PureMode && !passThrough && !NativeWindow.IsIconic(hwnd);
    private static int DockSide(EntryDock dock) => dock == EntryDock.Left ? -1 : dock == EntryDock.Right ? 1 : 0;

    private GlassPoint ScreenToSidebar(PointInt32 point)
    {
        var origin = AppWindow.Position;
        var scale = SidebarScale;
        return new((point.X - origin.X) / scale, (point.Y - origin.Y) / scale);
    }

    private PointInt32 SidebarToScreen(GlassPoint point)
    {
        var origin = AppWindow.Position;
        var scale = SidebarScale;
        return new(origin.X + (int)Math.Round(point.X * scale), origin.Y + (int)Math.Round(point.Y * scale));
    }

    private GlassPoint BoundedCenter(GlassPoint center, EntrySize size)
    {
        var point = SidebarToScreen(center);
        var area = DisplayArea.GetFromPoint(point, DisplayAreaFallback.Nearest).WorkArea;
        var horizontal = (int)Math.Ceiling((size.HalfWidth + 2) * SidebarScale);
        var vertical = (int)Math.Ceiling((size.HalfHeight + 2) * SidebarScale);
        var x = Math.Min(area.X + horizontal, area.X + area.Width / 2);
        var y = Math.Min(area.Y + vertical, area.Y + area.Height / 2);
        return ScreenToSidebar(new(Math.Clamp(point.X, x, Math.Max(x, area.X + area.Width - horizontal)),
            Math.Clamp(point.Y, y, Math.Max(y, area.Y + area.Height - vertical))));
    }

    private Point ModelSlotOrigin => ModelHomeSlot.TransformToVisual(Root).TransformPoint(new Point(0, 0));
    private bool IsOverModelSlot(GlassPoint point)
    {
        var slot = ModelSlotOrigin;
        return point.X >= slot.X - 6 && point.X <= slot.X + ModelHomeSlot.ActualWidth + 6
            && Math.Abs(point.Y - slot.Y - ModelHomeSlot.ActualHeight / 2) < 22;
    }

    private GlassPoint ResolveEntry(HudEntry entry, GlassPoint? neighbor = null)
    {
        if (pressedEntry == entry && entryDrag.Dragged) return dragCenter;
        var position = entry.Position;
        if (position.Dock == EntryDock.Home)
        {
            var slot = ModelSlotOrigin;
            return new(slot.X + entry.Size.HalfWidth, slot.Y + ModelHomeSlot.ActualHeight / 2);
        }
        if (position.Dock == EntryDock.Free) return BoundedCenter(ScreenToSidebar(new(position.ScreenX, position.ScreenY)), entry.Size);
        var dock = Sidebar.Dock(DockSide(position.Dock), position.Along * Sidebar.Height, entry.Size, neighbor, OtherEntry(entry).Size);
        if (settlingEntry != entry) return dock;
        var t = GlassMotion.Smooth(Stopwatch.GetElapsedTime(settleStarted).TotalMilliseconds / 150);
        return new(GlassMotion.Lerp(settleFrom.X, dock.X, t), GlassMotion.Lerp(settleFrom.Y, dock.Y, t));
    }

    private void LayoutClientHandle() => PaintClientHandle();

    private void PaintClientHandle()
    {
        if (!ready || Sidebar.Right - Sidebar.Left <= 0 || Sidebar.Height < 100 || collapsed || compactAnimating) return;

        currentWings = [];
        var islands = new List<IReadOnlyList<GlassPoint>>();
        if (EntriesVisible)
        {
            var sameDock = DockSide(clientEntry.Position.Dock) != 0 && clientEntry.Position.Dock == modelEntry.Position.Dock;
            if (pressedEntry == modelEntry && entryDrag.Dragged)
            {
                modelEntry.Center = ResolveEntry(modelEntry);
                clientEntry.Center = ResolveEntry(clientEntry, NearbyMovingEntry(clientEntry, modelEntry));
            }
            else
            {
                clientEntry.Center = ResolveEntry(clientEntry);
                modelEntry.Center = ResolveEntry(modelEntry, pressedEntry == clientEntry && entryDrag.Dragged
                    ? NearbyMovingEntry(modelEntry, clientEntry) : sameDock ? clientEntry.Center : null);
            }
            PaintEntry(clientEntry, islands);
            PaintEntry(modelEntry, islands);
        }
        else HideFloatingEntries();

        shellContours = [EntryContour.Panel(Sidebar, currentWings), .. islands];
        ShellPath.Data = OutlineGeometry(shellContours);
        SyncWindowGeometry();
    }

    private GlassPoint? NearbyMovingEntry(HudEntry parked, HudEntry moving)
    {
        var side = DockSide(parked.Position.Dock);
        if (side == 0 || side != Sidebar.SideOf(moving.Center)) return null;
        return Math.Abs(moving.Center.X - Sidebar.Shore(side)) < 2 * moving.Size.HalfWidth + moving.Size.PinchGap ? moving.Center : null;
    }

    private void PaintEntry(HudEntry entry, List<IReadOnlyList<GlassPoint>> islands)
    {
        var dragging = pressedEntry == entry && entryDrag.Dragged;
        var home = entry.Model && entry.Position.Dock == EntryDock.Home && !dragging;
        if (entry.Model)
        {
            var keepCapture = captureButton == ModelButton;
            ModelButton.Visibility = home || keepCapture ? Visibility.Visible : Visibility.Collapsed;
            ModelButton.Opacity = home ? 1 : 0;
            ModelHomeButton.Visibility = !home && !dragging ? Visibility.Visible : Visibility.Collapsed;
        }
        if (home)
        {
            entry.Button.Visibility = Visibility.Collapsed;
            entry.Floating?.HidePreview();
            entry.IsOutside = false;
            return;
        }

        var center = entry.Center;
        var contour = EntryContour.Trace(Sidebar, center, entry.Size);
        if (contour.Bank != null) currentWings.Add(contour);
        var island = contour.Island;
        var inPanel = contour.Bank == null && Sidebar.Contains(center)
            && center.X - entry.Size.HalfWidth >= Sidebar.Left && center.X + entry.Size.HalfWidth <= Sidebar.Right
            && center.Y >= entry.Size.HalfHeight && center.Y <= Sidebar.Height - entry.Size.HalfHeight;
        entry.IsOutside = island != null && HandlePreviewBounds.IsOutside(island, Sidebar.Width, Sidebar.Height);

        if (!inPanel && island != null && !entry.IsOutside) islands.Add(island);
        entry.Button.Visibility = Visibility.Visible;
        entry.Button.Opacity = entry.IsOutside ? 0 : 1;
        entry.Button.IsHitTestVisible = !entry.IsOutside || captureButton == entry.Button;
        entry.Button.IsTabStop = !entry.IsOutside;
        entry.Button.Background = inPanel ? (Brush)Root.Resources["ComposerSurfaceBrush"] : clearEntryFace;
        Canvas.SetLeft(entry.Button, center.X - entry.Size.HalfWidth);
        Canvas.SetTop(entry.Button, center.Y - entry.Size.HalfHeight);

        if (entry.IsOutside)
        {
            if (entry.Floating == null)
            {
                entry.Floating = new ClientDragPreview(hwnd, MakeEntryButton(entry.Size));
                ConfigureEntry(entry, entry.Floating.Button, true);
            }
            entry.Floating.ShowOutline(island!, center, AppWindow.Position, SidebarScale, tintBrush, silhouetteRim,
                settings.Transparency, settings.Frosting, settings.AlwaysOnTop, Root.RequestedTheme);
        }
        else if (entry.Floating is { } floating)
        {
            if (captureButton == floating.Button) floating.ParkWhileCaptured();
            else floating.HidePreview();
        }
    }

    private void HideFloatingEntries()
    {
        clientEntry.Floating?.HidePreview();
        modelEntry.Floating?.HidePreview();
    }

    internal static PathGeometry OutlineGeometry(IEnumerable<IReadOnlyList<GlassPoint>> outlines)
    {
        var geometry = new PathGeometry { FillRule = FillRule.Nonzero };
        foreach (var points in outlines)
        {
            var figure = new PathFigure { StartPoint = new Point(points[0].X, points[0].Y), IsClosed = true, IsFilled = true };
            var lines = new PolyLineSegment();
            for (var i = 1; i < points.Count; i++) lines.Points.Add(new Point(points[i].X, points[i].Y));
            figure.Segments.Add(lines);
            geometry.Figures.Add(figure);
        }
        return geometry;
    }

    private void StopClientHandle()
    {
        HideEntryMenus();
        CancelClientGesture();
        StopEntryMotion();
        clientEntry.Floating?.ClosePreview();
        modelEntry.Floating?.ClosePreview();
    }
}
