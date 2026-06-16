using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace TokenWatcher;

/// <summary>
/// Application entry point and coordinator: single instance, config, the orb + stats panel + tray.
/// On a timer it reads transcripts → computes a usage breakdown → updates the orb and tray; the
/// stats panel renders the latest breakdown on demand. File work is off the UI thread.
/// </summary>
public partial class App : System.Windows.Application
{
    private Mutex? _singleInstance;
    private OverlayWindow? _overlay;
    private StatsWindow? _stats;
    private TrayController? _tray;
    private DispatcherTimer? _timer;
    private Config _config = new();
    private readonly DataReader _reader = new();
    private UsageBreakdown? _lastSession;
    private UsageBreakdown? _lastWeekly;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstance = new Mutex(initiallyOwned: true, name: "TokenWatcher.SingleInstance", out bool isNew);
        if (!isNew)
        {
            Shutdown();
            return;
        }

        _config = Config.LoadOrCreate();

        _overlay = new OverlayWindow(_config, ToggleStats, () => Shutdown(), OnOrbMoved);
        _overlay.Show();

        _tray = new TrayController(
            onOpenConfig: OpenConfig,
            onReloadConfig: ReloadConfig,
            onResetPosition: ResetPosition,
            onQuit: () => Shutdown());

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(_config.RefreshSeconds) };
        _timer.Tick += (_, _) => Refresh();
        _timer.Start();

        Refresh(); // immediate first paint
    }

    /// <summary>Reads + computes off-thread, then updates the orb, tray, and open stats panel.</summary>
    private void Refresh()
    {
        var reader = _reader;
        var config = _config;

        Task.Run(() =>
        {
            var records = reader.ReadRecords();
            var now = DateTimeOffset.Now;
            var session = UsageCalculator.ComputeBreakdown(records, config.SessionGaugeMax, config.SessionWindowHours, now);
            var weekly = UsageCalculator.ComputeBreakdown(records, config.WeeklyGaugeMax, config.WeeklyWindowHours, now);
            return (session, weekly);
        }).ContinueWith(t =>
        {
            if (t.IsFaulted || _overlay is null)
                return;
            (_lastSession, _lastWeekly) = t.Result;
            _overlay.UpdateState(_lastWeekly.State, _lastSession.State);
            _tray?.UpdateTooltip(_lastSession.State.UsagePercent, _lastWeekly.State.UsagePercent, DateTime.Now);
            if (_stats is { IsVisible: true })
                _stats.Render(_lastSession, _lastWeekly);
        }, TaskScheduler.FromCurrentSynchronizationContext());
    }

    /// <summary>Orb click: show the stats panel near the orb, or hide it if already open.</summary>
    private void ToggleStats()
    {
        _stats ??= new StatsWindow();
        if (_stats.IsVisible)
        {
            _stats.Hide();
            return;
        }

        _stats.Render(
            _lastSession ?? Empty(_config.SessionGaugeMax, _config.SessionWindowHours),
            _lastWeekly ?? Empty(_config.WeeklyGaugeMax, _config.WeeklyWindowHours));
        _stats.Show();

        var panel = new WindowInteropHelper(_stats).Handle;
        var orb = new WindowInteropHelper(_overlay!).Handle;
        Positioner.PlaceNearOrb(panel, orb);
        _stats.Activate();
    }

    private static UsageBreakdown Empty(long gaugeMax, double windowHours) =>
        UsageCalculator.ComputeBreakdown(Array.Empty<UsageRecord>(), gaugeMax, windowHours, DateTimeOffset.Now);

    private void OnOrbMoved(int x, int y)
    {
        _config.PosX = x;
        _config.PosY = y;
        _config.TrySave();
    }

    private void ResetPosition()
    {
        _config.PosX = null;
        _config.PosY = null;
        _config.TrySave();
        _overlay?.Reposition();
    }

    private void OpenConfig()
    {
        try
        {
            _config.TrySave();
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = Config.FilePath,
                UseShellExecute = true,
            });
        }
        catch
        {
            // No associated editor: do nothing rather than crash.
        }
    }

    private void ReloadConfig()
    {
        // Preserve the saved orb position across a manual reload.
        int? px = _config.PosX, py = _config.PosY;
        _config = Config.LoadOrCreate();
        _config.PosX ??= px;
        _config.PosY ??= py;
        if (_timer is not null)
            _timer.Interval = TimeSpan.FromSeconds(_config.RefreshSeconds);
        _overlay?.ApplyConfig(_config);
        Refresh();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _timer?.Stop();
        _tray?.Dispose();
        _stats?.Close();
        _overlay?.Close();
        _singleInstance?.Dispose();
        base.OnExit(e);
    }
}
