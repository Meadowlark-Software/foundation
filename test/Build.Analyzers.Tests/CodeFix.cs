using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace Meadowlark.Foundation.Build.Analyzers.Tests;

// Applies a code fix as the IDE does, in a workspace of one project holding each source as a document, then checks
// that what it wrote compiles and is no longer reported.
internal static class CodeFix
{
    private static readonly MetadataReference CoreLibrary = MetadataReference.CreateFromFile(typeof(object).Assembly.Location);

    public static async Task<string> FixedAsync(
        DiagnosticAnalyzer analyzer, CodeFixProvider provider, string source, params MetadataReference[] references)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var workspace = new AdhocWorkspace();
        var documents = AddProject(workspace, [source], references);
        var document = workspace.CurrentSolution.GetDocument(documents[0])!; // AddProject added it.

        var diagnostics = await DiagnosticsAsync(analyzer, document.Project, cancellationToken);
        var diagnostic = Assert.Single(diagnostics);
        var actions = new List<CodeAction>();
        await provider.RegisterCodeFixesAsync(new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), cancellationToken));

        var fixedSolution = await ApplyAsync(Assert.Single(actions), cancellationToken);
        return Assert.Single(await CheckedTextsAsync(analyzer, fixedSolution, documents, cancellationToken));
    }

    public static async Task<IReadOnlyList<string>> FixedAllAsync(
        DiagnosticAnalyzer analyzer, CodeFixProvider provider, FixAllScope scope, IReadOnlyList<string> sources)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var workspace = new AdhocWorkspace();
        var documents = AddProject(workspace, sources, []);
        var document = workspace.CurrentSolution.GetDocument(documents[0])!; // AddProject added it.

        var diagnostics = await DiagnosticsAsync(analyzer, document.Project, cancellationToken);
        Assert.NotEmpty(diagnostics);
        var actions = new List<CodeAction>();
        await provider.RegisterCodeFixesAsync(new CodeFixContext(document, diagnostics[0], (action, _) => actions.Add(action), cancellationToken));
        var key = Assert.Single(actions).EquivalenceKey;

        var context = new FixAllContext(
            document, provider, scope, key, provider.FixableDiagnosticIds, new AnalyzerDiagnostics(analyzer), cancellationToken);
        var fixAll = await provider.GetFixAllProvider()!.GetFixAsync(context); // The provider fixes all, as its tests check.
        Assert.NotNull(fixAll);

        return await CheckedTextsAsync(analyzer, await ApplyAsync(fixAll, cancellationToken), documents, cancellationToken);
    }

    public static MetadataReference Library(string source)
    {
        var compilation = CSharpCompilation.Create(
            "Library",
            [CSharpSyntaxTree.ParseText(source)],
            [CoreLibrary],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using var image = new MemoryStream();
        var emitted = compilation.Emit(image);
        Assert.True(emitted.Success, $"The library does not compile: {string.Join("; ", emitted.Diagnostics)}");
        return MetadataReference.CreateFromImage(image.ToArray());
    }

    private static List<DocumentId> AddProject(AdhocWorkspace workspace, IReadOnlyList<string> sources, MetadataReference[] references)
    {
        var project = workspace.AddProject(ProjectInfo.Create(
            ProjectId.CreateNewId(),
            VersionStamp.Default,
            "Snippet",
            "Snippet",
            LanguageNames.CSharp,
            compilationOptions: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary),
            metadataReferences: [CoreLibrary, .. references]));
        return [.. sources.Select((source, index) => workspace.AddDocument(project.Id, $"Snippet{index}.cs", SourceText.From(source)).Id)];
    }

    private static async Task<ImmutableArray<Diagnostic>> DiagnosticsAsync(
        DiagnosticAnalyzer analyzer, Project project, CancellationToken cancellationToken)
    {
        var compilation = (await project.GetCompilationAsync(cancellationToken))!; // A C# project always has one.
        var errors = compilation.GetDiagnostics(cancellationToken).Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        Assert.True(errors.Count == 0, $"The code does not compile: {string.Join("; ", errors)}");
        return await compilation.WithAnalyzers([analyzer]).GetAnalyzerDiagnosticsAsync(cancellationToken);
    }

    private static async Task<Solution> ApplyAsync(CodeAction action, CancellationToken cancellationToken)
    {
        var operations = await action.GetOperationsAsync(cancellationToken);
        return Assert.IsType<ApplyChangesOperation>(Assert.Single(operations)).ChangedSolution;
    }

    private static async Task<IReadOnlyList<string>> CheckedTextsAsync(
        DiagnosticAnalyzer analyzer, Solution solution, List<DocumentId> documents, CancellationToken cancellationToken)
    {
        var project = solution.GetDocument(documents[0])!.Project; // The fix changes documents, never removes one.
        Assert.Empty(await DiagnosticsAsync(analyzer, project, cancellationToken));

        var texts = new List<string>();
        foreach (var id in documents)
        {
            texts.Add((await solution.GetDocument(id)!.GetTextAsync(cancellationToken)).ToString()); // As above.
        }

        return texts;
    }

    private sealed class AnalyzerDiagnostics : FixAllContext.DiagnosticProvider
    {
        private readonly DiagnosticAnalyzer _analyzer;

        public AnalyzerDiagnostics(DiagnosticAnalyzer analyzer)
        {
            _analyzer = analyzer;
        }

        public override async Task<IEnumerable<Diagnostic>> GetDocumentDiagnosticsAsync(Document document, CancellationToken cancellationToken)
        {
            var tree = await document.GetSyntaxTreeAsync(cancellationToken);
            return (await DiagnosticsAsync(_analyzer, document.Project, cancellationToken)).Where(d => d.Location.SourceTree == tree);
        }

        public override async Task<IEnumerable<Diagnostic>> GetProjectDiagnosticsAsync(Project project, CancellationToken cancellationToken) =>
            (await DiagnosticsAsync(_analyzer, project, cancellationToken)).Where(d => !d.Location.IsInSource);

        public override async Task<IEnumerable<Diagnostic>> GetAllDiagnosticsAsync(Project project, CancellationToken cancellationToken) =>
            await DiagnosticsAsync(_analyzer, project, cancellationToken);
    }
}
