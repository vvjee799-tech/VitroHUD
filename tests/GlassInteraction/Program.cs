using VitroHUD.Desktop;

var count = 0;
void Check(bool value, string description) { count++; if (!value) throw new Exception(description); }
void Near(double actual, double expected, string description) => Check(Math.Abs(actual - expected) < .00001, description);
var panel = new EntryLayout(434 + 2 * EntryLayout.Gutter, 752, 22);
var drag = new EntryDrag();
var leftDock = panel.Dock(-1, 320, EntryLayout.Client);
drag.Begin(leftDock, leftDock);
Check(drag.Move(new(leftDock.X + 2, leftDock.Y - 2)) == null, "pointer jitter remains a click");
var parked = new GlassPoint(-150, -140);
Check(drag.Move(parked) == parked && drag.Dragged, "both axes move outside the native sidebar");
Check(drag.Move(leftDock) == leftDock && drag.Dragged, "returning to the press point stays a drag");

foreach (var size in new[] { EntryLayout.Client, EntryLayout.Model })
{
    foreach (var side in new[] { -1, 1 })
    {
        var edge = panel.Shore(side);
        GlassPoint At(double outer) => new(edge + side * outer, 320);
        var attached = EntryContour.Trace(panel, panel.Dock(side, 320, size), size);
        Check(attached.Bank != null && attached.Island == null, "docked entry shares the panel outline");
        Check(panel.SnapSide(At(size.HalfWidth + size.PinchGap - 3), size) == side, "release at joined neck snaps");
        Check(panel.SnapSide(At(size.HalfWidth + size.PinchGap + 3), size) == 0, "release past split remains free");
        Check(panel.SnapSide(parked, size) == 0 && panel.SnapSide(new(panel.Width / 2, 320), size) == 0, "blank desktop and panel interior never snap");
        var thin = EntryContour.Trace(panel, At(size.HalfWidth + size.PinchGap * .90), size);
        Check(thin.Bank != null && thin.Island == null, "thinning keeps one connected outline before the split");
        var split = EntryContour.Trace(panel, At(size.HalfWidth + size.PinchGap), size);
        Check(split.Bank != null && split.Island != null, "pinch produces two rounded outlines");
        var bank = split.Bank!;
        var island = split.Island!;
        double Outer(GlassPoint p) => (p.X - edge) * side;
        Check(island.Min(Outer) - bank.Max(Outer) >= 2.499, "first separated state leaves a visible physical gap");
        var full = EntryContour.Trace(panel, At(size.HalfWidth + size.PinchGap + 14), size);
        Check(full.Bank == null && full.Island != null, "both shoulders relax after separation");
        Near(full.Island!.Max(p => p.X) - full.Island!.Min(p => p.X), size.Width, "detached shape keeps width");
        Near(full.Island!.Max(p => p.Y) - full.Island!.Min(p => p.Y), size.Height, "detached shape keeps height");
        Check(!HandlePreviewBounds.IsOutside(attached.Bank!, panel.Width, panel.Height), "whole connected outline fits inside the sidebar HWND");
        Check(HandlePreviewBounds.IsOutside(EntryContour.Rounded(parked, size), panel.Width, panel.Height), "remote free entry uses its own HWND");
        var neighbor = panel.Dock(side, 320, size == EntryLayout.Client ? EntryLayout.Model : EntryLayout.Client, At(0), size);
        Check(Math.Abs(neighbor.Y - 320) >= 84, "two entries can share an edge without overlapping");
    }
    for (var x = size.Overhang; x <= size.HalfWidth + size.PinchGap + 8; x += .25)
    {
        var left = EntryContour.Trace(panel, new(panel.Left - x, 320), size);
        var right = EntryContour.Trace(panel, new(panel.Right + x, 320), size);
        Check(left.Bank?.Count == right.Bank?.Count && left.Island?.Count == right.Island?.Count, "tracing is symmetric on both edges");
        if (left.Bank == null || right.Bank == null) continue;
        for (var i = 0; i < left.Bank.Count; i++)
        {
            Near(left.Bank[i].X + right.Bank[i].X, panel.Width, "mirrored bank X");
            Near(left.Bank[i].Y + right.Bank[i].Y, 640, "mirrored bank path orientation");
        }
    }
}
var previous = 0d;
for (var i = 0; i <= 100; i++) { var eased = GlassMotion.Smooth(i / 100d); Check(eased >= previous && eased <= 1, "transition never overshoots"); previous = eased; }
Near(GlassMotion.Smooth(0), 0, "animation exact start"); Near(GlassMotion.Smooth(1), 1, "animation exact end");
var interrupted = GlassMotion.Lerp(0, 1, GlassMotion.Smooth(.43));
Near(GlassMotion.Lerp(interrupted, 0, GlassMotion.Smooth(0)), interrupted, "reversal starts from current shape");
foreach (var direction in new[] { 0d, 1d })
{
    var timeline = new CompactTimeline(1 - direction, direction, direction);
    Near(timeline.Duration, direction == 1 ? 280 : 320, "native transition duration");
    for (var ms = 0; ms <= timeline.Duration; ms += 5)
    {
        var sample = timeline.Sample(ms);
        Check(sample.Opacity == 0 || sample.Progress == 0, "text is never visible inside a partially resized window");
    }
    var end = timeline.Sample(10000); Near(end.Progress, direction, "exact final bounds"); Check(end.Complete, "timeline completes");
    var middle = timeline.Sample(130);
    var reverse = new CompactTimeline(middle.Progress, 1 - direction, middle.Opacity);
    Near(reverse.Sample(0).Progress, middle.Progress, "reversal preserves current native bounds");
}
var partialFade = new CompactTimeline(0, 0, .4);
Near(partialFade.Sample(0).Opacity, .4, "reversal during initial fade preserves opacity");
var capsule = new CompactDragGesture();
capsule.Begin(150, 200, 100, 180, 1.5);
Check(capsule.Move(154, 204) == null, "DPI-scaled jitter is still a capsule click");
Check(capsule.End(true), "single capsule click expands");
Check(!capsule.End(true), "duplicate release cannot expand again");
capsule.Begin(150, 200, 100, 180, 1.5);
var movedCapsule = capsule.Move(180, 170)!.Value;
Near(movedCapsule.X, 130, "capsule follows screen X delta"); Near(movedCapsule.Y, 150, "capsule follows screen Y delta");
var returnedCapsule = capsule.Move(150, 200)!.Value;
Near(returnedCapsule.X, 100, "return drag to its origin");
Check(!capsule.End(true), "dragging back to origin still does not expand");
Check(capsule.Move(900, 900) == null, "late pointer motion after release is ignored");
capsule.Begin(-1300, 100, -1320, 80, 1);
var negativeDisplay = capsule.Move(-1400, 130)!.Value;
Near(negativeDisplay.X, -1420, "negative monitor coordinates are supported");
Check(!capsule.End(false), "cancel and capture loss do not expand");
capsule.Begin(0, 0, 0, 0, 1);
Check(capsule.Move(5, 0) != null, "crossing the drag threshold starts movement");
Check(!capsule.End(true), "quick drag release does not expand");
capsule.Begin(0, 0, 0, 0, 1);
Check(!capsule.End(false), "release outside without dragging does not expand");
Console.WriteLine($"Glass interaction checks passed: {count}");
