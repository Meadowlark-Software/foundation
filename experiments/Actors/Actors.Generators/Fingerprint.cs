using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>Sums up how a projection works out its state, so that the build can tell when that changes.</summary>
/// <remarks>
/// Static: a pure function of the source. It covers <c>KeysOf</c>, the handler of the events, the state's first value, how the actor is
/// made, and its own members that those name. Comments, layout, the order of members and their modifiers make no difference, but a
/// local's new name does. What another class does is not seen.
/// </remarks>
internal static class Fingerprint
{
    /// <param name="type">The projection.</param>
    /// <param name="given">The union of events it reads.</param>
    /// <param name="cancellationToken">Stops the reading.</param>
    public static string Of(INamedTypeSymbol type, ITypeSymbol given, CancellationToken cancellationToken)
    {
        var members = type.GetMembers()
            .Where(member => !member.IsImplicitlyDeclared)
            .SelectMany(member => member.DeclaringSyntaxReferences.Select(reference => (Symbol: member, Syntax: DeclarationOf(reference.GetSyntax(cancellationToken)))))
            .ToList();
        var used = new HashSet<SyntaxNode>();
        var next = new Queue<SyntaxNode>(members.Where(each => IsForEvents(each.Symbol, given)).Select(each => each.Syntax));
        while (next.Count > 0)
        {
            var syntax = next.Dequeue();
            if (!used.Add(syntax))
            {
                continue;
            }

            var named = new HashSet<string>(syntax.DescendantTokens().Where(token => token.IsKind(SyntaxKind.IdentifierToken)).Select(token => token.ValueText));
            foreach (var (symbol, other) in members)
            {
                // Another handler is not called by its name, which this one shares.
                if (symbol.Name != "Handle" && named.Contains(symbol.Name))
                {
                    next.Enqueue(other);
                }
            }
        }

        var text = string.Join("\n", used.Select(TextOf).OrderBy(each => each, System.StringComparer.Ordinal));
        using var hash = SHA256.Create();
        return string.Concat(hash.ComputeHash(Encoding.UTF8.GetBytes(text)).Take(8).Select(each => each.ToString("x2", System.Globalization.CultureInfo.InvariantCulture)));
    }

    private static bool IsForEvents(ISymbol member, ITypeSymbol given) => member switch
    {
        IMethodSymbol { MethodKind: MethodKind.Constructor or MethodKind.StaticConstructor } => true,
        IMethodSymbol { Name: "Handle", Parameters.Length: > 0 } handler => SymbolEqualityComparer.Default.Equals(handler.Parameters[0].Type, given),
        _ => member.Name is "KeysOf" or "State",
    };

    // A field's symbol is declared by one variable of its declaration, and an accessor's by a part of its property.
    private static SyntaxNode DeclarationOf(SyntaxNode syntax) =>
        syntax.AncestorsAndSelf().FirstOrDefault(each => each is MemberDeclarationSyntax and not BaseTypeDeclarationSyntax) ?? syntax;

    private static string TextOf(SyntaxNode syntax)
    {
        // A class given its parameters itself is declared by all of it, of which they are what matters.
        var parts = syntax is TypeDeclarationSyntax type ? type.ParameterList?.DescendantTokens() ?? [] : syntax.DescendantTokens();
        var left = syntax is MemberDeclarationSyntax member and not TypeDeclarationSyntax ? member : null;
        return string.Join(" ", parts
            .Where(token => left is null || !(left.Modifiers.Contains(token) || left.AttributeLists.Any(list => list.Span.Contains(token.Span))))
            .Select(token => token.Text));
    }
}
