using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace Meadowlark.Foundation.Build.Analyzers;

/// <summary>Reports a comment or string literal that cites one of the shared rules by its ID.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CitationAnalyzer : DiagnosticAnalyzer
{
    /// <summary>The diagnostic's ID.</summary>
    public const string DiagnosticId = "MF0005";

    // A shared rule file's name, a space, a number and an optional letter.
    private static readonly Regex RuleId = new(
        @"\b(AGENTS|csharp|angular|commits|writing-rules|conversion)\s+\d+[a-z]?\b", RegexOptions.CultureInvariant);

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        title: "Cite no rule",
        messageFormat: "This cites '{0}'; say what the code cannot, without pointing at a rule or document",
        category: "Documentation",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Rules are renumbered and documents move, so code says what it needs to in its own words.",
        helpLinkUri: HelpLink.To("citations"));

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxTreeAction(Analyze);
    }

    private static void Analyze(SyntaxTreeAnalysisContext context)
    {
        var root = context.Tree.GetRoot(context.CancellationToken);
        var comments = root.DescendantTrivia()
            .Where(trivia => trivia.IsKind(SyntaxKind.SingleLineCommentTrivia)
                || trivia.IsKind(SyntaxKind.MultiLineCommentTrivia)
                || trivia.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia)
                || trivia.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia))
            .Select(trivia => (Text: trivia.ToString(), Start: trivia.SpanStart));
        var literals = root.DescendantTokens()
            .Where(token => token.IsKind(SyntaxKind.StringLiteralToken)
                || token.IsKind(SyntaxKind.InterpolatedStringTextToken)
                || token.IsKind(SyntaxKind.SingleLineRawStringLiteralToken)
                || token.IsKind(SyntaxKind.MultiLineRawStringLiteralToken)
                || token.IsKind(SyntaxKind.Utf8StringLiteralToken))
            .Select(token => (token.Text, Start: token.SpanStart));

        foreach (var (text, start) in comments.Concat(literals))
        {
            foreach (Match match in RuleId.Matches(text))
            {
                var location = Location.Create(context.Tree, new TextSpan(start + match.Index, match.Length));
                context.ReportDiagnostic(Diagnostic.Create(Rule, location, match.Value));
            }
        }
    }
}
