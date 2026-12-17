using System.Collections.Concurrent;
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

    public const string RulePatternKey = "meadowlark_rule_citation_pattern";

    public const string DocumentPatternKey = "meadowlark_document_citation_pattern";

    // A repository's own forms, such as a decision's number, are read for every file, so each pattern is compiled once.
    // A pattern that is not a valid regular expression is null, and ignored, as the compiler ignores a key it does not
    // know; the timeout keeps a pattern that backtracks badly from stalling the build.
    private static readonly ConcurrentDictionary<string, Regex?> Patterns = new(StringComparer.Ordinal);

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
        description: "A plan records work still to do and a decision record the reasons for a choice; code says what "
            + "it needs to in its own words. Comments that name a plan or decision file, or a plans/ or decisions/ "
            + "folder, are reported; strings are not. meadowlark_document_citation_pattern in .editorconfig adds a "
            + "regular expression for other forms; an invalid one is ignored, and # and ; are written \\x23 and \\x3B.",
        helpLinkUri: HelpLink.To("citations"));

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        title: "Cite no rule",
        messageFormat: "This cites '{0}'; say what the code cannot, without pointing at a rule or document",
        category: "Documentation",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Rules are renumbered and documents move, so code says what it needs to in its own words. "
            + "Comments and strings that cite a shared rule by its ID, such as csharp 16, or a project rule, such as "
            + "AGENTS.md rule 8, are reported. meadowlark_rule_citation_pattern in .editorconfig adds a regular "
            + "expression for other forms; an invalid one is ignored, and # and ; are written \\x23 and \\x3B. A test "
            + "that cites rules on purpose disables the rule with a comment saying why.",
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
        var options = context.Options.AnalyzerConfigOptionsProvider.GetOptions(context.Tree);
        Regex[] ruleForms = [RuleId, .. Pattern(options, RulePatternKey)];
        Regex[] documentForms = [DocumentPath, .. Pattern(options, DocumentPatternKey)];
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

        Report(context, Rule, ruleForms, comments.Concat(literals));

        // Only comments: a string naming such a file is usually a path the code reads.
        Report(context, DocumentRule, documentForms, comments);
    }

    private static void Report(
        SyntaxTreeAnalysisContext context,
        DiagnosticDescriptor rule,
        Regex[] forms,
        IEnumerable<(string Text, int Start)> texts)
    {
        foreach (var (text, start) in texts)
        {
            foreach (var match in forms.SelectMany(form => form.Matches(text).Cast<Match>()).Where(match => match.Length > 0))
            {
                var location = Location.Create(context.Tree, new TextSpan(start + match.Index, match.Length));
                context.ReportDiagnostic(Diagnostic.Create(rule, location, match.Value));
            }
        }
    }

    private static IEnumerable<Regex> Pattern(AnalyzerConfigOptions options, string key) =>
        options.TryGetValue(key, out var text) && Patterns.GetOrAdd(text.Trim(), Compile) is { } pattern ? [pattern] : [];

    private static Regex? Compile(string pattern)
    {
        if (pattern.Length == 0)
        {
            return null;
        }

        try
        {
            return new Regex(pattern, RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}
