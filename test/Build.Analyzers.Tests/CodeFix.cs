using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace Meadowlark.Foundation.Build.Analyzers.Tests;

// Applies a code fix as the IDE does. Static because it contains only helpers.
internal static class CodeFix
{
    private static readonly MetadataReference CoreLibrary = MetadataReference.CreateFromFile(typeof(object).Assembly.Location);

    public static async Task<string> FixedAsync(
        DiagnosticAnalyzer analyzer,
        CodeFixProvider provider,
        string source,
        LanguageVersion version = LanguageVersion.Latest,
        params MetadataReference[] references)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var workspace = new AdhocWorkspace();
        var documents = AddProject(workspace, [source], version, references);
        var document = workspace.CurrentSolution.GetDocument(documents[0])!; // AddProject added it.

        var diagnostic = Assert.Single(await DiagnosticsAsync(analyzer, document.Project, cancellationToken));
        var actions = await ActionsAsync(provider, document, diagnostic, cancellationToken);

        var fixedSolution = await ApplyAsync(Assert.Single(actions), cancellationToken);
        return Assert.Single(await CheckedTextsAsync(analyzer, workspace.CurrentSolution, fixedSolution, documents, cancellationToken));
    }

    public static async Task<IReadOnlyList<string>> FixedAsync(DiagnosticAnalyzer analyzer, CodeFixProvider provider, IReadOnlyList<string> sources)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var workspace = new AdhocWorkspace();
        var documents = AddProject(workspace, sources, LanguageVersion.Latest, []);
        var project = workspace.CurrentSolution.GetDocument(documents[0])!.Project; // AddProject added it.

        var diagnostic = Assert.Single(await DiagnosticsAsync(analyzer, project, cancellationToken));
        var document = workspace.CurrentSolution.GetDocument(diagnostic.Location.SourceTree)!; // A diagnostic in a document.
        var actions = await ActionsAsync(provider, document, diagnostic, cancellationToken);

        var fixedSolution = await ApplyAsync(Assert.Single(actions), cancellationToken);
        return await CheckedTextsAsync(analyzer, workspace.CurrentSolution, fixedSolution, documents, cancellationToken);
    }

    public static async Task<IReadOnlyList<CodeAction>> ActionsAsync(DiagnosticAnalyzer analyzer, CodeFixProvider provider, string source)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var workspace = new AdhocWorkspace();
        var documents = AddProject(workspace, [source], LanguageVersion.Latest, []);
        var document = workspace.CurrentSolution.GetDocument(documents[0])!; // AddProject added it.

        var diagnostic = Assert.Single(await DiagnosticsAsync(analyzer, document.Project, cancellationToken));
        return await ActionsAsync(provider, document, diagnostic, cancellationToken);
    }

    public static async Task<IReadOnlyList<string>> FixedAllAsync(
        DiagnosticAnalyzer analyzer, CodeFixProvider provider, FixAllScope scope, IReadOnlyList<string> sources)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var workspace = new AdhocWorkspace();
        var documents = AddProject(workspace, sources, LanguageVersion.Latest, []);
        var document = workspace.CurrentSolution.GetDocument(documents[0])!; // AddProject added it.

        var diagnostics = await DiagnosticsAsync(analyzer, document.Project, cancellationToken);
        Assert.NotEmpty(diagnostics);
        var tree = await document.GetSyntaxTreeAsync(cancellationToken);
        var first = diagnostics.First(diagnostic => diagnostic.Location.SourceTree == tree);
        var key = Assert.Single(await ActionsAsync(provider, document, first, cancellationToken)).EquivalenceKey;

        var context = new FixAllContext(
            document, provider, scope, key, provider.FixableDiagnosticIds, new AnalyzerDiagnostics(analyzer), cancellationToken);
        var fixAll = await provider.GetFixAllProvider()!.GetFixAsync(context); // The provider fixes all, as its tests check.
        Assert.NotNull(fixAll);

        return await CheckedTextsAsync(analyzer, workspace.CurrentSolution, await ApplyAsync(fixAll, cancellationToken), documents, cancellationToken);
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

    private static List<DocumentId> AddProject(
        AdhocWorkspace workspace, IReadOnlyList<string> sources, LanguageVersion version, MetadataReference[] references)
    {
        var project = workspace.AddProject(ProjectInfo.Create(
            ProjectId.CreateNewId(),
            VersionStamp.Default,
            "Snippet",
            "Snippet",
            LanguageNames.CSharp,
            compilationOptions: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary),
            parseOptions: new CSharpParseOptions(version),
            metadataReferences: [CoreLibrary, .. references]));

        // Without this, the formatter ends the lines it adds as the system does: with CRLF on Windows. The settings
        // apply only to a document with a path under theirs.
        var settings = DocumentInfo.Create(
            DocumentId.CreateNewId(project.Id),
            ".editorconfig",
            loader: TextLoader.From(TextAndVersion.Create(SourceText.From("root = true\n[*.cs]\nend_of_line = lf\n"), VersionStamp.Default)),
            filePath: Path.Combine(AppContext.BaseDirectory, ".editorconfig"));
        Assert.True(workspace.TryApplyChanges(workspace.CurrentSolution.AddAnalyzerConfigDocuments([settings])));
        return [.. sources.Select((source, index) => workspace.AddDocument(DocumentInfo.Create(
            DocumentId.CreateNewId(project.Id),
            $"Snippet{index}.cs",
            loader: TextLoader.From(TextAndVersion.Create(SourceText.From(source), VersionStamp.Default)),
            filePath: Path.Combine(AppContext.BaseDirectory, $"Snippet{index}.cs"))).Id)];
    }

    private static async Task<ImmutableArray<Diagnostic>> DiagnosticsAsync(
        DiagnosticAnalyzer analyzer, Project project, CancellationToken cancellationToken)
    {
        var compilation = (await project.GetCompilationAsync(cancellationToken))!; // A C# project always has one.
        var errors = compilation.GetDiagnostics(cancellationToken).Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        Assert.True(errors.Count == 0, $"The code does not compile: {string.Join("; ", errors)}");
        return await compilation.WithAnalyzers([analyzer]).GetAnalyzerDiagnosticsAsync(cancellationToken);
    }

    private static async Task<IReadOnlyList<CodeAction>> ActionsAsync(
        CodeFixProvider provider, Document document, Diagnostic diagnostic, CancellationToken cancellationToken)
    {
        var actions = new List<CodeAction>();
        await provider.RegisterCodeFixesAsync(new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), cancellationToken));
        return actions;
    }

    private static async Task<Solution> ApplyAsync(CodeAction action, CancellationToken cancellationToken)
    {
        var operations = await action.GetOperationsAsync(cancellationToken);
        return Assert.IsType<ApplyChangesOperation>(Assert.Single(operations)).ChangedSolution;
    }

    private static async Task<IReadOnlyList<string>> CheckedTextsAsync(
        DiagnosticAnalyzer analyzer, Solution original, Solution solution, List<DocumentId> documents, CancellationToken cancellationToken)
    {
        var project = solution.GetDocument(documents[0])!.Project; // The fix changes documents, never removes one.
        Assert.Empty(await DiagnosticsAsync(analyzer, project, cancellationToken));
        Assert.Equal(
            await BoundConstructorsAsync(original, documents, cancellationToken),
            await BoundConstructorsAsync(solution, documents, cancellationToken));

        var texts = new List<string>();
        foreach (var id in documents)
        {
            texts.Add((await solution.GetDocument(id)!.GetTextAsync(cancellationToken)).ToString()); // As above.
        }

        return texts;
    }

    private static async Task<IReadOnlyList<string>> BoundConstructorsAsync(Solution solution, List<DocumentId> documents, CancellationToken cancellationToken)
    {
        var constructors = new List<string>();
        foreach (var id in documents)
        {
            var document = solution.GetDocument(id)!; // As above.
            var model = (await document.GetSemanticModelAsync(cancellationToken))!; // A C# document always has one.
            var root = await document.GetSyntaxRootAsync(cancellationToken);
            constructors.AddRange(root!.DescendantNodes().OfType<BaseObjectCreationExpressionSyntax>() // As above.
                .Select(creation => model.GetSymbolInfo(creation, cancellationToken).Symbol?.ToDisplayString() ?? "nothing"));
        }

        return constructors;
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
