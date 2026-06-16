namespace TokenWatcher;

/// <summary>
/// Published Anthropic per-million-token prices, used only to show an approximate dollar cost in
/// the stats panel. Cache writes bill ~1.25× input, cache reads ~0.1× input. Matched to the model
/// id by prefix; unknown models fall back to Opus-tier rates. These are list prices for a rough
/// reconciliation, not a billing source of truth.
/// </summary>
internal static class Pricing
{
    private readonly record struct Rate(double InputPerMTok, double OutputPerMTok);

    // Prefix → rate. Longest/most-specific prefixes are checked first.
    private static readonly (string Prefix, Rate Rate)[] Rates =
    {
        ("claude-fable-5", new Rate(10.00, 50.00)),
        ("claude-mythos-5", new Rate(10.00, 50.00)),
        ("claude-opus", new Rate(5.00, 25.00)),   // 4.5 / 4.6 / 4.7 / 4.8 all $5 / $25
        ("claude-sonnet", new Rate(3.00, 15.00)),
        ("claude-haiku", new Rate(1.00, 5.00)),
    };

    private static readonly Rate Fallback = new(5.00, 25.00);

    private const double CacheWriteMultiplier = 1.25;
    private const double CacheReadMultiplier = 0.10;

    /// <summary>Estimated USD cost of one message's token usage.</summary>
    public static double CostOf(UsageRecord r)
    {
        var rate = RateFor(r.Model);
        double inPer = rate.InputPerMTok / 1_000_000.0;
        double outPer = rate.OutputPerMTok / 1_000_000.0;
        return r.InputTokens * inPer
             + r.OutputTokens * outPer
             + r.CacheCreationTokens * inPer * CacheWriteMultiplier
             + r.CacheReadTokens * inPer * CacheReadMultiplier;
    }

    private static Rate RateFor(string model)
    {
        foreach (var (prefix, rate) in Rates)
        {
            if (model.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return rate;
        }
        return Fallback;
    }
}
