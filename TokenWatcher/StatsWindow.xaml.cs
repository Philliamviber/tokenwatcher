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

    private static string N(long v) => v.ToString("N0", CultureInfo.CurrentCulture);

    /// <summary>Populates the panel from a freshly computed breakdown.</summary>
    public void Render(UsageBreakdown b)
    {
        WindowLine.Text = $"Rolling {b.WindowHours:0.#}h window · updated {b.Now.LocalDateTime:HH:mm:ss}";

        UsagePct.Text = $"{b.State.UsagePercent:0}%";
        GaugeLine.Text = $"{N(b.State.RollingTokens)} / {N(b.GaugeMax)} tokens (gauge max)";
        GaugeFill.Width = Math.Max(0, Math.Min(1, b.State.UsagePercent / 100.0)) * 308; // panel inner width

        // Colour the headline by severity.
        var color = b.State.UsagePercent >= 80 ? Color.FromRgb(0xFF, 0x6B, 0x6B)
                  : b.State.UsagePercent >= 50 ? Color.FromRgb(0xFF, 0xB0, 0x4B)
                  : Color.FromRgb(0x7F, 0xD1, 0x7F);
        UsagePct.Foreground = new SolidColorBrush(color);
        GaugeFill.Background = new SolidColorBrush(color);

        TInput.Text = N(b.InputTokens);
        TOutput.Text = N(b.OutputTokens);
        TCacheW.Text = N(b.CacheCreationTokens);
        TCacheR.Text = N(b.CacheReadTokens);
        TTotal.Text = N(b.State.RollingTokens);

        MsgLine.Text = $"{b.MessageCount} message{(b.MessageCount == 1 ? "" : "s")}";
        CostLine.Text = $"≈ ${b.EstimatedCostUsd:0.00}";

        ModelList.Children.Clear();
        if (b.ByModel.Count == 0)
        {
            ModelList.Children.Add(MutedRow("No activity in this window"));
        }
        else
        {
            foreach (var m in b.ByModel)
                ModelList.Children.Add(ModelRow(m));
        }

        Footnote.Text =
            "Estimate from local ~/.claude transcripts — tokens summed over the window vs your " +
            "configurable gauge max, cost from list prices. This is NOT your exact Claude account " +
            "limit: no API exposes a Pro/Max subscription's remaining quota. Drag the orb to move it.";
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
