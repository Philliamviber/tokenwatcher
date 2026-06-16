namespace TokenWatcher;

/// <summary>The computed state the orb renders from.</summary>
/// <param name="RollingTokens">Total tokens used within the rolling window.</param>
/// <param name="UsagePercent">RollingTokens / GaugeMax, clamped to 0–100.</param>
/// <param name="HealthPercent">100 − UsagePercent: the orb's fill level (full = lots of headroom).</param>
public readonly record struct UsageState(long RollingTokens, double UsagePercent, double HealthPercent);

/// <summary>
/// Turns raw usage records into a health value. Pure and side-effect free so the window math and
/// clamping are easy to unit test. "Health" mirrors a Diablo globe: full when little is used,
/// draining toward empty as rolling usage approaches the gauge maximum.
/// </summary>
public static class UsageCalculator
{
    /// <summary>
    /// Computes the usage state for records within <paramref name="windowHours"/> ending at
    /// <paramref name="now"/>, measured against <paramref name="gaugeMax"/> tokens.
    /// Records outside the window (or in the future) are ignored.
    /// </summary>
    public static UsageState Compute(
        IEnumerable<UsageRecord> records,
        long gaugeMax,
        double windowHours,
        DateTimeOffset now)
    {
        if (gaugeMax < 1) gaugeMax = 1;
        if (windowHours <= 0) windowHours = 5.0;

        var windowStart = now - TimeSpan.FromHours(windowHours);

        long total = 0;
        foreach (var r in records)
        {
            if (r.Timestamp >= windowStart && r.Timestamp <= now)
                total += r.Tokens;
        }

        double usage = Math.Clamp((double)total / gaugeMax * 100.0, 0.0, 100.0);
        double health = 100.0 - usage;
        return new UsageState(total, usage, health);
    }
}
