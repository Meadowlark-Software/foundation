using System.Collections.Immutable;
using System.Composition;
using System.Globalization;
using Meadowlark.Foundation.Build.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Meadowlark.Foundation.Build.CodeFixes;

// Public: the IDE and dotnet format find a code fix by its export attribute and create it from a consumer's analyzers.
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(PositionalRecordCodeFixProvider))]
[Shared]
public sealed class PositionalRecordCodeFixProvider : CodeFixProvider
{
    private const string Title = "Name each argument";

    // The width a named call wraps past when the repository sets no max_line_length, and the indentation it wraps to
    // when it sets no indent_size.
    private const int StandardWidth = 120;
    private const int StandardIndent = 4;

    public override ImmutableArray<string> FixableDiagnosticIds => [PositionalRecordAnalyzer.DiagnosticId];

    // One pass per document, so a call nested in another's argument is named along with it rather than dropped as a
    // conflicting edit, as the batch fixer would.
    public override FixAllProvider GetFixAllProvider() =>
        FixAllProvider.Create(async (context, document, diagnostics) =>
            await NameArgumentsAsync(document, diagnostics, context.CancellationToken).ConfigureAwait(false) ?? document);

    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        foreach (var diagnostic in context.Diagnostics)
        {
            var named = await NameArgumentsAsync(context.Document, [diagnostic], context.CancellationToken).ConfigureAwait(false);
            if (named is not null)
            {
                context.RegisterCodeFix(CodeAction.Create(Title, _ => Task.FromResult(named), equivalenceKey: Title), diagnostic);
            }
        }
    }

    // Returns null when no call can be named. A name can make another constructor applicable, or a better match, so each
    // named call is bound again and kept only if it builds the record with the same constructor, without errors.
    private static async Task<Document?> NameArgumentsAsync(
        Document document, ImmutableArray<Diagnostic> diagnostics, CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        var model = await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
        if (root is null || model is null)
        {
            return null;
        }

        var calls = new Dictionary<ArgumentListSyntax, Call>();
        foreach (var diagnostic in diagnostics)
        {
            if (root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true)
                    .FirstAncestorOrSelf<BaseObjectCreationExpressionSyntax>() is { ArgumentList: { } arguments } creation
                && model.GetSymbolInfo(creation, cancellationToken).Symbol is IMethodSymbol constructor)
            {
                calls[arguments] = new Call(constructor, model, creation.SpanStart);
            }
        }

        while (calls.Count > 0)
        {
            var named = document.WithSyntaxRoot(root.ReplaceNodes(
                calls.Keys,
                (original, rewritten) => NameArguments(rewritten, calls[original]).WithAdditionalAnnotations(calls[original].Annotation)));
            var namedRoot = await named.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
            var namedModel = await named.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
            if (namedRoot is null || namedModel is null)
            {
                return null;
            }

            var changed = calls.Where(call => !call.Value.BindsTheSame(namedRoot, namedModel, cancellationToken)).Select(call => call.Key).ToList();
            if (changed.Count == 0)
            {
                return await WrapAsync(named, [.. calls.Values.Select(call => call.Annotation)], cancellationToken).ConfigureAwait(false);
            }

            foreach (var arguments in changed.Where(arguments => !calls[arguments].TryArrayCreation()))
            {
                calls.Remove(arguments);
            }
        }

        return null;
    }

    // Names make a call longer, so a named list that was on one line and now runs past the line's width is wrapped, one
    // argument to a line, indented a level past the line the call starts on. The outermost list is wrapped first, since
    // that moves the lists inside it onto lines of their own, which may then fit; a list wrapped by hand is left as it is.
    private static async Task<Document> WrapAsync(
        Document document, IReadOnlyList<SyntaxAnnotation> annotations, CancellationToken cancellationToken)
    {
        var tree = await document.GetSyntaxTreeAsync(cancellationToken).ConfigureAwait(false);
        if (tree is null)
        {
            return document;
        }

        var options = document.Project.AnalyzerOptions.AnalyzerConfigOptionsProvider.GetOptions(tree);
        var width = Setting(options, "max_line_length") ?? StandardWidth;
        var indent = new string(' ', Setting(options, "indent_size") ?? StandardIndent);

        while (true)
        {
            var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
            var text = await document.GetTextAsync(cancellationToken).ConfigureAwait(false);
            var list = root is null ? null : annotations
                .SelectMany(annotation => root.GetAnnotatedNodes(annotation))
                .OfType<ArgumentListSyntax>()
                .Where(candidate => candidate.Arguments.Count > 0 && IsTooLong(candidate, text, width))
                .OrderBy(candidate => candidate.SpanStart)
                .FirstOrDefault();
            if (root is null || list is null)
            {
                return document;
            }

            document = document.WithSyntaxRoot(root.ReplaceNode(list, Wrapped(list, text, indent)));
        }
    }

    private static bool IsTooLong(ArgumentListSyntax list, SourceText text, int width)
    {
        var lines = text.Lines.GetLinePositionSpan(list.Span);
        return lines.Start.Line == lines.End.Line && text.Lines[lines.Start.Line].Span.Length > width;
    }

    private static ArgumentListSyntax Wrapped(ArgumentListSyntax list, SourceText text, string indent)
    {
        var line = text.Lines.GetLineFromPosition(list.SpanStart).ToString();
        var lineIndent = line.Substring(0, line.Length - line.TrimStart().Length);
        var newLine = SyntaxFactory.EndOfLine(text.ToString().Contains("\r\n") ? "\r\n" : "\n");
        var argumentIndent = SyntaxFactory.Whitespace(lineIndent + indent);
        var arguments = list.Arguments.Select(argument => argument.WithLeadingTrivia(argumentIndent).WithoutTrailingTrivia());
        var separators = list.Arguments.GetSeparators()
            .Select(separator => separator.WithLeadingTrivia().WithTrailingTrivia(newLine));
        return list
            .WithOpenParenToken(list.OpenParenToken.WithTrailingTrivia(newLine))
            .WithArguments(SyntaxFactory.SeparatedList(arguments, separators))
            .WithCloseParenToken(list.CloseParenToken.WithLeadingTrivia());
    }

    // A value that is not a positive whole number is ignored, as the analyzers ignore one.
    private static int? Setting(Microsoft.CodeAnalysis.Diagnostics.AnalyzerConfigOptions options, string key) =>
        options.TryGetValue(key, out var text)
        && int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var value)
        && value > 0
            ? value
            : null;

    // The callback of ReplaceNodes gets each list with the lists nested in it already rewritten, which keeps its count of
    // arguments, so the list's arguments are still those of the original call.
    private static ArgumentListSyntax NameArguments(ArgumentListSyntax list, Call call)
    {
        var parameters = call.Constructor.Parameters;
        var arguments = list.Arguments;
        var expanded = parameters.Length > 0 && parameters[parameters.Length - 1].IsParams ? parameters.Length - 1 : int.MaxValue;
        var named = new List<ArgumentSyntax>(arguments.Count);

        // A positional argument after a named one is legal only where every argument before it is in its own position,
        // so an argument passed by position is always the one at its index.
        for (var index = 0; index < arguments.Count; index++)
        {
            var argument = arguments[index];
            if (argument.NameColon is not null)
            {
                named.Add(argument);
            }
            else if (index < expanded || index == arguments.Count - 1)
            {
                named.Add(WithName(argument, parameters[index].Name));
            }
            else
            {
                named.Add(WithName(Collected(list, index, call.ArrayCreation), parameters[expanded].Name));
                break;
            }
        }

        return list.WithArguments(SyntaxFactory.SeparatedList(named, arguments.GetSeparators().Take(named.Count - 1)));
    }

    // A name can take only one argument, so the elements of an expanded params list become one collection. A collection
    // expression comes first: an array creation of constants fails CA1861, which the Build package makes an error.
    private static ArgumentSyntax Collected(ArgumentListSyntax list, int first, TypeSyntax? arrayType)
    {
        var elements = list.Arguments.Skip(first).ToList();
        var leading = elements[0].GetLeadingTrivia();
        var trailing = elements[elements.Count - 1].GetTrailingTrivia();
        var expressions = SyntaxFactory.SeparatedList(
            elements.Select((element, index) => (index == 0 ? element.WithoutLeadingTrivia() : element)
                .WithTrailingTrivia(index == elements.Count - 1 ? SyntaxTriviaList.Empty : element.GetTrailingTrivia())
                .Expression),
            list.Arguments.GetSeparators().Skip(first).Take(elements.Count - 1));

        if (arrayType is ArrayTypeSyntax array)
        {
            return SyntaxFactory.Argument(SyntaxFactory.ArrayCreationExpression(
                SyntaxFactory.Token(leading, SyntaxKind.NewKeyword, SyntaxFactory.TriviaList(SyntaxFactory.Space)),
                array.WithTrailingTrivia(SyntaxFactory.Space),
                SyntaxFactory.InitializerExpression(
                    SyntaxKind.ArrayInitializerExpression,
                    SyntaxFactory.Token(SyntaxTriviaList.Empty, SyntaxKind.OpenBraceToken, SyntaxFactory.TriviaList(SyntaxFactory.Space)),
                    expressions,
                    SyntaxFactory.Token(SyntaxFactory.TriviaList(SyntaxFactory.Space), SyntaxKind.CloseBraceToken, trailing))));
        }

        return SyntaxFactory.Argument(SyntaxFactory.CollectionExpression(
            SyntaxFactory.Token(leading, SyntaxKind.OpenBracketToken, SyntaxTriviaList.Empty),
            SyntaxFactory.SeparatedList<CollectionElementSyntax>(
                expressions.Select(SyntaxFactory.ExpressionElement), expressions.GetSeparators()),
            SyntaxFactory.Token(SyntaxTriviaList.Empty, SyntaxKind.CloseBracketToken, trailing)));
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

    private sealed class Call
    {
        private readonly TypeSyntax? _paramsArrayType;

        public Call(IMethodSymbol constructor, SemanticModel model, int position)
        {
            Constructor = constructor;
            _paramsArrayType = constructor.Parameters.LastOrDefault() is { IsParams: true, Type: IArrayTypeSymbol type }
                ? SyntaxFactory.ParseTypeName(type.ToMinimalDisplayString(model, position))
                : null;

            // A collection expression can also bind another constructor, which takes the collection, or none, where two can.
            if (model.SyntaxTree.Options is CSharpParseOptions { LanguageVersion: < LanguageVersion.CSharp12 })
            {
                ArrayCreation = _paramsArrayType;
            }
        }

        public IMethodSymbol Constructor { get; }

        // Null while the params elements are tried as a collection expression.
        public TypeSyntax? ArrayCreation { get; private set; }

        public SyntaxAnnotation Annotation { get; } = new();

        public bool TryArrayCreation()
        {
            if (ArrayCreation is not null || _paramsArrayType is null)
            {
                return false;
            }

            ArrayCreation = _paramsArrayType;
            return true;
        }

        // Symbols of two compilations are never equal, so the constructors are compared by their full signatures.
        public bool BindsTheSame(SyntaxNode root, SemanticModel model, CancellationToken cancellationToken) =>
            root.GetAnnotatedNodes(Annotation).SingleOrDefault()?.Parent is BaseObjectCreationExpressionSyntax creation
            && model.GetSymbolInfo(creation, cancellationToken).Symbol is IMethodSymbol constructor
            && constructor.ToDisplayString() == Constructor.ToDisplayString()
            && !model.GetDiagnostics(creation.Span, cancellationToken).Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
    }
}
