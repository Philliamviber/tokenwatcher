using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace TokenWatcher;

/// <summary>
/// The always-on-top globe overlay. It renders usage, and is now interactive: drag it anywhere
/// (position is persisted via a callback), hover to reveal a close button, and click to open the
/// stats panel. A small move threshold distinguishes a click from a drag.
/// </summary>
public partial class OverlayWindow : Window
{
    private const double InnerSize = 92.0;                 // full liquid height (matches XAML)
    private const int DragThresholdPx = 5;                 // movement beyond this counts as a drag
    private static readonly TimeSpan DrainDuration = TimeSpan.FromMilliseconds(700);

    private readonly Action _onClick;                      // open/toggle stats
    private readonly Action _onClose;                      // quit
    private readonly Action<int, int> _onMoved;            // persist new top-left (physical px)

    private Config _config;
    private Storyboard? _redPulse;
    private Storyboard? _bluePulse;
    private bool _redWarn;
    private bool _blueWarn;

    private bool _dragging;
    private bool _moved;
    private NativeMethods.POINT _dragStartCursor;
    private (int X, int Y) _dragStartOrigin;

    public OverlayWindow(Config config, Action onClick, Action onClose, Action<int, int> onMoved)
    {
        _config = config;
        _onClick = onClick;
        _onClose = onClose;
        _onMoved = onMoved;
        InitializeComponent();
        Opacity = _config.Opacity / 100.0;

        MouseEnter += (_, _) => CloseButton.Visibility = Visibility.Visible;
        MouseLeave += (_, _) => { if (!_dragging) CloseButton.Visibility = Visibility.Collapsed; };
        MouseLeftButtonDown += OnBodyMouseDown;
        MouseMove += OnBodyMouseMove;
        MouseLeftButtonUp += OnBodyMouseUp;

        // Close button intercepts its own clicks so they don't start a drag or open stats.
        CloseButton.PreviewMouseLeftButtonDown += (_, e) => e.Handled = true;
        CloseButton.MouseLeftButtonUp += (_, e) => { e.Handled = true; _onClose(); };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new WindowInteropHelper(this).Handle;
        Positioner.MakeOverlayWindow(hwnd);
        Positioner.PositionInitial(hwnd, _config);
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += (_, _) => Reposition();
    }

    /// <summary>Re-applies placement (respects a saved position); safe on display changes.</summary>
    public void Reposition()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd != IntPtr.Zero)
            Positioner.PositionInitial(hwnd, _config);
    }

    public void ApplyConfig(Config config)
    {
        _config = config;
        Opacity = _config.Opacity / 100.0;
        Reposition();
    }

    // --- Dragging --------------------------------------------------------------------------
    private void OnBodyMouseDown(object sender, MouseButtonEventArgs e)
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        _dragging = true;
        _moved = false;
        _dragStartCursor = Positioner.CursorPhysical();
        _dragStartOrigin = Positioner.WindowOrigin(hwnd);
        CaptureMouse();
    }

    private void OnBodyMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_dragging || e.LeftButton != MouseButtonState.Pressed)
            return;

        var now = Positioner.CursorPhysical();
        int dx = now.X - _dragStartCursor.X;
        int dy = now.Y - _dragStartCursor.Y;
        if (Math.Abs(dx) + Math.Abs(dy) > DragThresholdPx)
            _moved = true;

        if (_moved)
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            Positioner.Move(hwnd, _dragStartOrigin.X + dx, _dragStartOrigin.Y + dy);
        }
    }

    private void OnBodyMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_dragging)
            return;
        _dragging = false;
        ReleaseMouseCapture();

        if (_moved)
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            var (x, y) = Positioner.WindowOrigin(hwnd);
            _onMoved(x, y);          // persist where the user dropped it
        }
        else
        {
            _onClick();              // a click (no drag) opens the stats panel
        }

        if (!IsMouseOver)
            CloseButton.Visibility = Visibility.Collapsed;
    }

    // --- Rendering -------------------------------------------------------------------------
    /// <summary>Red globe = weekly (7d) usage; blue mana globe = 5h session usage. Both fill to
    /// their HealthPercent (remaining), so the mana globe is the inverse of session-used.</summary>
    public void UpdateState(UsageState weekly, UsageState session)
    {
        Fill(Liquid, Surface, weekly.HealthPercent);
        Fill(ManaLiquid, ManaSurface, session.HealthPercent);

        _redWarn = SetPulse(GlowRing, ref _redPulse, _redWarn, weekly.UsagePercent >= _config.WarnThreshold);
        _blueWarn = SetPulse(ManaGlow, ref _bluePulse, _blueWarn, session.UsagePercent >= _config.WarnThreshold);
    }

    private static void Fill(System.Windows.Shapes.Rectangle liquid, System.Windows.Shapes.Rectangle surface, double healthPercent)
    {
        double target = Math.Clamp(healthPercent / 100.0 * InnerSize, 0, InnerSize);
        var anim = new DoubleAnimation(target, DrainDuration)
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut },
        };
        liquid.BeginAnimation(HeightProperty, anim);
        surface.BeginAnimation(HeightProperty, anim);
    }

    /// <summary>Starts/stops a pulsing glow on a globe; returns the new active state.</summary>
    private static bool SetPulse(UIElement glow, ref Storyboard? sb, bool active, bool on)
    {
        if (on == active)
            return active;

        if (on)
        {
            sb = new Storyboard { RepeatBehavior = RepeatBehavior.Forever, AutoReverse = true };
            var a = new DoubleAnimation(0.15, 0.85, TimeSpan.FromMilliseconds(900))
            {
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
            };
            Storyboard.SetTarget(a, glow);
            Storyboard.SetTargetProperty(a, new PropertyPath(OpacityProperty));
            sb.Children.Add(a);
            sb.Begin();
        }
        else
        {
            sb?.Stop();
            sb = null;
            glow.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(300)));
        }
        return on;
    }
}
