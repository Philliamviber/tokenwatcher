using System.Windows.Forms; // Screen (WinForms) for monitor + working-area (taskbar) detection

namespace TokenWatcher;

/// <summary>
/// Places the overlay at the bottom-left corner of the physically left-most monitor, just above
/// the taskbar, and makes the window click-through / non-activating. Works in physical pixels via
/// Win32 so it behaves correctly under per-monitor DPI scaling and across multiple monitors.
/// </summary>
internal static class Positioner
{
    /// <summary>Applies layered + transparent + tool-window + no-activate styles for a click-through overlay.</summary>
    public static void MakeClickThroughOverlay(IntPtr hwnd)
    {
        int ex = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE);
        ex |= NativeMethods.WS_EX_LAYERED
            | NativeMethods.WS_EX_TRANSPARENT
            | NativeMethods.WS_EX_TOOLWINDOW
            | NativeMethods.WS_EX_NOACTIVATE;
        NativeMethods.SetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE, ex);
    }

    /// <summary>
    /// Moves and sizes the window (physical pixels) to the bottom-left of the left monitor, above
    /// the taskbar, and forces it topmost. Safe to call again on display changes.
    /// </summary>
    public static void PositionBottomLeft(IntPtr hwnd, Config config)
    {
        var screen = LeftMostScreen();
        var work = screen.WorkingArea; // excludes the taskbar
        var bounds = screen.Bounds;

        // DPI of the chosen monitor, sampled near where the orb will sit.
        uint dpi = NativeMethods.GetDpiForPhysicalPoint(work.Left + 10, work.Bottom - 10);
        double scale = dpi / 96.0;

        int sizePx = (int)Math.Round(config.OrbDiameterPx * scale);
        int leftMargin = (int)Math.Round(config.LeftMarginPx * scale);
        int bottomGap = (int)Math.Round(config.BottomGapPx * scale);

        int x = work.Left + leftMargin;

        // If the work area matches full bounds the taskbar wasn't detectable on this edge:
        // fall back to a fixed offset from the physical bottom.
        int bottomReference = (work.Bottom < bounds.Bottom)
            ? work.Bottom
            : bounds.Bottom - (int)Math.Round(config.FallbackBottomOffsetPx * scale);

        int y = bottomReference - sizePx - bottomGap;

        NativeMethods.SetWindowPos(
            hwnd,
            NativeMethods.HWND_TOPMOST,
            x, y, sizePx, sizePx,
            NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
    }

    /// <summary>The monitor with the smallest horizontal origin (the physically left-most display).</summary>
    private static Screen LeftMostScreen()
    {
        Screen best = Screen.PrimaryScreen ?? Screen.AllScreens[0];
        foreach (var s in Screen.AllScreens)
        {
            if (s.Bounds.Left < best.Bounds.Left)
                best = s;
        }
        return best;
    }
}
