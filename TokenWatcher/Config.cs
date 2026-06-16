using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TokenWatcher;

/// <summary>
/// User-editable settings for the token health globe. Persisted as plain JSON in
/// %APPDATA%\tokenwatcher\config.json so the user can tune it without admin rights
/// or a settings GUI. All values have sane defaults and the file is created on first run.
/// </summary>
public sealed class Config
{
    // Two rolling windows mirror Claude's two real limits: a ~5-hour "session" (blue mana globe)
    // and a ~7-day "weekly" (red health globe). Each has its own gauge max — the token total that
    // means "empty". These are personal gauges you calibrate, NOT the server's exact limits (no
    // API exposes those for a Pro/Max subscription). The token sum includes cache-read tokens,
    // which are re-counted every message and run large, so the defaults are intentionally big.

    /// <summary>Blue mana globe: 5-hour "session" window length, in hours.</summary>
    public double SessionWindowHours { get; set; } = 5.0;

    /// <summary>Tokens that equal an empty 5-hour session (blue mana globe full tank).</summary>
    public long SessionGaugeMax { get; set; } = 2_000_000;

    /// <summary>Red health globe: 7-day "weekly" window length, in hours (168 = 7 days).</summary>
    public double WeeklyWindowHours { get; set; } = 168.0;

    /// <summary>Tokens that equal an empty weekly window (red health globe full tank).</summary>
    public long WeeklyGaugeMax { get; set; } = 20_000_000;

    /// <summary>How often to re-read transcripts and recompute, in seconds. Minimum enforced at 10.</summary>
    public int RefreshSeconds { get; set; } = 10;

    /// <summary>Orb opacity, 0–100 (% ). 90 keeps it visible but unobtrusive.</summary>
    public int Opacity { get; set; } = 90;

    /// <summary>Usage % at/above which the orb enters its warning (pulsing) state.</summary>
    public int WarnThreshold { get; set; } = 80;

    /// <summary>Orb diameter in device-independent pixels.</summary>
    public int OrbDiameterPx { get; set; } = 96;

    /// <summary>Pixels above the bottom of the work area / screen edge if the taskbar can't be measured.</summary>
    public int FallbackBottomOffsetPx { get; set; } = 48;

    /// <summary>Left margin in pixels from the left edge of the chosen monitor.</summary>
    public int LeftMarginPx { get; set; } = 12;

    /// <summary>Gap in pixels between the bottom of the orb and the top of the taskbar.</summary>
    public int BottomGapPx { get; set; } = 14;

    /// <summary>
    /// Saved orb position (top-left, physical pixels). Null until the user drags the orb;
    /// once set, the orb restores here on launch instead of the auto-computed corner.
    /// "Reset position" from the tray clears these.
    /// </summary>
    public int? PosX { get; set; }
    public int? PosY { get; set; }

    [JsonIgnore]
    public static string Directory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "tokenwatcher");

    [JsonIgnore]
    public static string FilePath => Path.Combine(Directory, "config.json");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    /// <summary>
    /// Loads config from disk, creating it with defaults if missing or unreadable.
    /// Never throws: any failure falls back to defaults so the app always starts.
    /// </summary>
    public static Config LoadOrCreate()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var json = File.ReadAllText(FilePath);
                var loaded = JsonSerializer.Deserialize<Config>(json, JsonOptions);
                if (loaded is not null)
                {
                    loaded.Normalize();
                    return loaded;
                }
            }
        }
        catch
        {
            // Corrupt or unreadable config: fall through to defaults.
        }

        var fresh = new Config();
        fresh.Normalize();
        fresh.TrySave();
        return fresh;
    }

    /// <summary>Clamps values into safe ranges so a hand-edited file can't break the app.</summary>
    public void Normalize()
    {
        if (SessionGaugeMax < 1) SessionGaugeMax = 1;
        if (SessionWindowHours <= 0) SessionWindowHours = 5.0;
        if (WeeklyGaugeMax < 1) WeeklyGaugeMax = 1;
        if (WeeklyWindowHours <= 0) WeeklyWindowHours = 168.0;
        if (RefreshSeconds < 10) RefreshSeconds = 10;
        Opacity = Math.Clamp(Opacity, 10, 100);
        WarnThreshold = Math.Clamp(WarnThreshold, 1, 99);
        if (OrbDiameterPx < 24) OrbDiameterPx = 24;
        if (FallbackBottomOffsetPx < 0) FallbackBottomOffsetPx = 0;
        if (LeftMarginPx < 0) LeftMarginPx = 0;
        if (BottomGapPx < 0) BottomGapPx = 0;
    }

    public bool TrySave()
    {
        try
        {
            System.IO.Directory.CreateDirectory(Directory);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, JsonOptions));
            return true;
        }
        catch
        {
            return false;
        }
    }
}
