using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>Reads which events an actor publishes about itself.</summary>
/// <remarks>Static: pure functions of the symbol.</remarks>
internal static class PublisherReader
{
    /// <returns>The unions of events it can publish, as generated code names them.</returns>
    public static IReadOnlyList<string> Read(INamedTypeSymbol type, INamedTypeSymbol? protocol, ICollection<DiagnosticInfo> diagnostics)
    {
        var published = new List<string>();
        foreach (var given in RoleFaces.PublishedBy(type))
        {
            if (Problem(type, protocol, given) is { } problem)
            {
                diagnostics.Add(DiagnosticInfo.At(ActorDiagnostics.BadPublisher, type.Locations[0], $"{type.Name} publishes {given.Name}, {problem}"));
            }
            else
            {
                published.Add(given.ToDisplayString(ActorTypes.Qualified));
            }
        }

        return published;
    }

    private static string? Problem(INamedTypeSymbol type, INamedTypeSymbol? protocol, ITypeSymbol given)
    {
        if (ActorTypes.KeyOf(given, "EventStreamAttribute") is not { } about)
        {
            return "which must be a union marked with [EventStream<TKey>]";
        }

        if (protocol is null || !type.AllInterfaces.Any(RoleFaces.IsSavedActor))
        {
            return "which is saved with its state first, so it must be an ISavedActor<TMessage, TState>";
        }

        if (ActorTypes.KeyOf(protocol, "WireProtocolAttribute") is not { } key)
        {
            return $"so it must be served by a node, and {protocol.Name} be marked with [WireProtocol<{about.Name}>]";
        }

        return SymbolEqualityComparer.Default.Equals(key, about)
            ? null
            : $"each of which is about one {about.Name}, but is itself found by {key.Name}; have the actor whose key is that {about.Name} publish it, or make a stream of this actor's own events";
    }
}
