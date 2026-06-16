using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace TokenWatcher;

/// <summary>
/// The always-on-top, click-through globe overlay. It owns no logic beyond rendering: the
/// coordinator feeds it a <see cref="UsageState"/> and it animates the liquid level and the
/// warning pulse accordingly.
/// </summary>
public partial class OverlayWindow : Window
{
    /// <summary>Full height of the liquid, matching the clipped inner globe in XAML.</summary>
    private const double InnerSize = 92.0;

    private static readonly TimeSpan DrainDuration = TimeSpan.FromMilliseconds(700);

    private Config _config;
    private Storyboard? _pulse;
    private bool _warningActive;

    public OverlayWindow(Config config)
    {
        _config = config;
        InitializeComponent();
        Opacity = _config.Opacity / 100.0;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new WindowInteropHelper(this).Handle;
        Positioner.MakeClickThroughOverlay(hwnd);
        Positioner.PositionBottomLeft(hwnd, _config);

        // Keep position correct when monitors are added/removed or scaling changes.
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += (_, _) => Reposition();
    }

    /// <summary>Re-applies bottom-left placement; safe to call on display changes.</summary>
    public void Reposition()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd != IntPtr.Zero)
            Positioner.PositionBottomLeft(hwnd, _config);
    }

    /// <summary>Applies a (possibly edited) config: opacity now, geometry on next reposition.</summary>
    public void ApplyConfig(Config config)
    {
        _config = config;
        Opacity = _config.Opacity / 100.0;
        Reposition();
    }

    /// <summary>Animates the globe to reflect the latest computed usage.</summary>
    public void UpdateState(UsageState state)
    {
        double targetHeight = Math.Clamp(state.HealthPercent / 100.0 * InnerSize, 0, InnerSize);

        var anim = new DoubleAnimation(targetHeight, DrainDuration)
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut },
        };
        Liquid.BeginAnimation(HeightProperty, anim);
        Surface.BeginAnimation(HeightProperty, anim);

        bool warning = state.UsagePercent >= _config.WarnThreshold;
        SetWarning(warning);
    }

    private void SetWarning(bool on)
    {
        if (on == _warningActive)
            return;
        _warningActive = on;

        if (on)
        {
            _pulse = new Storyboard { RepeatBehavior = RepeatBehavior.Forever, AutoReverse = true };
            var glow = new DoubleAnimation(0.15, 0.85, TimeSpan.FromMilliseconds(900))
            {
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
            };
            Storyboard.SetTarget(glow, GlowRing);
            Storyboard.SetTargetProperty(glow, new PropertyPath(OpacityProperty));
            _pulse.Children.Add(glow);
            _pulse.Begin();
        }
        else
        {
            _pulse?.Stop();
            _pulse = null;
            GlowRing.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(300)));
        }
    }
}
