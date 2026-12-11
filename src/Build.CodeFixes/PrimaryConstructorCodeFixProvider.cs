using System.Collections.Immutable;
using System.Composition;
using Meadowlark.Foundation.Build.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Meadowlark.Foundation.Build.CodeFixes;

// Public: the IDE and dotnet format find a code fix by its export attribute and create it from a consumer's analyzers.
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(PrimaryConstructorCodeFixProvider))]
[Shared]
public sealed class PrimaryConstructorCodeFixProvider : CodeFixProvider
{
    private const string Title = "Take the parameters through a constructor";

    public override ImmutableArray<string> FixableDiagnosticIds => [PrimaryConstructorAnalyzer.DiagnosticId];

    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        foreach (var diagnostic in context.Diagnostics)
        {
            if (root?.FindNode(diagnostic.Location.SourceSpan).FirstAncestorOrSelf<ClassDeclarationSyntax>() is not { } type)
            {
                continue;
            }

            var converted = await PrimaryConstructorConversion.ConvertAsync(context.Document, type, context.CancellationToken)
                .ConfigureAwait(false);
            if (converted is not null)
            {
                context.RegisterCodeFix(CodeAction.Create(Title, _ => Task.FromResult(converted), equivalenceKey: Title), diagnostic);
            }
        }
    }
}
