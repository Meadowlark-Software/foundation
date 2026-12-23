using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Meadowlark.Foundation.Build.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class NullGuardAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "MF0003";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        title: "Rely on nullable reference types instead of null guards",
        messageFormat: "{0}",
        category: "Design",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Nullable reference types catch null at compile time, so ArgumentNullException.ThrowIfNull and "
            + "?? throw new ArgumentNullException are reported. A ! is reported unless a comment on its line, the line "
            + "above it, or the line above its expression says why the value cannot be null. Test code needs no comment "
            + "on a !. Other guards, such as ArgumentOutOfRangeException.ThrowIfNegative, are allowed.",
        helpLinkUri: HelpLink.To("null-guards"));

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxTreeAction(Analyze);
    }

    private static void Analyze(SyntaxTreeAnalysisContext context)
    {
        var root = context.Tree.GetRoot(context.CancellationToken);
        // In a test the line before a ! usually sets up or asserts the value, so tests need no comment on it.
        var explainsSuppressions = !TestCode.Contains(context.Options);
        var commentLines = new HashSet<int>(root.DescendantTrivia()
            .Where(trivia => trivia.IsKind(SyntaxKind.SingleLineCommentTrivia) || trivia.IsKind(SyntaxKind.MultiLineCommentTrivia))
            .Select(LineOf));

        foreach (var node in root.DescendantNodes())
        {
            var problem = node switch
            {
                InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access }
                    when access.Name.Identifier.ValueText == "ThrowIfNull" && IsArgumentNullException(access.Expression) =>
                    "ArgumentNullException.ThrowIfNull checks what nullable reference types already catch; remove it",
                BinaryExpressionSyntax { Right: ThrowExpressionSyntax { Expression: ObjectCreationExpressionSyntax creation } } binary
                    when binary.IsKind(SyntaxKind.CoalesceExpression) && IsArgumentNullException(creation.Type) =>
                    "?? throw new ArgumentNullException checks what nullable reference types already catch; remove it",
                PostfixUnaryExpressionSyntax suppression
                    when explainsSuppressions
                        && suppression.IsKind(SyntaxKind.SuppressNullableWarningExpression)
                        && !IsExplained(suppression, commentLines) =>
                    "Add a comment, on this line or the line above, that says why the value before ! cannot be null",
                _ => null,
            };
            if (problem is not null)
            {
                context.ReportDiagnostic(Diagnostic.Create(Rule, node.GetLocation(), problem));
            }
        }
    }

    private static bool IsArgumentNullException(SyntaxNode node) =>
        node.ToString() is "ArgumentNullException" or "System.ArgumentNullException";

    private static int LineOf(SyntaxTrivia trivia) => trivia.GetLocation().GetLineSpan().StartLinePosition.Line;

    // In a chain over several lines, the comment can be on the line of the !, above that line, or above the chain.
    private static bool IsExplained(PostfixUnaryExpressionSyntax suppression, HashSet<int> commentLines)
    {
        var operatorLine = suppression.OperatorToken.GetLocation().GetLineSpan().StartLinePosition.Line;
        var startLine = suppression.GetLocation().GetLineSpan().StartLinePosition.Line;
        return commentLines.Contains(operatorLine)
            || commentLines.Contains(operatorLine - 1)
            || commentLines.Contains(startLine - 1);
    }
}
