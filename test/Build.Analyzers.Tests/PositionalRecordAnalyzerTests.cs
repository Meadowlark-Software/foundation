namespace Meadowlark.Foundation.Build.Analyzers.Tests;

public sealed class PositionalRecordAnalyzerTests
{
    private static readonly PositionalRecordAnalyzer Analyzer = new();

    private const string Wide = "public sealed record Wide(int A, int B, int C, int D);\n";

    [Theory]
    [InlineData(Wide + "public static class Make { public static Wide It() => new Wide(1, 2, 3, 4); }", "Wide")]
    [InlineData(Wide + "public static class Make { public static Wide It() => new Wide(A: 1, B: 2, C: 3, 4); }", "Wide")]
    [InlineData(Wide + "public static class Make { public static Wide It() => new(1, 2, 3, 4); }", "new")]
    [InlineData(
        "public readonly record struct Wide(int A, int B, int C, int D);\n" +
        "public static class Make { public static Wide It() => new Wide(1, 2, 3, 4); }",
        "Wide")]
    public async Task ALongPositionalRecordBuiltWithAnArgumentByPositionIsReported(string source, string reported) =>
        Assert.Equal([reported], await Snippet.ReportedTextAsync(Analyzer, source));

    [Theory]
    [InlineData(Wide)]
    [InlineData(Wide + "public static class Make { public static Wide It() => new Wide(A: 1, B: 2, C: 3, D: 4); }")]
    [InlineData(Wide + "public static class Make { public static Wide It() => new(D: 4, C: 3, B: 2, A: 1); }")]
    [InlineData(Wide + "public static class Make { public static Wide It(Wide wide) => wide with { A = 1, B = 2, C = 3, D = 4 }; }")]
    [InlineData(
        "public sealed record Narrow(int A, int B, int C);\n" +
        "public static class Make { public static Narrow It() => new Narrow(1, 2, 3); }")]
    [InlineData(
        "public sealed record Shaped(int A) { public Shaped(int a, int b, int c, int d) : this(a + b + c + d) { } }\n" +
        "public static class Make { public static Shaped It() => new Shaped(1, 2, 3, 4); }")]
    [InlineData(
        "public sealed class Service(int a, int b, int c, int d) { public int Sum => a + b + c + d; }\n" +
        "public static class Make { public static Service It() => new Service(1, 2, 3, 4); }")]
    public async Task ADeclarationNamedArgumentsWithShortRecordsAndOtherConstructorsAreNotReported(string source) =>
        Assert.Empty(await Snippet.ReportedTextAsync(Analyzer, source));
}
