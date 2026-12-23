using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>Reads a protocol into the methods its addresses get.</summary>
/// <remarks>Static: pure functions of the symbol.</remarks>
internal static class HelpersReader
{
    private static readonly ImmutableHashSet<string> Taken = ["actor", "cancellationToken", "timeout", "replyTo"];

    public static ActorHelpers Read(INamedTypeSymbol protocol) => new(
        Namespace: protocol.ContainingNamespace.IsGlobalNamespace ? string.Empty : protocol.ContainingNamespace.ToDisplayString(),
        Name: protocol.Name,
        Protocol: protocol.ToDisplayString(ActorTypes.Qualified),
        IsPublic: ActorTypes.IsPublic(protocol),
        Cases: new EquatableArray<HelperCase>([.. Cases(protocol)]));

    // A case with no single constructor is still sent with Tell or Ask.
    private static IEnumerable<HelperCase> Cases(INamedTypeSymbol protocol)
    {
        if (!protocol.IsUnion)
        {
            yield break;
        }

        foreach (var each in protocol.UnionCaseTypes.OfType<INamedTypeSymbol>())
        {
            // A union in the protocol is of events, which are published and not sent.
            var parameters = each.IsUnion ? null : ActorTypes.OnlyConstructor(each)?.Parameters;
            if (parameters is not { } known)
            {
                continue;
            }

            yield return new HelperCase(
                Name: each.Name,
                Type: each.ToDisplayString(ActorTypes.Qualified),
                Reply: ActorTypes.RepliesOf(each).Select(reply => reply.ToDisplayString(ActorTypes.Qualified)).FirstOrDefault(),
                Parameters: new EquatableArray<HelperParameter>([.. known.Select(parameter => new HelperParameter(
                    ParameterName(parameter.Name), parameter.Type.ToDisplayString(ActorTypes.Qualified)))]));
        }
    }

    private static string ParameterName(string name)
    {
        var camel = ActorTypes.CamelCase(name);
        if (Taken.Contains(camel))
        {
            return camel + "Value";
        }

        return SyntaxFacts.GetKeywordKind(camel) == SyntaxKind.None ? camel : "@" + camel;
    }
}
