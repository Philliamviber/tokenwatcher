using System.Drawing;
using System.Windows.Forms;

namespace TokenWatcher;

/// <summary>
/// Owns the system-tray presence: a small red-globe icon, a right-click menu
/// (Open config / Reload config / Quit), and a tooltip showing the current estimated usage.
/// </summary>
internal sealed class TrayController : IDisposable
{
    private readonly NotifyIcon _icon;
    private readonly Icon _generatedIcon;

    public TrayController(Action onOpenConfig, Action onReloadConfig, Action onResetPosition, Action onQuit)
    {
        _generatedIcon = CreateGlobeIcon();

        var menu = new ContextMenuStrip();
        menu.Items.Add("Reset orb position", null, (_, _) => onResetPosition());
        menu.Items.Add("Open config file", null, (_, _) => onOpenConfig());
        menu.Items.Add("Reload config", null, (_, _) => onReloadConfig());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Quit", null, (_, _) => onQuit());

        _icon = new NotifyIcon
        {
            Icon = _generatedIcon,
            Visible = true,
            Text = "TokenWatcher — starting…",
            ContextMenuStrip = menu,
        };
    }

    /// <summary>Updates the hover tooltip with the latest estimate and read time (max 63 chars).</summary>
    public void UpdateTooltip(double usagePercent, DateTime lastRead)
    {
        // Health is the inverse of usage; show both so the orb's meaning is unambiguous.
        string text = $"TokenWatcher — {usagePercent:0}% used (est.)\nUpdated {lastRead:HH:mm:ss}";
        if (text.Length > 63)
            text = text.Substring(0, 63);
        _icon.Text = text;
    }

    /// <summary>Draws a simple red globe icon so we don't need to ship an .ico file.</summary>
    private static Icon CreateGlobeIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            using var fill = new System.Drawing.Drawing2D.LinearGradientBrush(
                new Rectangle(2, 2, 28, 28), Color.FromArgb(255, 75, 75), Color.FromArgb(139, 0, 0), 90f);
            g.FillEllipse(fill, 2, 2, 28, 28);
            using var rim = new Pen(Color.FromArgb(40, 40, 40), 2f);
            g.DrawEllipse(rim, 2, 2, 28, 28);
            using var shine = new SolidBrush(Color.FromArgb(120, 255, 255, 255));
            g.FillEllipse(shine, 9, 7, 9, 6);
        }
        IntPtr hIcon = bmp.GetHicon();
        return (Icon)Icon.FromHandle(hIcon).Clone();
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
        _generatedIcon.Dispose();
    }
}
