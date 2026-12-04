using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Meadowlark.Foundation.Build.Analyzers;

/// <summary>
/// Reports guards against null that nullable reference types already make: <c>ArgumentNullException.ThrowIfNull</c>,
/// <c>?? throw new ArgumentNullException</c>, and a null-forgiving <c>!</c> with no comment on its line or the line above.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class NullGuardAnalyzer : DiagnosticAnalyzer
{
    /// <summary>The diagnostic's ID.</summary>
    public const string DiagnosticId = "MF0003";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        title: "Leave null to the compiler",
        messageFormat: "{0}",
        category: "Design",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Nullable reference types catch null at compile time, so code does not check for it at run time, "
            + "and each ! says why the value cannot be null.",
        helpLinkUri: HelpLink.To("null-guards"));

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
                    when suppression.IsKind(SyntaxKind.SuppressNullableWarningExpression)
                        && !commentLines.Contains(LineOf(suppression))
                        && !commentLines.Contains(LineOf(suppression) - 1) =>
                    "Say in a comment, on this line or the line above, why the value before ! cannot be null",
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

    private static int LineOf(SyntaxNode node) => node.GetLocation().GetLineSpan().StartLinePosition.Line;
}
