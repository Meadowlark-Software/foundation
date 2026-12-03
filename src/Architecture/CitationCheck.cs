using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Meadowlark.Foundation.Architecture;

/// <summary>Checks that comments and string literals cite no rule, plan, decision or ticket.</summary>
public sealed partial class CitationCheck : IArchitectureCheck
{
    private readonly SourceReader _reader;
    private readonly IReadOnlyList<Regex> _patterns;
    private readonly IReadOnlyCollection<string> _exceptions;

    /// <summary>Creates the check.</summary>
    /// <param name="sources">The source files to read.</param>
    /// <param name="patterns">What counts as a citation; <see cref="RuleId"/> matches the shared rule IDs.</param>
    /// <param name="exceptions">Files, relative to the repository root, allowed to cite; each must still cite.</param>
    public CitationCheck(SourceSet sources, IReadOnlyList<Regex> patterns, IReadOnlyCollection<string> exceptions)
    {
        _reader = new SourceReader(sources);
        _patterns = patterns;
        _exceptions = exceptions;
    }

    /// <summary>Matches a shared rule ID such as <c>csharp 12</c>, <c>AGENTS 3</c> or <c>writing-rules 14a</c>.</summary>
    public static Regex RuleId => RuleIdPattern();

    /// <inheritdoc/>
    public string Name => "Code cites no rule, plan, decision or ticket";

    /// <inheritdoc/>
    public async Task<CheckResult> RunAsync(CancellationToken cancellationToken)
    {
        var files = await _reader.ReadAsync(cancellationToken).ConfigureAwait(false);
        var violations = new List<Violation>();
        foreach (var file in files)
        {
            var root = await file.Tree.GetRootAsync(cancellationToken).ConfigureAwait(false);
            violations.AddRange(Find(file, root));
        }

        return new CheckResult
        {
            Check = Name,
            Inspected = [.. files.Select(file => file.Path)],
            Violations = KnownExceptions.Apply(violations, _exceptions),
        };
    }

    private IEnumerable<Violation> Find(SourceFile file, SyntaxNode root)
    {
        var comments = root.DescendantTrivia(descendIntoTrivia: true)
            .Where(trivia => trivia.IsKind(SyntaxKind.SingleLineCommentTrivia)
                || trivia.IsKind(SyntaxKind.MultiLineCommentTrivia)
                || trivia.IsKind(SyntaxKind.XmlTextLiteralToken)
                || trivia.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia)
                || trivia.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia))
            .Select(trivia => (Text: trivia.ToFullString(), Location: trivia.GetLocation()));
        var literals = root.DescendantTokens()
            .Where(token => token.IsKind(SyntaxKind.StringLiteralToken)
                || token.IsKind(SyntaxKind.InterpolatedStringTextToken)
                || token.IsKind(SyntaxKind.SingleLineRawStringLiteralToken)
                || token.IsKind(SyntaxKind.MultiLineRawStringLiteralToken))
            .Select(token => (Text: token.Text, Location: token.GetLocation()));

        foreach (var (text, location) in comments.Concat(literals))
        {
            foreach (var pattern in _patterns)
            {
                var match = pattern.Match(text);
                if (match.Success)
                {
                    yield return new Violation
                    {
                        Subject = file.Path,
                        Location = file.LineOf(location),
                        Message = $"cites '{match.Value}'; say what the code cannot, without pointing at a rule or document",
                    };
                }
            }
        }
    }

    [GeneratedRegex(@"\b(AGENTS|csharp|angular|commits|writing-rules|conversion)\s+\d+[a-z]?\b", RegexOptions.CultureInvariant)]
    private static partial Regex RuleIdPattern();
}
