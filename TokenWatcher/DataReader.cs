using System.IO;
using System.Text.Json;

namespace TokenWatcher;

/// <summary>One parsed transcript message: when it happened, its token breakdown, and the model.</summary>
public readonly record struct UsageRecord(
    DateTimeOffset Timestamp,
    long InputTokens,
    long OutputTokens,
    long CacheCreationTokens,
    long CacheReadTokens,
    string Model)
{
    /// <summary>All token types summed — the figure the gauge drains against.</summary>
    public long Tokens => InputTokens + OutputTokens + CacheCreationTokens + CacheReadTokens;
}

/// <summary>
/// Reads Claude Code transcript files (<c>%USERPROFILE%\.claude\projects\**\*.jsonl</c>) and
/// extracts per-message token usage. Read-only and deliberately tolerant: missing folders,
/// locked files, and malformed lines are skipped rather than thrown, so the orb keeps running
/// whether or not Claude Code is installed or active.
/// </summary>
public sealed class DataReader
{
    private readonly string _projectsRoot;

    public DataReader(string? projectsRoot = null)
    {
        _projectsRoot = projectsRoot ?? DefaultProjectsRoot();
    }

    public string ProjectsRoot => _projectsRoot;

    public static string DefaultProjectsRoot() =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".claude", "projects");

    /// <summary>
    /// Reads every readable record across all transcript files. Never throws; returns an empty
    /// list when the directory is absent or nothing can be read.
    /// </summary>
    public IReadOnlyList<UsageRecord> ReadRecords()
    {
        var records = new List<UsageRecord>();
        if (!Directory.Exists(_projectsRoot))
            return records;

        IEnumerable<string> files;
        try
        {
            files = Directory.EnumerateFiles(_projectsRoot, "*.jsonl", SearchOption.AllDirectories);
        }
        catch
        {
            return records;
        }

        foreach (var file in files)
        {
            try
            {
                // Share read/write so we don't fight Claude Code writing the active transcript.
                using var stream = new FileStream(
                    file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var reader = new StreamReader(stream);
                string? line;
                while ((line = reader.ReadLine()) is not null)
                {
                    var rec = ParseLine(line);
                    if (rec is not null)
                        records.Add(rec.Value);
                }
            }
            catch
            {
                // Locked / deleted mid-read / permission denied: skip this file, keep going.
            }
        }

        return records;
    }

    /// <summary>
    /// Parses a single JSONL line into a <see cref="UsageRecord"/>, or returns null if the line
    /// isn't valid JSON, has no usable timestamp, or carries no token usage. Pure (no IO) so it
    /// can be unit-tested directly.
    /// </summary>
    public static UsageRecord? ParseLine(string? line)
    {
        if (string.IsNullOrWhiteSpace(line))
            return null;

        try
        {
            using var doc = JsonDocument.Parse(line);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return null;

            if (!root.TryGetProperty("timestamp", out var tsEl) ||
                tsEl.ValueKind != JsonValueKind.String ||
                !DateTimeOffset.TryParse(tsEl.GetString(), out var ts))
            {
                return null;
            }

            if (!root.TryGetProperty("message", out var msg) ||
                msg.ValueKind != JsonValueKind.Object ||
                !msg.TryGetProperty("usage", out var usage) ||
                usage.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            long input = ReadLong(usage, "input_tokens");
            long output = ReadLong(usage, "output_tokens");
            long cacheCreate = ReadLong(usage, "cache_creation_input_tokens");
            long cacheRead = ReadLong(usage, "cache_read_input_tokens");

            if (input + output + cacheCreate + cacheRead <= 0)
                return null;

            string model = "unknown";
            if (msg.TryGetProperty("model", out var modelEl) && modelEl.ValueKind == JsonValueKind.String)
                model = modelEl.GetString() ?? "unknown";

            return new UsageRecord(ts, input, output, cacheCreate, cacheRead, model);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static long ReadLong(JsonElement obj, string name)
    {
        if (obj.TryGetProperty(name, out var el) &&
            el.ValueKind == JsonValueKind.Number &&
            el.TryGetInt64(out var v) &&
            v > 0)
        {
            return v;
        }
        return 0;
    }
}
