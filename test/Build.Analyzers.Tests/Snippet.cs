using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Meadowlark.Foundation.Build.Analyzers.Tests;

/// <summary>Compiles a piece of C# against the core library, as a program when it has top-level statements, and runs an analyzer over it.</summary>
internal static class Snippet
{
    private static readonly MetadataReference CoreLibrary = MetadataReference.CreateFromFile(typeof(object).Assembly.Location);

    /// <summary>The text of each place the analyzer reports in <paramref name="source"/>, in source order.</summary>
    public static async Task<IReadOnlyList<string>> ReportedTextAsync(
        DiagnosticAnalyzer analyzer, string source, BuildProperties? properties = null) =>
        [.. (await DiagnosticsAsync(analyzer, source, properties)).Select(diagnostic => source.Substring(
            diagnostic.Location.SourceSpan.Start, diagnostic.Location.SourceSpan.Length))];

    /// <summary>The analyzer's diagnostics for <paramref name="source"/>, in source order.</summary>
    public static async Task<IReadOnlyList<Diagnostic>> DiagnosticsAsync(
        DiagnosticAnalyzer analyzer, string source, BuildProperties? properties = null)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var tree = CSharpSyntaxTree.ParseText(source, cancellationToken: cancellationToken);

        // A snippet of top-level statements is a program; any other is a library.
        var kind = (await tree.GetRootAsync(cancellationToken)).ChildNodes().OfType<GlobalStatementSyntax>().Any()
            ? OutputKind.ConsoleApplication
            : OutputKind.DynamicallyLinkedLibrary;
        var compilation = CSharpCompilation.Create("Snippet", [tree], [CoreLibrary], new CSharpCompilationOptions(kind));

        var errors = compilation.GetDiagnostics(cancellationToken).Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        Assert.True(errors.Count == 0, $"The snippet does not compile: {string.Join("; ", errors)}");

        var options = new AnalyzerOptions([], properties ?? BuildProperties.None);
        var diagnostics = await compilation
            .WithAnalyzers([analyzer], options)
            .GetAnalyzerDiagnosticsAsync(cancellationToken);
        return [.. diagnostics.OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start)];
    }
}
