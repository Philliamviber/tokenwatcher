using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Color = System.Windows.Media.Color;

namespace TokenWatcher;

/// <summary>
/// The reconciliation panel shown when the orb is clicked: token-type and per-model breakdown
/// plus an approximate dollar cost, all computed locally from transcripts. Draggable; closes on
/// the × or when it loses focus.
/// </summary>
public partial class StatsWindow : Window
{
    public StatsWindow()
    {
        InitializeComponent();
        CloseButton.MouseLeftButtonUp += (_, e) => { e.Handled = true; Hide(); };
        // Drag the panel by its body.
        MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
    }

    private const double BarWidth = 308; // panel inner width (340 − 2×16 padding)
    private static string N(long v) => v.ToString("N0", CultureInfo.CurrentCulture);

    /// <summary>Populates the panel from the latest session (5h) and weekly (7d) breakdowns.</summary>
    public void Render(UsageBreakdown session, UsageBreakdown weekly)
    {
        UpdatedLine.Text = $"updated {weekly.Now.LocalDateTime:HH:mm:ss}";

        // Blue mana = remaining session capacity (inverse of used).
        SUsagePct.Text = $"{session.State.UsagePercent:0}% used";
        SManaLine.Text = $"mana {session.State.HealthPercent:0}%";
        SGaugeFill.Width = Frac(session.State.UsagePercent) * BarWidth;
        SGaugeLine.Text = $"{N(session.State.RollingTokens)} / {N(session.GaugeMax)} tokens (gauge max)";
        SReset.Text = ReliefText(session);

        WUsagePct.Text = $"{weekly.State.UsagePercent:0}% used";
        WHealthLine.Text = $"health {weekly.State.HealthPercent:0}%";
        WGaugeFill.Width = Frac(weekly.State.UsagePercent) * BarWidth;
        WGaugeLine.Text = $"{N(weekly.State.RollingTokens)} / {N(weekly.GaugeMax)} tokens (gauge max)";
        WReset.Text = ReliefText(weekly);

        // Detailed breakdown is the weekly window (the superset).
        TInput.Text = N(weekly.InputTokens);
        TOutput.Text = N(weekly.OutputTokens);
        TCacheW.Text = N(weekly.CacheCreationTokens);
        TCacheR.Text = N(weekly.CacheReadTokens);
        TTotal.Text = N(weekly.State.RollingTokens);

        MsgLine.Text = $"{weekly.MessageCount} message{(weekly.MessageCount == 1 ? "" : "s")}";
        CostLine.Text = $"≈ ${weekly.EstimatedCostUsd:0.00}";

        ModelList.Children.Clear();
        if (weekly.ByModel.Count == 0)
            ModelList.Children.Add(MutedRow("No activity in this window"));
        else
            foreach (var m in weekly.ByModel)
                ModelList.Children.Add(ModelRow(m));

        Footnote.Text =
            "Local estimate from ~/.claude transcripts: tokens summed over each rolling window vs a " +
            "gauge max you set, cost from list prices. These are NOT your exact Claude limits — no API " +
            "exposes a Pro/Max subscription's quota. \"Frees up\" is when the oldest usage in the window " +
            "ages out (rolling, not a hard reset). Drag a globe to move; click to toggle this panel.";
    }

    private static double Frac(double percent) => Math.Max(0, Math.Min(1, percent / 100.0));

    private static string ReliefText(UsageBreakdown b)
    {
        if (b.NextRelief is not { } t)
            return "no usage in window";
        var local = t.LocalDateTime;
        var span = t - b.Now;
        if (span <= TimeSpan.Zero)
            return "capacity returning now";
        string when = span.TotalHours >= 1
            ? $"{(int)span.TotalHours}h {span.Minutes}m"
            : $"{span.Minutes}m";
        return $"oldest usage frees up ≈ {local:HH:mm}  (in {when})";
    }

    private static UIElement ModelRow(ModelUsage m)
    {
        var grid = new Grid { Margin = new Thickness(0, 1, 0, 1) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var name = new TextBlock
        {
            Text = ShortModel(m.Model),
            Foreground = new SolidColorBrush(Color.FromRgb(0xCF, 0xCF, 0xCF)),
            FontSize = 12,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        var right = new TextBlock
        {
            Text = $"{N(m.Tokens)}  ·  ≈ ${m.CostUsd:0.00}",
            Foreground = new SolidColorBrush(Color.FromRgb(0x9A, 0x9A, 0x9A)),
            FontSize = 11,
            TextAlignment = TextAlignment.Right,
        };
        Grid.SetColumn(right, 1);
        grid.Children.Add(name);
        grid.Children.Add(right);
        return grid;
    }

    private static UIElement MutedRow(string text) => new TextBlock
    {
        Text = text,
        Foreground = new SolidColorBrush(Color.FromRgb(0x7A, 0x7A, 0x7A)),
        FontSize = 12,
    };

    /// <summary>Trims the long model id (e.g. "claude-opus-4-8") to something readable.</summary>
    private static string ShortModel(string model) =>
        model.StartsWith("claude-", StringComparison.OrdinalIgnoreCase) ? model.Substring("claude-".Length) : model;
}
