using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace Meadowlark.Foundation.Build.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CitationAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "MF0005";

    public const string DocumentDiagnosticId = "MF0010";

    // A rule file's name, with or without .md, then a number and an optional letter, either right after the name
    // ("csharp 16", "AGENTS.md, rule 8") or before it ("rule 8 (AGENTS.md)", "rule 8 of AGENTS.md").
    private const string File = @"(?:AGENTS|csharp|angular|commits|writing-rules|conversion)(?:\.md)?";
    private const string Number = @"\d+[a-z]?\b";

    private static readonly Regex RuleId = new(
        $@"\b{File}(?:,?\s+[Rr]ules?)?\s+{Number}|\b[Rr]ules?\s+{Number}\s*(?:\(\s*{File}\s*\)|,?\s+(?:of|in)\s+(?:the\s+)?{File}\b)",
        RegexOptions.CultureInvariant);

    // A plan or decision record by its file or folder: docs/plan-deletion.md, docs/suite-plan.md,
    // decision-serving-the-client.md, docs/decisions/2026-12-05-batch-releases.md, plans/.
    private static readonly Regex DocumentPath = new(
        @"(?<![\w/.-])(?:[\w.-]+/)*(?:(?:plan|decision)-[\w.-]+\.md|[\w.-]+-plan\.md|(?:plans|decisions)/[\w./-]*)",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static readonly DiagnosticDescriptor DocumentRule = new(
        DocumentDiagnosticId,
        title: "Cite no plan or decision",
        messageFormat: "This comment cites '{0}'; say the fact it holds, since plans and decisions move and go stale",
        category: "Documentation",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "A plan records work still to do and a decision record the reasons for a choice; code says what it needs to in its own words.",
        helpLinkUri: HelpLink.To("citations"));

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        title: "Cite no rule",
        messageFormat: "This cites '{0}'; say what the code cannot, without pointing at a rule or document",
        category: "Documentation",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Rules are renumbered and documents move, so code says what it needs to in its own words.",
        helpLinkUri: HelpLink.To("citations"));

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule, DocumentRule];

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
            .Select(trivia => (Text: trivia.ToString(), Start: trivia.SpanStart))
            .ToList();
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

        // Only comments: a string naming such a file is usually a path the code reads.
        foreach (var (text, start) in comments)
        {
            foreach (Match match in DocumentPath.Matches(text))
            {
                var location = Location.Create(context.Tree, new TextSpan(start + match.Index, match.Length));
                context.ReportDiagnostic(Diagnostic.Create(DocumentRule, location, match.Value));
            }
        }
    }
}
