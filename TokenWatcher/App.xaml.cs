using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace TokenWatcher;

/// <summary>
/// Application entry point and coordinator: enforces a single instance, loads config, owns the
/// overlay window and tray icon, and on a timer reads transcripts → computes usage → updates the
/// orb and tray tooltip. All file work happens off the UI thread; the UI is touched only via the
/// dispatcher.
/// </summary>
public partial class App : System.Windows.Application
{
    private Mutex? _singleInstance;
    private OverlayWindow? _overlay;
    private TrayController? _tray;
    private DispatcherTimer? _timer;
    private Config _config = new();
    private readonly DataReader _reader = new();

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Single instance: if another copy already holds the mutex, exit silently.
        _singleInstance = new Mutex(initiallyOwned: true, name: "TokenWatcher.SingleInstance", out bool isNew);
        if (!isNew)
        {
            Shutdown();
            return;
        }

        _config = Config.LoadOrCreate();

        _overlay = new OverlayWindow(_config);
        _overlay.Show();

        _tray = new TrayController(
            onOpenConfig: OpenConfig,
            onReloadConfig: ReloadConfig,
            onQuit: () => Shutdown());

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(_config.RefreshSeconds) };
        _timer.Tick += (_, _) => Refresh();
        _timer.Start();

        Refresh(); // immediate first paint so the orb isn't blank on launch
    }

    /// <summary>Reads + computes off-thread, then updates the orb and tray on the UI thread.</summary>
    private void Refresh()
    {
        var reader = _reader;
        var config = _config;

        Task.Run(() =>
        {
            var records = reader.ReadRecords();
            return UsageCalculator.Compute(records, config.GaugeMax, config.WindowHours, DateTimeOffset.Now);
        }).ContinueWith(t =>
        {
            if (t.IsFaulted || _overlay is null)
                return;
            var state = t.Result;
            _overlay.UpdateState(state);
            _tray?.UpdateTooltip(state.UsagePercent, DateTime.Now);
        }, TaskScheduler.FromCurrentSynchronizationContext());
    }

    private void OpenConfig()
    {
        try
        {
            _config.TrySave(); // ensure the file exists before opening
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = Config.FilePath,
                UseShellExecute = true,
            });
        }
        catch
        {
            // Best effort: if no editor is associated, do nothing rather than crash.
        }
    }

    /// <summary>Reloads config from disk and applies it without a restart.</summary>
    private void ReloadConfig()
    {
        _config = Config.LoadOrCreate();
        if (_timer is not null)
            _timer.Interval = TimeSpan.FromSeconds(_config.RefreshSeconds);
        _overlay?.ApplyConfig(_config);
        Refresh();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _timer?.Stop();
        _tray?.Dispose();
        _overlay?.Close();
        _singleInstance?.Dispose();
        base.OnExit(e);
    }
}
