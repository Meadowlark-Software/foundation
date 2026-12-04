namespace Meadowlark.Foundation.Build.Analyzers.Tests;

public sealed class StaticStateAnalyzerTests
{
    private const string MutableField = "public static class Counter { private static int _count; public static int Next() => ++_count; }";

    private static readonly StaticStateAnalyzer Analyzer = new();

    [Theory]
    [InlineData(MutableField, "_count")]
    [InlineData("public static class Settings { public static string Name { get; set; } = \"\"; }", "Name")]
    public async Task AStaticFieldOrPropertyThatCanChangeIsReported(string source, string reported) =>
        Assert.Equal([reported], await Snippet.ReportedTextAsync(Analyzer, source));

    [Theory]
    [InlineData("public static class Limits { public const int Max = 3; }")]
    [InlineData("public static class Table { private static readonly int[] Primes = [2, 3, 5]; public static int First => Primes[0]; }")]
    [InlineData("public static class Settings { public static string Name { get; } = \"\"; }")]
    [InlineData("public sealed class Counter { private int _count; public int Next() => ++_count; }")]
    public async Task ConstantsReadonlyFieldsGetOnlyPropertiesAndInstanceStateAreNotReported(string source) =>
        Assert.Empty(await Snippet.ReportedTextAsync(Analyzer, source));

    [Theory]
    [MemberData(nameof(TestCodeTheories.MarkingProperties), MemberType = typeof(TestCodeTheories))]
    public async Task TestCodeIsSkipped(string property) =>
        Assert.Empty(await Snippet.ReportedTextAsync(Analyzer, MutableField, TestCodeTheories.Marking(property)));
}
