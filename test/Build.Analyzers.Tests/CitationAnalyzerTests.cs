namespace Meadowlark.Foundation.Build.Analyzers.Tests;

// The snippets here cite rules on purpose, to show the analyzer finds them.
#pragma warning disable MF0005, MF0010

public sealed class CitationAnalyzerTests
{
    private static readonly CitationAnalyzer Analyzer = new();

    [Theory]
    [InlineData("// Sealed, per csharp 7.\npublic sealed class A { }", "csharp 7")]
    [InlineData("/// <summary>See AGENTS 13.</summary>\npublic sealed class A { }", "AGENTS 13")]
    [InlineData("/* angular 10 */ public sealed class A { }", "angular 10")]
    [InlineData("public static class A { public const string Note = \"follows csharp 9a\"; }", "csharp 9a")]
    [InlineData("public static class A { public const string Note = \"\"\"writing-rules 2\"\"\"; }", "writing-rules 2")]
    [InlineData("// Required by AGENTS.md rule 8.\npublic sealed class A { }", "AGENTS.md rule 8")]
    [InlineData("// See AGENTS.md, rule 8.\npublic sealed class A { }", "AGENTS.md, rule 8")]
    [InlineData("// Per rule 8 (AGENTS.md).\npublic sealed class A { }", "rule 8 (AGENTS.md)")]
    [InlineData("// Rule 12 of AGENTS.md says so.\npublic sealed class A { }", "Rule 12 of AGENTS.md")]
    [InlineData("// As rule 3 in csharp.md asks.\npublic sealed class A { }", "rule 3 in csharp.md")]
    [InlineData("// csharp.md 16 bans this.\npublic sealed class A { }", "csharp.md 16")]
    public async Task ARuleCitedInACommentOrStringIsReportedWhereItIs(string source, string cited) =>
        Assert.Equal([cited], await Snippet.ReportedTextAsync(Analyzer, source));

    [Theory]
    [InlineData("// The csharp rules ask for this.\npublic sealed class A { }")]
    [InlineData("public static class A { public const int Csharp = 7; }")]
    [InlineData("// The table in AGENTS.md lists every project.\npublic sealed class A { }")]
    [InlineData("// AGENTS.md, 2 tables and a map.\npublic sealed class A { }")]
    [InlineData("// Rule 8 of the tax code.\npublic sealed class A { }")]
    public async Task MentionsWithoutARuleNumberAreNotReported(string source) =>
        Assert.Empty(await Snippet.ReportedTextAsync(Analyzer, source));

    [Theory]
    [InlineData("// Kept for good (docs/plan-deletion.md).\npublic sealed class A { }", "docs/plan-deletion.md")]
    [InlineData("/// <summary>The ISK in the wallets (docs/plan-net-worth.md).</summary>\npublic sealed class A { }", "docs/plan-net-worth.md")]
    [InlineData("// Why: decision-serving-the-client.md.\npublic sealed class A { }", "decision-serving-the-client.md")]
    [InlineData("// Billed only while it runs (docs/suite-plan.md, \"Hosting\").\npublic sealed class A { }", "docs/suite-plan.md")]
    [InlineData("/* See docs/decisions/2026-12-05-batch-releases.md */ public sealed class A { }", "docs/decisions/2026-12-05-batch-releases.md")]
    public async Task APlanOrDecisionCitedInACommentIsReported(string source, string cited)
    {
        Assert.Equal([cited], await Snippet.ReportedTextAsync(Analyzer, source));
        Assert.Equal(CitationAnalyzer.DocumentDiagnosticId, Assert.Single(await Snippet.DiagnosticsAsync(Analyzer, source)).Id);
    }

    [Theory]
    [InlineData("public static class A { public const string Path = \"docs/plan-deletion.md\"; }")]
    [InlineData("// Operations are in docs/deployment.md.\npublic sealed class A { }")]
    [InlineData("// The plan is to retry once.\npublic sealed class A { }")]
    [InlineData("// Replanned-orders.md is a fixture name.\npublic sealed class A { }")]
    public async Task APathInAStringOrAMentionOfAPlanIsNotReported(string source) =>
        Assert.Empty(await Snippet.ReportedTextAsync(Analyzer, source));
}
