using System.Collections.Immutable;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Meadowlark.Foundation.Actors.Generators.Tests;

/// <summary>What the analyzers report about a snippet, together with what the generator wrote for it.</summary>
/// <remarks>Static: each run starts afresh.</remarks>
internal static class AnalyzerRun
{
    private static readonly ImmutableArray<DiagnosticAnalyzer> Analyzers =
        [new UnsafeTellAnalyzer(), new UnsavedAnalyzer(), new SharedWithWorkAnalyzer(), new WaitingAnalyzer(), new OverwrittenAnalyzer(), new QuestionAnalyzer(),
            new LostReplyAnalyzer(), new LostWorkAnalyzer(), new PublisherAnalyzer(), new ProjectionAnalyzer(), new LaggingAnalyzer(), new IgnoredOutcomeAnalyzer()];

    /// <returns>Each report, as its ID and message, in the order of the source.</returns>
    public static async Task<IReadOnlyList<string>> OfAsync(string source)
    {
        var run = GeneratorRun.Of(source);
        Assert.Empty(run.Reported);
        Assert.Empty(run.CompileErrors);

        var reported = await run.Output.WithAnalyzers(Analyzers).GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken);
        return
        [
            .. reported.OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start)
                .Select(diagnostic => $"{diagnostic.Id} {diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture)}"),
        ];
    }
}
