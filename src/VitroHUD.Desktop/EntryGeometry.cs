namespace VitroHUD.Desktop;

internal readonly record struct EntrySize(double Width, double Height, double Radius, double Overhang)
{
    internal double HalfWidth => Width / 2;
    internal double HalfHeight => Height / 2;
    internal double PinchGap => Math.Min(22, HalfHeight * .75);
}

internal readonly record struct EntryLayout(double Width, double Height, double Radius)
{
    // Both the panel and a connected neck fit inside this native window.
    // Only islands beyond the gutters need their own HWND.
    internal const double Gutter = 196;
    internal static readonly EntrySize Client = new(54, 60, 17, 20);
    internal static readonly EntrySize Model = new(172, 32, 16, 0);
    internal double Left => Gutter;
    internal double Right => Width - Gutter;
    internal int SideOf(GlassPoint point) => point.X < Width / 2 ? -1 : 1;
    internal double Shore(int side) => side < 0 ? Left : Right;
    internal bool Contains(GlassPoint point) => point.X >= Left && point.X <= Right && point.Y >= 0 && point.Y <= Height;

    internal GlassPoint Dock(int side, double y, EntrySize size, GlassPoint? neighbor = null, EntrySize neighborSize = default)
    {
        var inset = Math.Min(Height / 2, Radius + size.HalfHeight + 22);
        var low = inset;
        var high = Height - inset;
        y = Math.Clamp(y, low, high);
        if (neighbor is { } other)
        {
            var separation = size.HalfHeight + neighborSize.HalfHeight + 38;
            if (Math.Abs(y - other.Y) < separation)
            {
                var above = other.Y - separation;
                var below = other.Y + separation;
                y = below <= high && (above < low || y >= other.Y) ? below : Math.Max(low, above);
            }
        }
        return new(Shore(side) + side * size.Overhang, y);
    }

    internal int SnapSide(GlassPoint point, EntrySize size)
    {
        var side = SideOf(point);
        var dock = Dock(side, point.Y, size);
        var outward = (point.X - Shore(side)) * side;
        var stillJoined = outward >= 0 && outward - size.HalfWidth < size.PinchGap;
        return Math.Abs(point.Y - dock.Y) <= 22 && (Math.Abs(point.X - dock.X) <= 18 || outward is >= -14 and <= 0 || stillJoined) ? side : 0;
    }
}

internal sealed class EntryDrag
{
    private GlassPoint press, center;
    internal bool Dragged { get; private set; }

    internal void Begin(GlassPoint pointer, GlassPoint entryCenter)
    {
        press = pointer;
        center = entryCenter;
        Dragged = false;
    }

    internal GlassPoint? Move(GlassPoint pointer)
    {
        var dx = pointer.X - press.X;
        var dy = pointer.Y - press.Y;
        if (!Dragged && dx * dx + dy * dy < 25) return null;
        Dragged = true;
        return new(center.X + dx, center.Y + dy);
    }
}

internal sealed record EntryContour(int Side, IReadOnlyList<GlassPoint>? Bank, IReadOnlyList<GlassPoint>? Island)
{
    internal static EntryContour Trace(EntryLayout panel, GlassPoint center, EntrySize size)
    {
        var side = panel.SideOf(center);
        var shore = panel.Shore(side);
        var outward = side * (center.X - shore);
        var gap = outward - size.HalfWidth;
        var tip = outward + size.HalfWidth;
        var room = Math.Min(center.Y, panel.Height - center.Y) - panel.Radius;
        var release = size.PinchGap;
        EntryContour Free() => new(side, null, Rounded(center, size));
        if (tip <= 0 || room <= size.HalfHeight || gap >= release + 6) return Free();

        // Smooth union of the panel half-plane and the rounded entry. Find
        // the upper half, then mirror it around the entry's center line.
        var band = Math.Min(2 * release, tip) * GlassMotion.Smooth((room - size.HalfHeight) / 12)
            * (1 - GlassMotion.Smooth((gap - release) / 6));
        if (gap >= band || band <= .001) return Free();
        var extent = Math.Min(room, size.HalfHeight + Math.Min(26, size.HalfHeight * .9));
        double HalfHeight(double u)
        {
            var qx = Math.Abs(u - outward) - (size.HalfWidth - size.Radius);
            if (u >= band)
                return size.HalfHeight - size.Radius + Math.Sqrt(Math.Max(0, size.Radius * size.Radius - Math.Max(0, qx) * Math.Max(0, qx)));
            var lo = 0d;
            var hi = extent;
            for (var i = 0; i < 15; i++)
            {
                var v = (lo + hi) / 2;
                var qy = v - (size.HalfHeight - size.Radius);
                var rect = Math.Sqrt(Math.Pow(Math.Max(0, qx), 2) + Math.Pow(Math.Max(0, qy), 2))
                    + Math.Min(Math.Max(qx, qy), 0) - size.Radius;
                var k = band * Math.Pow(1 - Math.Pow(v / extent, 2), 2);
                var blend = Math.Max(0, k - Math.Abs(u - rect));
                if (Math.Min(u, rect) - (k > 0 ? blend * blend / (4 * k) : 0) < 0) lo = v;
                else hi = v;
            }
            return (lo + hi) / 2;
        }

        IReadOnlyList<GlassPoint> Lobe()
        {
            var knots = new List<double> { 0, tip };
            foreach (var u in new[] { gap / 2, gap, gap + size.Radius, band, tip - size.Radius })
                if (u > 0 && u < tip) knots.Add(u);
            knots.Sort();
            var half = new List<GlassPoint>();
            void Add(double u) => half.Add(new(shore + side * u, center.Y - side * HalfHeight(u)));
            Add(0);
            for (var i = 1; i < knots.Count; i++)
            {
                var a = knots[i - 1];
                var b = knots[i];
                var steps = (int)Math.Ceiling((b - a) / 1.4);
                for (var j = 1; j <= steps; j++)
                {
                    var u = j == steps ? b : GlassMotion.Lerp(a, b, (1 - Math.Cos(Math.PI * j / steps)) / 2);
                    Add(u);
                }
            }
            var mirrored = half.AsEnumerable().Reverse().Select(point => new GlassPoint(point.X, 2 * center.Y - point.Y)).ToArray();
            half.AddRange(mirrored);
            return half;
        }

        // A subpixel throat can rasterize as a hairline. Once it is that
        // narrow, let the two ends recoil into rounded faces immediately.
        if (gap <= 0 || gap < band / 2 && HalfHeight(gap / 2) >= 1.15)
            return new(side, Lobe(), null);
        var recoil = Math.Min(gap * .24, 5.5) * (1 - GlassMotion.Smooth((gap - band / 2) / 5));
        if (recoil <= .2) return Free();
        var shoulder = new List<GlassPoint>(33);
        for (var i = 0; i <= 32; i++)
        {
            var t = (i - 16) / 16d;
            var bulge = recoil * Math.Pow(1 - t * t, 2);
            shoulder.Add(new(shore + side * bulge, center.Y + side * t * extent));
        }
        var easedIsland = Rounded(new(center.X - side * recoil / 2, center.Y), size with { Width = size.Width + recoil });
        return new(side, shoulder, easedIsland);
    }

    internal static IReadOnlyList<GlassPoint> Panel(EntryLayout panel, IEnumerable<EntryContour> entries)
    {
        var r = panel.Radius;
        var points = new List<GlassPoint> { new(panel.Left + r, 0) };
        Arc(points, new(panel.Right - r, r), r, -90);
        foreach (var entry in entries.Where(e => e.Side > 0 && e.Bank != null).OrderBy(e => e.Bank![0].Y))
            points.AddRange(entry.Bank!);
        Arc(points, new(panel.Right - r, panel.Height - r), r, 0);
        Arc(points, new(panel.Left + r, panel.Height - r), r, 90);
        foreach (var entry in entries.Where(e => e.Side < 0 && e.Bank != null).OrderByDescending(e => e.Bank![0].Y))
            points.AddRange(entry.Bank!);
        Arc(points, new(panel.Left + r, r), r, 180);
        return points;
    }

    internal static IReadOnlyList<GlassPoint> Rounded(GlassPoint center, EntrySize size)
    {
        var r = size.Radius;
        var x = size.HalfWidth - r;
        var y = size.HalfHeight - r;
        var points = new List<GlassPoint>(36);
        Arc(points, new(center.X + x, center.Y - y), r, -90);
        Arc(points, new(center.X + x, center.Y + y), r, 0);
        Arc(points, new(center.X - x, center.Y + y), r, 90);
        Arc(points, new(center.X - x, center.Y - y), r, 180);
        return points;
    }

    private static void Arc(List<GlassPoint> points, GlassPoint center, double radius, double start)
    {
        if (radius == 0) { points.Add(center); return; }
        const int steps = 12;
        for (var i = 0; i <= steps; i++)
        {
            var radians = (start + 90d * i / steps) * Math.PI / 180;
            points.Add(new(center.X + radius * Math.Cos(radians), center.Y + radius * Math.Sin(radians)));
        }
    }
}
