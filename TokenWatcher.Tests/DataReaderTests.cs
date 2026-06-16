using TokenWatcher;

namespace TokenWatcher.Tests;

public class DataReaderTests
{
    [Fact]
    public void Parses_valid_line_and_sums_all_token_fields()
    {
        string line = """
        {"timestamp":"2026-06-14T22:53:23.000Z","type":"assistant","message":{"model":"claude-opus-4-8","usage":{"input_tokens":100,"output_tokens":50,"cache_creation_input_tokens":10,"cache_read_input_tokens":5}}}
        """;

        var rec = DataReader.ParseLine(line);

        Assert.NotNull(rec);
        Assert.Equal(165, rec!.Value.Tokens);
        Assert.Equal(2026, rec.Value.Timestamp.Year);
    }

    [Fact]
    public void Missing_optional_token_fields_default_to_zero()
    {
        string line = """
        {"timestamp":"2026-06-14T22:53:23Z","message":{"usage":{"input_tokens":42,"output_tokens":8}}}
        """;

        var rec = DataReader.ParseLine(line);

        Assert.NotNull(rec);
        Assert.Equal(50, rec!.Value.Tokens);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not json at all")]
    [InlineData("{ broken json ")]
    [InlineData("[1,2,3]")] // valid JSON but not an object
    public void Malformed_or_empty_lines_return_null(string line)
    {
        Assert.Null(DataReader.ParseLine(line));
    }

    [Fact]
    public void Line_without_timestamp_returns_null()
    {
        string line = """{"message":{"usage":{"input_tokens":10}}}""";
        Assert.Null(DataReader.ParseLine(line));
    }

    [Fact]
    public void Line_without_usage_returns_null()
    {
        string line = """{"timestamp":"2026-06-14T22:53:23Z","type":"user","message":{"role":"user"}}""";
        Assert.Null(DataReader.ParseLine(line));
    }

    [Fact]
    public void Line_with_zero_tokens_returns_null()
    {
        string line = """{"timestamp":"2026-06-14T22:53:23Z","message":{"usage":{"input_tokens":0,"output_tokens":0}}}""";
        Assert.Null(DataReader.ParseLine(line));
    }

    [Fact]
    public void Reading_missing_directory_returns_empty_not_throws()
    {
        var reader = new DataReader(Path.Combine(Path.GetTempPath(), "tokenwatcher_does_not_exist_" + Guid.NewGuid()));
        var records = reader.ReadRecords();
        Assert.Empty(records);
    }
}
