namespace VitroHUD.Desktop;

internal readonly record struct GlassPoint(double X, double Y);

// Screen coordinates stay stable while moving the HWND under the pointer.
// Dragged is latched until release so returning to the start cannot expand it.
internal sealed class CompactDragGesture
{
    internal bool Pressed { get; private set; }
    internal bool Dragged { get; private set; }
    private double pressX, pressY, windowX, windowY, thresholdSquared;
    internal void Begin(double x, double y, double originX, double originY, double scale)
    {
        pressX = x; pressY = y; windowX = originX; windowY = originY;
        thresholdSquared = Math.Pow(5 * scale, 2); Pressed = true; Dragged = false;
    }
    internal GlassPoint? Move(double x, double y)
    {
        if (!Pressed) return null;
        var dx = x - pressX; var dy = y - pressY;
        if (!Dragged && dx * dx + dy * dy < thresholdSquared) return null;
        Dragged = true; return new GlassPoint(windowX + dx, windowY + dy);
    }
    internal bool End(bool inside)
    {
        var click = Pressed && !Dragged && inside;
        Pressed = false; Dragged = false; return click;
    }
}

internal readonly record struct HandlePreviewBounds(double X, double Y, double Width, double Height)
{
    internal static bool IsOutside(IReadOnlyList<GlassPoint> outline, double width, double height) =>
        outline.Any(p => p.X < 1 || p.Y < 1 || p.X > width - 1 || p.Y > height - 1);
    internal static HandlePreviewBounds Around(IReadOnlyList<GlassPoint> outline)
    {
        const double padding = 4;
        var x = Math.Floor(outline.Min(p => p.X)) - padding;
        var y = Math.Floor(outline.Min(p => p.Y)) - padding;
        return new(x, y, Math.Ceiling(outline.Max(p => p.X)) + padding - x,
            Math.Ceiling(outline.Max(p => p.Y)) + padding - y);
    }
}

internal static class GlassMotion
{
    internal static double Smooth(double t) { t = Math.Clamp(t, 0, 1); return t * t * (3 - 2 * t); }
    internal static double Lerp(double a, double b, double t) => a + (b - a) * t;
}

internal sealed class CompactTimeline(double from, double target, double startingOpacity)
{
    private readonly double fadeOut = target == 1 && from < .00001 ? 60 * startingOpacity : 0;
    private readonly double morph = (target == 1 ? 220 : 240) * Math.Abs(target - from);
    private readonly double opacityFrom = from < .00001 ? startingOpacity : 0;
    internal double Duration => fadeOut + morph + (target == 0 ? 80 * (1 - opacityFrom) : 0);
    internal (double Progress, double Opacity, bool Complete) Sample(double elapsed)
    {
        if (elapsed >= Duration) return (target, target == 0 ? 1 : 0, true);
        if (target == 1)
        {
            if (elapsed < fadeOut) return (from, startingOpacity * (1 - GlassMotion.Smooth(elapsed / fadeOut)), false);
            return (GlassMotion.Lerp(from, target, GlassMotion.Smooth((elapsed - fadeOut) / Math.Max(1, morph))), 0, false);
        }
        if (elapsed < morph) return (GlassMotion.Lerp(from, 0, GlassMotion.Smooth(elapsed / Math.Max(1, morph))), 0, false);
        return (0, GlassMotion.Lerp(opacityFrom, 1, GlassMotion.Smooth((elapsed - morph) / Math.Max(1, Duration - morph))), false);
    }
}
