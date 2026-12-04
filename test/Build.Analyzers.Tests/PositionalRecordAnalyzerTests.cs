namespace Meadowlark.Foundation.Build.Analyzers.Tests;

public sealed class PositionalRecordAnalyzerTests
{
    private static readonly PositionalRecordAnalyzer Analyzer = new();

    [Theory]
    [InlineData("public sealed record Wide(int A, int B, int C, int D);", "Wide")]
    [InlineData("public readonly record struct Wide(int A, int B, int C, int D);", "Wide")]
    public async Task ARecordWithMoreThanThreePositionalParametersIsReported(string source, string reported) =>
        Assert.Equal([reported], await Snippet.ReportedTextAsync(Analyzer, source));

    [Theory]
    [InlineData("public sealed record Narrow(int A, int B, int C);")]
    [InlineData("public sealed record Named { public required int A { get; init; } }")]
    [InlineData("public sealed class Service(int a, int b, int c, int d);")]
    public async Task ARecordWithThreeOrFewerParametersAndNonRecordsAreNotReported(string source) =>
        Assert.Empty(await Snippet.ReportedTextAsync(Analyzer, source));
}
