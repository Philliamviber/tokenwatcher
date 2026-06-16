using System.Runtime.InteropServices;

namespace TokenWatcher;

using static TokenWatcher.NativeMethods;

/// <summary>
/// Places and moves the overlay using true physical-pixel monitor geometry (GetMonitorInfo),
/// which is DPI-correct across mixed-scaling multi-monitor setups — unlike WinForms' Screen,
/// whose work area under-reported the taskbar height and let the orb overlap it. Also exposes
/// the helpers the window needs to drag itself and persist where the user drops it.
/// </summary>
internal static class Positioner
{
    // Window size relative to a single globe diameter. The window holds two globes side by side
    // plus a chrome strip on top (authored 212 wide × 126 tall in OverlayWindow.xaml).
    private const double WidthRatio = 212.0 / 100.0;
    private const double HeightRatio = 126.0 / 100.0;

    private static int WindowWidth(int orbSize) => (int)Math.Round(orbSize * WidthRatio);
    private static int WindowHeight(int orbSize) => (int)Math.Round(orbSize * HeightRatio);

    /// <summary>
    /// Interactive overlay styles: layered (for transparency), tool-window (out of Alt+Tab),
    /// no-activate (never steals focus). NOT click-through — the orb is draggable/clickable.
    /// </summary>
    public static void MakeOverlayWindow(IntPtr hwnd)
    {
        int ex = GetWindowLong(hwnd, GWL_EXSTYLE);
        ex |= WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
        ex &= ~WS_EX_TRANSPARENT; // ensure it can receive the mouse
        SetWindowLong(hwnd, GWL_EXSTYLE, ex);
    }

    /// <summary>
    /// Places the orb on launch: at the user's saved position if it's still on a visible
    /// monitor, otherwise the default bottom-left corner above the taskbar.
    /// </summary>
    public static void PositionInitial(IntPtr hwnd, Config config)
    {
        if (config.PosX is int sx && config.PosY is int sy && IsOriginVisible(sx, sy))
        {
            int size = SizePxAt(config, sx, sy);
            Apply(hwnd, sx, sy, size);
        }
        else
        {
            PositionBottomLeftDefault(hwnd, config);
        }
    }

    /// <summary>Bottom-left of the left-most monitor, just above the taskbar. Physical pixels.</summary>
    public static void PositionBottomLeftDefault(IntPtr hwnd, Config config)
    {
        var mon = LeftMostMonitor();
        var work = mon.rcWork;       // excludes the taskbar (true physical pixels)
        var bounds = mon.rcMonitor;

        uint dpi = GetDpiForPhysicalPoint(work.Left + 10, work.Bottom - 10);
        double scale = dpi / 96.0;

        int size = (int)Math.Round(config.OrbDiameterPx * scale);
        int leftMargin = (int)Math.Round(config.LeftMarginPx * scale);
        int bottomGap = (int)Math.Round(config.BottomGapPx * scale);

        int x = work.Left + leftMargin;

        // work.Bottom is the top of the taskbar when the taskbar is on the bottom edge. If the
        // work area fills the whole monitor (taskbar elsewhere/auto-hidden), use a fixed offset.
        int bottomRef = (work.Bottom < bounds.Bottom)
            ? work.Bottom
            : bounds.Bottom - (int)Math.Round(config.FallbackBottomOffsetPx * scale);

        // The globe is the bottom of the window, so the window's bottom edge is the orb's bottom.
        int y = bottomRef - bottomGap - WindowHeight(size);
        Apply(hwnd, x, y, size);
    }

    /// <summary>Moves+sizes the window (two globes + chrome) and forces it topmost. Physical px.</summary>
    public static void Apply(IntPtr hwnd, int x, int y, int orbSizePx)
    {
        SetWindowPos(hwnd, HWND_TOPMOST, x, y, WindowWidth(orbSizePx), WindowHeight(orbSizePx),
            SWP_NOACTIVATE | SWP_SHOWWINDOW);
    }

    /// <summary>Just re-asserts topmost + position without resizing (used while dragging).</summary>
    public static void Move(IntPtr hwnd, int x, int y)
    {
        const uint SWP_NOSIZE = 0x0001;
        SetWindowPos(hwnd, HWND_TOPMOST, x, y, 0, 0,
            SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
    }

    /// <summary>
    /// Places an already-sized panel next to the orb: to its right by default, flipping to the
    /// left if it would run off the monitor, and clamped to the orb's monitor work area.
    /// </summary>
    public static void PlaceNearOrb(IntPtr panel, IntPtr orb)
    {
        if (!GetWindowRect(orb, out var o) || !GetWindowRect(panel, out var p))
            return;

        var mon = MonitorInfoOf(orb).rcWork;
        const int gap = 12;
        int pw = p.Width, ph = p.Height;

        int x = o.Right + gap;
        if (x + pw > mon.Right)
            x = o.Left - gap - pw;           // flip to the left side of the orb
        x = Math.Max(mon.Left, Math.Min(x, mon.Right - pw));

        int y = o.Bottom - ph;               // align panel bottom with the orb bottom
        y = Math.Max(mon.Top, Math.Min(y, mon.Bottom - ph));

        Move(panel, x, y);
    }

    private static MONITORINFO MonitorInfoOf(IntPtr hwnd)
    {
        var hMon = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
        var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        return (hMon != IntPtr.Zero && GetMonitorInfo(hMon, ref mi)) ? mi : PrimaryFallback();
    }

    public static POINT CursorPhysical() => GetCursorPos(out var p) ? p : new POINT(0, 0);

    public static (int X, int Y) WindowOrigin(IntPtr hwnd) =>
        GetWindowRect(hwnd, out var r) ? (r.Left, r.Top) : (0, 0);

    /// <summary>Diameter in physical pixels for the monitor under a given physical point.</summary>
    public static int SizePxAt(Config config, int x, int y)
    {
        double scale = GetDpiForPhysicalPoint(x, y) / 96.0;
        return (int)Math.Round(config.OrbDiameterPx * scale);
    }

    /// <summary>True if the given top-left origin lands on (or near) a connected monitor.</summary>
    public static bool IsOriginVisible(int x, int y)
    {
        foreach (var m in AllMonitors())
        {
            var b = m.rcMonitor;
            // Require the top-left to sit inside a monitor with a little slack.
            if (x >= b.Left - 8 && x < b.Right && y >= b.Top - 8 && y < b.Bottom)
                return true;
        }
        return false;
    }

    private static MONITORINFO LeftMostMonitor()
    {
        MONITORINFO? best = null;
        foreach (var m in AllMonitors())
        {
            if (best is null || m.rcMonitor.Left < best.Value.rcMonitor.Left)
                best = m;
        }
        return best ?? PrimaryFallback();
    }

    private static List<MONITORINFO> AllMonitors()
    {
        var list = new List<MONITORINFO>();
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hMon, IntPtr hdc, ref RECT r, IntPtr data) =>
        {
            var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
            if (GetMonitorInfo(hMon, ref mi))
                list.Add(mi);
            return true;
        }, IntPtr.Zero);
        return list;
    }

    private static MONITORINFO PrimaryFallback()
    {
        // Last resort if enumeration fails: a 1080p monitor at the origin.
        return new MONITORINFO
        {
            rcMonitor = new RECT { Left = 0, Top = 0, Right = 1920, Bottom = 1080 },
            rcWork = new RECT { Left = 0, Top = 0, Right = 1920, Bottom = 1032 },
        };
    }
}
