using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Meadowlark.Foundation.Actors.Generators.Tests;

/// <summary>What the generator made of a snippet, and whether the snippet then compiles.</summary>
internal sealed record GeneratorRun(IReadOnlyList<Diagnostic> Reported, IReadOnlyList<Diagnostic> CompileErrors, Compilation Output)
{
    private const string Usings = """
        using System.Threading.Tasks;
        using Meadowlark.Foundation.Actors;

        """;

    // The runtime's own assemblies, the Actors package's among them, as the test process loaded them.
    private static readonly MetadataReference[] References =
    [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path)),
    ];

    /// <summary>Gets what was generated, one file after another.</summary>
    public string Generated => string.Concat(Output.SyntaxTrees.Skip(1).Select(tree => tree.ToString()));

    /// <summary>Gets the shapes the build would record.</summary>
    public IReadOnlyList<string> Shapes =>
    [
        .. Output.SyntaxTrees.Where(tree => Path.GetFileName(tree.FilePath) == "ActorShapes.g.cs")
            .SelectMany(tree => tree.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries))
            .Skip(1)
            .Select(line => line["// ".Length..]),
    ];

    public IReadOnlyList<string> ReportedIds => [.. Reported.Select(diagnostic => diagnostic.Id)];

    /// <param name="source">The snippet.</param>
    /// <param name="recorded">The lines of its ActorShapes.txt, if it has one.</param>
    /// <param name="isServer">Whether a build server builds it.</param>
    public static GeneratorRun Of(string source, IEnumerable<string>? recorded = null, bool isServer = false)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var tree = CSharpSyntaxTree.ParseText(
            Usings + source, new CSharpParseOptions(LanguageVersion.Latest), cancellationToken: cancellationToken);
        var compilation = CSharpCompilation.Create(
            "Snippet",
            [tree],
            References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        CSharpGeneratorDriver.Create(new ActorGenerator())
            .AddAdditionalTexts(recorded is null ? [] : [new RecordedShapes(recorded)])
            .WithUpdatedAnalyzerConfigOptions(new BuildOptions(isServer))
            .RunGeneratorsAndUpdateCompilation(compilation, out var output, out var reported, cancellationToken);

        return new GeneratorRun(
            Reported: reported,
            CompileErrors: [.. output.GetDiagnostics(cancellationToken).Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)],
            Output: output);
    }
}
