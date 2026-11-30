using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using WinRT.Interop;
using ShapePath = Microsoft.UI.Xaml.Shapes.Path;

namespace VitroHUD.Desktop;

// A detached entry remains a clickable native window. While crossing the
// owner's clip, its original pointer capture stays valid until release.
internal sealed class ClientDragPreview : Window
{
    internal ClientHandleButton Button { get; }
    internal Canvas Surface { get; } = new() { Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent) };
    internal nint Handle { get; }

    private readonly ShapePath glassShape = new() { IsHitTestVisible = false, StrokeThickness = 1.65, StrokeLineJoin = PenLineJoin.Round };
    private readonly GlassBackdrop backdrop = new();
    private readonly NativeWindow.RoundedRegion region = new();
    private readonly NativeWindow.SubclassProc procedure;
    private bool shown, closed, parked;
    private double appliedClarity = -1, appliedFrost = -1;

    internal ClientDragPreview(nint owner, ClientHandleButton button)
    {
        Title = "VitroHUD · 浮动入口";
        Content = Surface;
        ExtendsContentIntoTitleBar = true;
        Button = button;
        Surface.Children.Add(glassShape);
        Surface.Children.Add(button);
        Handle = WindowNative.GetWindowHandle(this);
        var presenter = OverlappedPresenter.Create();
        presenter.SetBorderAndTitleBar(false, false);
        presenter.IsResizable = presenter.IsMaximizable = presenter.IsMinimizable = false;
        AppWindow.SetPresenter(presenter);
        AppWindow.IsShownInSwitchers = false;
        NativeWindow.SetWindowLongPtr(Handle, -8, owner);
        NativeWindow.SetWindowLongPtr(Handle, -20, (nint)(NativeWindow.GetWindowLongPtr(Handle, -20).ToInt64() | 0x80L));
        procedure = PreviewProcedure;
        NativeWindow.SetWindowSubclass(Handle, procedure, 1, 0);
        NativeWindow.RemoveNonClientFrame(Handle);
        var none = 1;
        NativeWindow.DwmSetWindowAttribute(Handle, 33, ref none, sizeof(int));
        var noBorder = -2;
        NativeWindow.DwmSetWindowAttribute(Handle, 34, ref noBorder, sizeof(int));
        backdrop.Attach(Handle);
        backdrop.SetContour(0, 0, null, includeBody: false);
        SystemBackdrop = backdrop;
        Closed += (_, _) => { closed = true; SystemBackdrop = null; NativeWindow.RemoveWindowSubclass(Handle, procedure, 1); };
    }

    internal void ShowOutline(IReadOnlyList<GlassPoint> points, GlassPoint center, PointInt32 ownerPosition, double ownerScale,
        Brush fill, Brush rim, double clarity, double frost, bool topmost, ElementTheme theme)
    {
        var bounds = HandlePreviewBounds.Around(points);
        var left = ownerPosition.X + (int)Math.Floor(bounds.X * ownerScale);
        var top = ownerPosition.Y + (int)Math.Floor(bounds.Y * ownerScale);
        var width = Math.Max(1, (int)Math.Ceiling(bounds.Width * ownerScale));
        var height = Math.Max(1, (int)Math.Ceiling(bounds.Height * ownerScale));
        var rect = new RectInt32(left, top, width, height);
        if (AppWindow.Position != new PointInt32(left, top) || AppWindow.Size != new SizeInt32(width, height))
            AppWindow.MoveAndResize(rect);
        var dpi = NativeWindow.GetDpiForWindow(Handle);
        var scale = dpi / 96d;
        GlassPoint Local(GlassPoint p) => new((ownerPosition.X + p.X * ownerScale - left) / scale,
            (ownerPosition.Y + p.Y * ownerScale - top) / scale);
        IReadOnlyList<IReadOnlyList<GlassPoint>> contour = [points.Select(Local).ToArray()];
        glassShape.Data = MainWindow.OutlineGeometry(contour);
        glassShape.Fill = fill;
        glassShape.Stroke = rim;
        var at = Local(center);
        var ratio = ownerScale / scale;
        if (Button.RenderTransform is not ScaleTransform transform || transform.ScaleX != ratio)
            Button.RenderTransform = new ScaleTransform { ScaleX = ratio, ScaleY = ratio };
        Canvas.SetLeft(Button, at.X - Button.Width * ratio / 2);
        Canvas.SetTop(Button, at.Y - Button.Height * ratio / 2);
        Surface.RequestedTheme = theme;
        Surface.Opacity = 1;
        parked = false;
        region.Update(Handle, width, height, dpi, 0, 0, contour, includeBody: false);
        backdrop.SetContour(0, 0, contour, includeBody: false);
        if (clarity != appliedClarity || frost != appliedFrost)
        {
            appliedClarity = clarity;
            appliedFrost = frost;
            backdrop.Apply(clarity, frost);
        }
        if (!shown) { AppWindow.Show(false); shown = true; }
        if ((NativeWindow.GetWindowLongPtr(Handle, -20).ToInt64() & 8L) != (topmost ? 8 : 0))
            NativeWindow.Topmost(Handle, topmost);
        backdrop.Resume();
    }

    internal void ParkWhileCaptured()
    {
        if (parked) return;
        parked = true;
        Surface.Opacity = 0;
        backdrop.Hide();
    }

    internal void HidePreview()
    {
        if (!shown) return;
        shown = false;
        backdrop.Hide();
        AppWindow.Hide();
    }

    internal void ClosePreview() { if (!closed) { HidePreview(); Close(); } }

    private nint PreviewProcedure(nint h, uint message, nint w, nint l, nuint id, nuint data)
    {
        if (message == 0x24) { NativeWindow.SetMinimumSize(h, l, 1, 1); return 0; }
        if (message == 0x83) return 0;
        if (message == 0x84 && parked) return -1;
        if (message == 0x7C && w.ToInt64() == -16) NativeWindow.SuppressFrameStyle(l);
        if (backdrop.CustomEffects && message == 0x14 && NativeWindow.ClearBackground(h, w)) return 1;
        if (backdrop.CustomEffects && message == 0x31E) NativeWindow.EnableAlpha(h);
        return NativeWindow.DefSubclassProc(h, message, w, l);
    }
}
