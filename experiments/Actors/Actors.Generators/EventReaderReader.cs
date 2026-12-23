using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>Reads how an actor is given events, and finds what would leave a projection wrong once it is worked out again.</summary>
/// <remarks>Static: pure functions of the symbol.</remarks>
internal static class EventReaderReader
{
    /// <returns>How it is, or <see langword="null"/> when it is not, or wrongly.</returns>
    public static EventReaderClass? Read(INamedTypeSymbol type, INamedTypeSymbol protocol, ICollection<DiagnosticInfo> diagnostics)
    {
        var readers = type.AllInterfaces.Where(face => ActorTypes.IsProjection(face) || ActorTypes.IsReaction(face)).ToList();
        if (readers.Count == 0)
        {
            return null;
        }

        var given = readers[0].TypeArguments[0];
        var isProjection = ActorTypes.IsProjection(readers[0]);
        var problems = Problems(type, protocol, readers).ToList();
        foreach (var (location, problem) in problems)
        {
            diagnostics.Add(DiagnosticInfo.At(ActorDiagnostics.BadReader, location, $"{type.Name} {problem}"));
        }

        return problems.Count == 0 ? new EventReaderClass(given.ToDisplayString(ActorTypes.Qualified), isProjection) : null;
    }

    private static IEnumerable<(Location Location, string Problem)> Problems(INamedTypeSymbol type, INamedTypeSymbol protocol, List<INamedTypeSymbol> readers)
    {
        var given = readers[0].TypeArguments[0];
        if (readers.Count > 1)
        {
            yield return (type.Locations[0], "must read one union of events, as one projection or reaction");
        }
        else if (!protocol.UnionCaseTypes.Contains(given, SymbolEqualityComparer.Default))
        {
            yield return (type.Locations[0], $"reads {given.Name}, so {protocol.Name} must have {given.Name} as a case");
        }
        else if (ActorTypes.IsProjection(readers[0]))
        {
            foreach (var problem in ProjectionProblems(type, protocol, readers[0]))
            {
                yield return problem;
            }
        }
    }

    // Anything but its events would be lost, or done again, when it is worked out again.
    private static IEnumerable<(Location Location, string Problem)> ProjectionProblems(INamedTypeSymbol type, INamedTypeSymbol protocol, INamedTypeSymbol projection)
    {
        var (given, key) = (projection.TypeArguments[0], projection.TypeArguments[1]);
        if (!ActorTypes.IsStateful(type))
        {
            yield return (type.Locations[0], "is a projection, so it must keep what it works out, by implementing IStateful<TState>");
        }

        foreach (var other in protocol.UnionCaseTypes.Where(each => !SymbolEqualityComparer.Default.Equals(each, given) && !ActorTypes.IsQuestion(each)))
        {
            yield return (type.Locations[0], $"is a projection, so all it works out must come from {given.Name}, but {other.Name} is no IQuestion<TReply>; publish it as an event, or make this an IReaction");
        }

        foreach (var method in type.GetMembers().OfType<IMethodSymbol>().Where(method => method.Parameters.Any(parameter => ActorTypes.Is(parameter.Type, "IActorContext"))))
        {
            yield return (method.Locations[0], $"is a projection, which would do all it does with a context again whenever it is worked out again, but {method.Name} takes one; do it in an IReaction");
        }

        foreach (var method in type.GetMembers("Handle").OfType<IMethodSymbol>()
            .Where(method => !method.ReturnsVoid && method.Parameters.Length > 0 && SymbolEqualityComparer.Default.Equals(method.Parameters[0].Type, given)))
        {
            yield return (method.Locations[0], $"is a projection, which has all it needs in the event, but its handler can wait for something else; return void, and have the publisher put what is missing in the event");
        }

        // Whatever else it is given may differ by the time it is worked out again.
        foreach (var other in type.InstanceConstructors.SelectMany(each => each.Parameters).Where(each => !SymbolEqualityComparer.Default.Equals(each.Type, key)))
        {
            yield return (other.Locations[0], $"is a projection, so it can be made from its key alone, a {key.ToDisplayString()}, but also takes {other.Type.ToDisplayString()} {other.Name}; have the publisher put what it needs in the event, or make this an IReaction");
        }
    }
}
