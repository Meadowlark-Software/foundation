namespace Meadowlark.Foundation.Build.Analyzers.Tests;

// The snippets here cite rules on purpose, to show the analyzer finds them.
#pragma warning disable MF0005

public sealed class CitationAnalyzerTests
{
    private static readonly CitationAnalyzer Analyzer = new();

    [Theory]
    [InlineData("// Sealed, per csharp 7.\npublic sealed class A { }", "csharp 7")]
    [InlineData("/// <summary>See AGENTS 13.</summary>\npublic sealed class A { }", "AGENTS 13")]
    [InlineData("/* angular 10 */ public sealed class A { }", "angular 10")]
    [InlineData("public static class A { public const string Note = \"follows csharp 9a\"; }", "csharp 9a")]
    [InlineData("public static class A { public const string Note = \"\"\"writing-rules 2\"\"\"; }", "writing-rules 2")]
    public async Task ARuleCitedInACommentOrStringIsReportedWhereItIs(string source, string cited) =>
        Assert.Equal([cited], await Snippet.ReportedTextAsync(Analyzer, source));

    [Theory]
    [InlineData("// The csharp rules ask for this.\npublic sealed class A { }")]
    [InlineData("public static class A { public const int Csharp = 7; }")]
    public async Task MentionsWithoutARuleNumberAreNotReported(string source) =>
        Assert.Empty(await Snippet.ReportedTextAsync(Analyzer, source));
}
