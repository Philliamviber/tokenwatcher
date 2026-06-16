namespace TokenWatcher;

/// <summary>The computed state the orb renders from.</summary>
/// <param name="RollingTokens">Total tokens used within the rolling window.</param>
/// <param name="UsagePercent">RollingTokens / GaugeMax, clamped to 0–100.</param>
/// <param name="HealthPercent">100 − UsagePercent: the orb's fill level (full = lots of headroom).</param>
public readonly record struct UsageState(long RollingTokens, double UsagePercent, double HealthPercent);

/// <summary>Per-model slice of the rolling-window usage.</summary>
public readonly record struct ModelUsage(string Model, int MessageCount, long Tokens, double CostUsd);

/// <summary>
/// The full reconciliation shown in the stats panel: the gauge state plus a token-type and
/// per-model breakdown and an approximate dollar cost — all computed locally from transcripts.
/// </summary>
public sealed record UsageBreakdown(
    UsageState State,
    long GaugeMax,
    double WindowHours,
    int MessageCount,
    long InputTokens,
    long OutputTokens,
    long CacheCreationTokens,
    long CacheReadTokens,
    double EstimatedCostUsd,
    IReadOnlyList<ModelUsage> ByModel,
    DateTimeOffset WindowStart,
    DateTimeOffset Now,
    DateTimeOffset? NextRelief);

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

    /// <summary>
    /// Full reconciliation for the stats panel: token-type totals, per-model rollup, and an
    /// approximate dollar cost, for records within the rolling window. Pure (no IO).
    /// </summary>
    public static UsageBreakdown ComputeBreakdown(
        IEnumerable<UsageRecord> records,
        long gaugeMax,
        double windowHours,
        DateTimeOffset now)
    {
        if (gaugeMax < 1) gaugeMax = 1;
        if (windowHours <= 0) windowHours = 5.0;
        var windowStart = now - TimeSpan.FromHours(windowHours);

        long input = 0, output = 0, cacheCreate = 0, cacheRead = 0;
        int count = 0;
        double cost = 0;
        DateTimeOffset? earliest = null;
        var perModel = new Dictionary<string, (int Count, long Tokens, double Cost)>(StringComparer.Ordinal);

        foreach (var r in records)
        {
            if (r.Timestamp < windowStart || r.Timestamp > now)
                continue;

            if (earliest is null || r.Timestamp < earliest)
                earliest = r.Timestamp;

            input += r.InputTokens;
            output += r.OutputTokens;
            cacheCreate += r.CacheCreationTokens;
            cacheRead += r.CacheReadTokens;
            count++;

            double c = Pricing.CostOf(r);
            cost += c;

            perModel.TryGetValue(r.Model, out var agg);
            perModel[r.Model] = (agg.Count + 1, agg.Tokens + r.Tokens, agg.Cost + c);
        }

        long total = input + output + cacheCreate + cacheRead;
        double usage = Math.Clamp((double)total / gaugeMax * 100.0, 0.0, 100.0);
        var state = new UsageState(total, usage, 100.0 - usage);

        var byModel = perModel
            .Select(kv => new ModelUsage(kv.Key, kv.Value.Count, kv.Value.Tokens, kv.Value.Cost))
            .OrderByDescending(m => m.Tokens)
            .ToList();

        // Rolling windows don't "reset" at a fixed time — usage from each message expires
        // windowHours after it happened. The soonest capacity returns is when the oldest in-window
        // message ages out. That's an approximation of "when it frees up", not a hard reset.
        DateTimeOffset? nextRelief = earliest is { } e ? e + TimeSpan.FromHours(windowHours) : null;

        return new UsageBreakdown(
            state, gaugeMax, windowHours, count,
            input, output, cacheCreate, cacheRead,
            cost, byModel, windowStart, now, nextRelief);
    }
}
