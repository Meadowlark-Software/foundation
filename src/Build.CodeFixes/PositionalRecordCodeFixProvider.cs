using System.Collections.Immutable;
using System.Composition;
using Meadowlark.Foundation.Build.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Meadowlark.Foundation.Build.CodeFixes;

// Public: the IDE and dotnet format find a code fix by its export attribute and create it from a consumer's analyzers.
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(PositionalRecordCodeFixProvider))]
[Shared]
public sealed class PositionalRecordCodeFixProvider : CodeFixProvider
{
    private const string Title = "Name each argument";

    public override ImmutableArray<string> FixableDiagnosticIds => [PositionalRecordAnalyzer.DiagnosticId];

    // One pass per document, so a call nested in another's argument is named along with it rather than dropped as a
    // conflicting edit, as the batch fixer would.
    public override FixAllProvider GetFixAllProvider() =>
        FixAllProvider.Create(async (context, document, diagnostics) =>
            await NameArgumentsAsync(document, diagnostics, context.CancellationToken).ConfigureAwait(false));

    public override Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        foreach (var diagnostic in context.Diagnostics)
        {
            context.RegisterCodeFix(
                CodeAction.Create(
                    Title,
                    cancellationToken => NameArgumentsAsync(context.Document, [diagnostic], cancellationToken),
                    equivalenceKey: Title),
                diagnostic);
        }

        return Task.CompletedTask;
    }

    private static async Task<Document> NameArgumentsAsync(
        Document document, ImmutableArray<Diagnostic> diagnostics, CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        var model = await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
        if (root is null || model is null)
        {
            return document;
        }

        var constructors = new Dictionary<ArgumentListSyntax, IMethodSymbol>();
        foreach (var diagnostic in diagnostics)
        {
            if (root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true)
                    .FirstAncestorOrSelf<BaseObjectCreationExpressionSyntax>() is { ArgumentList: { } arguments } creation
                && model.GetSymbolInfo(creation, cancellationToken).Symbol is IMethodSymbol constructor)
            {
                constructors[arguments] = constructor;
            }
        }

        // The callback gets each list with the lists nested in it already rewritten, which keeps its arguments' count.
        return document.WithSyntaxRoot(root.ReplaceNodes(
            constructors.Keys, (original, rewritten) => NameArguments(rewritten, constructors[original].Parameters)));
    }

    private static ArgumentListSyntax NameArguments(ArgumentListSyntax list, ImmutableArray<IParameterSymbol> parameters)
    {
        var arguments = list.Arguments;
        var expanded = parameters.Length > 0 && parameters[parameters.Length - 1].IsParams ? parameters.Length - 1 : int.MaxValue;
        var named = new List<ArgumentSyntax>(arguments.Count);

        // A positional argument after a named one is legal only where every argument before it is in its own position,
        // so an argument passed by position is always the one at its index.
        for (var index = 0; index < arguments.Count; index++)
        {
            var argument = arguments[index];
            if (argument.NameColon is not null || index >= parameters.Length)
            {
                named.Add(argument);
            }
            else if (index < expanded || index == arguments.Count - 1)
            {
                named.Add(WithName(argument, parameters[index].Name));
            }
            else
            {
                named.Add(WithName(Collected(list, index), parameters[expanded].Name));
                break;
            }
        }

        return list.WithArguments(SyntaxFactory.SeparatedList(named, arguments.GetSeparators().Take(named.Count - 1)));
    }

    // A name can take only one argument, so the elements of an expanded params list become one collection expression,
    // which builds the same collection the compiler built from them.
    private static ArgumentSyntax Collected(ArgumentListSyntax list, int first)
    {
        var elements = list.Arguments.Skip(first).ToList();
        var leading = elements[0].GetLeadingTrivia();
        var trailing = elements[elements.Count - 1].GetTrailingTrivia();
        elements[0] = elements[0].WithoutLeadingTrivia();
        elements[elements.Count - 1] = elements[elements.Count - 1].WithoutTrailingTrivia();

        var collection = SyntaxFactory.CollectionExpression(
            SyntaxFactory.Token(leading, SyntaxKind.OpenBracketToken, SyntaxTriviaList.Empty),
            SyntaxFactory.SeparatedList<CollectionElementSyntax>(
                elements.Select(element => SyntaxFactory.ExpressionElement(element.Expression)),
                list.Arguments.GetSeparators().Skip(first).Take(elements.Count - 1)),
            SyntaxFactory.Token(SyntaxTriviaList.Empty, SyntaxKind.CloseBracketToken, trailing));
        return SyntaxFactory.Argument(collection);
    }

    // The argument's leading trivia, such as its line's indentation or a comment before it, goes before the name.
    private static ArgumentSyntax WithName(ArgumentSyntax argument, string name)
    {
        var identifier = SyntaxFacts.GetKeywordKind(name) == SyntaxKind.None
            ? SyntaxFactory.Identifier(name)
            : SyntaxFactory.Identifier(SyntaxTriviaList.Empty, SyntaxKind.IdentifierToken, "@" + name, name, SyntaxTriviaList.Empty);
        var nameColon = SyntaxFactory.NameColon(SyntaxFactory.IdentifierName(identifier))
            .WithLeadingTrivia(argument.GetLeadingTrivia())
            .WithTrailingTrivia(SyntaxFactory.Space);
        return argument.WithoutLeadingTrivia().WithNameColon(nameColon);
    }
}
