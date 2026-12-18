using AutoReShade.Native;

namespace AutoReShade.Overlay;

/// <summary>Window styles shared by the on-screen overlays (clock and stopwatch).</summary>
internal static class OverlayWindowStyle
{
    /// <summary>Click-through: mouse clicks go to the game below, and the window never takes focus.</summary>
    public static void SetClickThrough(IntPtr hwnd, bool enabled)
    {
        if (hwnd == IntPtr.Zero) return;
        var style = (long)Win32.GetWindowLongPtr(hwnd, Win32.GWL_EXSTYLE);
        style |= Win32.WS_EX_TOOLWINDOW | Win32.WS_EX_LAYERED;
        style = enabled
            ? style | Win32.WS_EX_TRANSPARENT | Win32.WS_EX_NOACTIVATE
            : style & ~(Win32.WS_EX_TRANSPARENT | Win32.WS_EX_NOACTIVATE);
        Win32.SetWindowLongPtr(hwnd, Win32.GWL_EXSTYLE, new IntPtr(style));
    }

    /// <summary>Puts the window back on top: the game can push itself above other topmost windows.</summary>
    public static void KeepOnTop(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;
        Win32.SetWindowPos(hwnd, Win32.HWND_TOPMOST, 0, 0, 0, 0, Win32.SWP_NOMOVE | Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE);
    }
}
