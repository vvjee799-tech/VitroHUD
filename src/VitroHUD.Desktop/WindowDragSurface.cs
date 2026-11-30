using Microsoft.UI.Input;
using Microsoft.UI.Xaml.Controls;

namespace VitroHUD.Desktop;

public sealed class WindowDragSurface : Grid
{
    private bool pointerInside, dragging, pureMode;
    public WindowDragSurface()
    {
        // Match the window's default cursor so moving/re-hit-testing cannot
        // alternate between the default arrow and a custom move cursor.
        ProtectedCursor = InputSystemCursor.Create(InputSystemCursorShape.Arrow);
        PointerEntered += (_, _) => { pointerInside = true; UpdateFeedback(); };
        PointerExited += (_, _) => { pointerInside = false; UpdateFeedback(); };
    }

    internal void SetDragging(bool value) { dragging = value; UpdateFeedback(); }
    internal void SetPureMode(bool value) { pureMode = value; UpdateFeedback(); }
    private void UpdateFeedback() => Opacity = dragging || pointerInside ? (pureMode ? .85 : 1) : (pureMode ? .14 : .6);
}
