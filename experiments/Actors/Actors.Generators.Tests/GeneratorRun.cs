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

    public IReadOnlyList<string> ReportedIds => [.. Reported.Select(diagnostic => diagnostic.Id)];

    public static GeneratorRun Of(string source)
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
            .RunGeneratorsAndUpdateCompilation(compilation, out var output, out var reported, cancellationToken);

        return new GeneratorRun(
            Reported: reported,
            CompileErrors: [.. output.GetDiagnostics(cancellationToken).Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)],
            Output: output);
    }
}
