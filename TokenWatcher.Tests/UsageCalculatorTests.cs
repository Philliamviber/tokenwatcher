using TokenWatcher;

namespace TokenWatcher.Tests;

public class UsageCalculatorTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Sums_only_records_inside_the_window()
    {
        var records = new[]
        {
            new UsageRecord(Now.AddHours(-1), 1000),  // in window
            new UsageRecord(Now.AddHours(-4), 2000),  // in window
            new UsageRecord(Now.AddHours(-6), 9000),  // outside 5h window
        };

        var state = UsageCalculator.Compute(records, gaugeMax: 100_000, windowHours: 5, now: Now);

        Assert.Equal(3000, state.RollingTokens);
    }

    [Fact]
    public void Ignores_future_records()
    {
        var records = new[] { new UsageRecord(Now.AddMinutes(30), 5000) };

        var state = UsageCalculator.Compute(records, gaugeMax: 100_000, windowHours: 5, now: Now);

        Assert.Equal(0, state.RollingTokens);
    }

    [Fact]
    public void Health_is_inverse_of_usage()
    {
        var records = new[] { new UsageRecord(Now.AddHours(-1), 25_000) };

        var state = UsageCalculator.Compute(records, gaugeMax: 100_000, windowHours: 5, now: Now);

        Assert.Equal(25.0, state.UsagePercent, precision: 6);
        Assert.Equal(75.0, state.HealthPercent, precision: 6);
    }

    [Fact]
    public void Usage_clamps_at_100_when_over_gauge_max()
    {
        var records = new[] { new UsageRecord(Now.AddHours(-1), 500_000) };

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
        var records = new[] { new UsageRecord(Now.AddHours(-5), 1234) };

        var state = UsageCalculator.Compute(records, gaugeMax: 100_000, windowHours: 5, now: Now);

        Assert.Equal(1234, state.RollingTokens);
    }

    [Fact]
    public void Invalid_gauge_max_does_not_divide_by_zero()
    {
        var records = new[] { new UsageRecord(Now.AddHours(-1), 50) };

        var state = UsageCalculator.Compute(records, gaugeMax: 0, windowHours: 5, now: Now);

        Assert.InRange(state.UsagePercent, 0.0, 100.0);
    }
}
