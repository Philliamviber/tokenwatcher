using TokenWatcher;

namespace TokenWatcher.Tests;

public class UsageCalculatorTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);

    // Helper: a record whose total token count is `tokens` (placed in input_tokens).
    private static UsageRecord Rec(DateTimeOffset ts, long tokens) =>
        new(ts, tokens, 0, 0, 0, "claude-opus-4-8");

    [Fact]
    public void Sums_only_records_inside_the_window()
    {
        var records = new[]
        {
            Rec(Now.AddHours(-1), 1000),  // in window
            Rec(Now.AddHours(-4), 2000),  // in window
            Rec(Now.AddHours(-6), 9000),  // outside 5h window
        };

        var state = UsageCalculator.Compute(records, gaugeMax: 100_000, windowHours: 5, now: Now);

        Assert.Equal(3000, state.RollingTokens);
    }

    [Fact]
    public void Ignores_future_records()
    {
        var records = new[] { Rec(Now.AddMinutes(30), 5000) };

        var state = UsageCalculator.Compute(records, gaugeMax: 100_000, windowHours: 5, now: Now);

        Assert.Equal(0, state.RollingTokens);
    }

    [Fact]
    public void Health_is_inverse_of_usage()
    {
        var records = new[] { Rec(Now.AddHours(-1), 25_000) };

        var state = UsageCalculator.Compute(records, gaugeMax: 100_000, windowHours: 5, now: Now);

        Assert.Equal(25.0, state.UsagePercent, precision: 6);
        Assert.Equal(75.0, state.HealthPercent, precision: 6);
    }

    [Fact]
    public void Usage_clamps_at_100_when_over_gauge_max()
    {
        var records = new[] { Rec(Now.AddHours(-1), 500_000) };

        var state = UsageCalculator.Compute(records, gaugeMax: 100_000, windowHours: 5, now: Now);

        Assert.Equal(100.0, state.UsagePercent, precision: 6);
        Assert.Equal(0.0, state.HealthPercent, precision: 6);
    }

    [Fact]
    public void Empty_input_is_full_health()
    {
        var state = UsageCalculator.Compute(Array.Empty<UsageRecord>(), gaugeMax: 100_000, windowHours: 5, now: Now);

        Assert.Equal(0, state.RollingTokens);
        Assert.Equal(0.0, state.UsagePercent, precision: 6);
        Assert.Equal(100.0, state.HealthPercent, precision: 6);
    }

    [Fact]
    public void Boundary_record_exactly_at_window_start_is_included()
    {
        var records = new[] { Rec(Now.AddHours(-5), 1234) };

        var state = UsageCalculator.Compute(records, gaugeMax: 100_000, windowHours: 5, now: Now);

        Assert.Equal(1234, state.RollingTokens);
    }

    [Fact]
    public void Invalid_gauge_max_does_not_divide_by_zero()
    {
        var records = new[] { Rec(Now.AddHours(-1), 50) };

        var state = UsageCalculator.Compute(records, gaugeMax: 0, windowHours: 5, now: Now);

        Assert.InRange(state.UsagePercent, 0.0, 100.0);
    }

    [Fact]
    public void Breakdown_splits_token_types_and_counts_messages()
    {
        var records = new[]
        {
            new UsageRecord(Now.AddHours(-1), 100, 50, 10, 5, "claude-opus-4-8"),
            new UsageRecord(Now.AddHours(-2), 200, 80, 0, 1000, "claude-sonnet-4-6"),
            new UsageRecord(Now.AddHours(-9), 999, 999, 999, 999, "claude-opus-4-8"), // outside window
        };

        var b = UsageCalculator.ComputeBreakdown(records, gaugeMax: 1_000_000, windowHours: 5, now: Now);

        Assert.Equal(2, b.MessageCount);
        Assert.Equal(300, b.InputTokens);
        Assert.Equal(130, b.OutputTokens);
        Assert.Equal(10, b.CacheCreationTokens);
        Assert.Equal(1005, b.CacheReadTokens);
        Assert.Equal(1445, b.State.RollingTokens);
        Assert.Equal(2, b.ByModel.Count);
        Assert.True(b.EstimatedCostUsd > 0);
    }

    [Fact]
    public void Breakdown_with_no_records_is_zeroed()
    {
        var b = UsageCalculator.ComputeBreakdown(Array.Empty<UsageRecord>(), gaugeMax: 200_000, windowHours: 5, now: Now);

        Assert.Equal(0, b.MessageCount);
        Assert.Empty(b.ByModel);
        Assert.Equal(0.0, b.EstimatedCostUsd, precision: 6);
        Assert.Equal(100.0, b.State.HealthPercent, precision: 6);
    }
}
