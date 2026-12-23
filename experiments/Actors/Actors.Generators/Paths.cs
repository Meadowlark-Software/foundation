using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>Judges whether two parts of a method can both run in one call of it.</summary>
/// <remarks>Static: a pure function of the syntax. What it cannot tell apart, it takes to run together.</remarks>
internal static class Paths
{
    /// <summary>Tells whether a call that runs one part never runs the other.</summary>
    public static bool AreExclusive(SyntaxNode one, SyntaxNode other)
    {
        var function = FunctionOf(one);
        if (function is null || function != FunctionOf(other) || function.DescendantNodes().Any(each => each is GotoStatementSyntax))
        {
            return false;
        }

        var (first, second) = one.SpanStart <= other.SpanStart ? (one, other) : (other, one);
        var both = first.AncestorsAndSelf().First(each => each.FullSpan.Contains(second.FullSpan));

        // One time around a loop may run the one, and the next the other.
        if (both.AncestorsAndSelf().TakeWhile(each => each != function).Any(IsLoop))
        {
            return false;
        }

        var isEither = both switch
        {
            IfStatementSyntax @if => @if.Statement.Contains(first) && @if.Else?.Contains(second) == true,
            ConditionalExpressionSyntax choice => choice.WhenTrue.Contains(first) && choice.WhenFalse.Contains(second),
            SwitchStatementSyntax @switch => @switch.Sections.Any(section => section.Contains(first)),
            SwitchExpressionSyntax choice => choice.Arms.Any(arm => arm.Expression.Contains(first)),
            _ => false,
        };
        return isEither || first.Ancestors().TakeWhile(each => each != both).Any(each => EndsTheCall(each, function));
    }

    private static SyntaxNode? FunctionOf(SyntaxNode node) =>
        node.Ancestors().FirstOrDefault(each => each is MemberDeclarationSyntax or LocalFunctionStatementSyntax or AnonymousFunctionExpressionSyntax);

    private static bool IsLoop(SyntaxNode node) => node is WhileStatementSyntax or DoStatementSyntax or ForStatementSyntax or CommonForEachStatementSyntax;

    // A try may go on in its catch or finally.
    private static bool EndsTheCall(SyntaxNode node, SyntaxNode function) =>
        node is BlockSyntax { Parent: IfStatementSyntax or ElseClauseSyntax } block
        && block.Statements.LastOrDefault() is ReturnStatementSyntax or ThrowStatementSyntax
        && !block.Ancestors().TakeWhile(each => each != function).Any(each => each is TryStatementSyntax)
        && !block.DescendantNodes().Any(each => each.IsKind(SyntaxKind.BreakStatement) || each.IsKind(SyntaxKind.ContinueStatement));
}
