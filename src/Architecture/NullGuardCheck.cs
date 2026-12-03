using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Meadowlark.Foundation.Architecture;

/// <summary>
/// Checks that null is left to the compiler: no <c>ArgumentNullException.ThrowIfNull</c>, no
/// <c>?? throw new ArgumentNullException</c>, and a comment on or just above every null-forgiving <c>!</c>.
/// </summary>
public sealed class NullGuardCheck : IArchitectureCheck
{
    private readonly SourceReader _reader;
    private readonly IReadOnlyCollection<string> _exceptions;

    /// <summary>Creates the check.</summary>
    /// <param name="sources">The source files to read.</param>
    /// <param name="exceptions">Files, relative to the repository root, allowed to break the rule; each must still break it.</param>
    public NullGuardCheck(SourceSet sources, IReadOnlyCollection<string> exceptions)
    {
        _reader = new SourceReader(sources);
        _exceptions = exceptions;
    }

    /// <inheritdoc/>
    public string Name => "Null is the compiler's to catch";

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

    private static IEnumerable<Violation> Find(SourceFile file, SyntaxNode root)
    {
        var commentLines = root.DescendantTrivia()
            .Where(trivia => trivia.IsKind(SyntaxKind.SingleLineCommentTrivia) || trivia.IsKind(SyntaxKind.MultiLineCommentTrivia))
            .Select(trivia => trivia.GetLocation().GetLineSpan().StartLinePosition.Line)
            .ToHashSet();

        foreach (var node in root.DescendantNodes())
        {
            var problem = node switch
            {
                InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access }
                    when access.Name.Identifier.Text == "ThrowIfNull" && IsArgumentNullException(access.Expression) =>
                    "calls ArgumentNullException.ThrowIfNull; let nullable reference types catch null",
                BinaryExpressionSyntax { Right: ThrowExpressionSyntax { Expression: ObjectCreationExpressionSyntax creation } } binary
                    when binary.IsKind(SyntaxKind.CoalesceExpression) && IsArgumentNullException(creation.Type) =>
                    "throws ArgumentNullException after ??; let nullable reference types catch null",
                PostfixUnaryExpressionSyntax suppression
                    when suppression.IsKind(SyntaxKind.SuppressNullableWarningExpression) && !HasComment(suppression, commentLines) =>
                    "uses the null-forgiving ! without a comment, on its line or the line above, saying why the value cannot be null",
                _ => null,
            };
            if (problem is not null)
            {
                yield return new Violation { Subject = file.Path, Location = file.LineOf(node.GetLocation()), Message = problem };
            }
        }
    }

    private static bool IsArgumentNullException(SyntaxNode node) =>
        node.ToString() is "ArgumentNullException" or "System.ArgumentNullException";

    private static bool HasComment(SyntaxNode node, HashSet<int> commentLines)
    {
        var line = node.GetLocation().GetLineSpan().StartLinePosition.Line;
        return commentLines.Contains(line) || commentLines.Contains(line - 1);
    }
}
