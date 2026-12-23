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

        return problems.Count > 0 ? null : new EventReaderClass(
            Event: given.ToDisplayString(ActorTypes.Qualified),
            About: ActorTypes.KeyOf(given, "EventStreamAttribute")! // Not null, as it is a problem if the union is of no stream.
                .ToDisplayString(ActorTypes.Qualified),
            Key: readers[0].TypeArguments[1].ToDisplayString(ActorTypes.Qualified),
            IsProjection: isProjection,
            KeysTakeInfo: KeysOf(type).Single() // As it is a problem if there is none, or another.
                .Parameters.Length == 2);
    }

    private static IEnumerable<(Location Location, string Problem)> Problems(INamedTypeSymbol type, INamedTypeSymbol protocol, List<INamedTypeSymbol> readers)
    {
        var given = readers[0].TypeArguments[0];
        if (readers.Count > 1)
        {
            yield return (type.Locations[0], "must read one union of events, as one projection or reaction");
        }
        else if (ActorTypes.StreamOf(given) is null)
        {
            yield return (type.Locations[0], $"reads {given.Name}, which no stream has as its events, so it would never be given one; read the whole union that is marked with [EventStream<TKey>], and leave alone what it does not need");
        }
        else if (!protocol.UnionCaseTypes.Contains(given, SymbolEqualityComparer.Default))
        {
            yield return (type.Locations[0], $"reads {given.Name}, so {protocol.Name} must have {given.Name} as a case");
        }
        else
        {
            if (KeysProblem(type, given, readers[0].TypeArguments[1]) is { } keys)
            {
                yield return keys;
            }

            foreach (var problem in ActorTypes.IsProjection(readers[0]) ? ProjectionProblems(type, protocol, readers[0]) : [])
            {
                yield return problem;
            }
        }
    }

    private static IEnumerable<IMethodSymbol> KeysOf(INamedTypeSymbol type) => type.GetMembers("KeysOf").OfType<IMethodSymbol>();

    // Written by hand and called by what is generated, as a handler is, so the compiler does not say what is wrong with it.
    private static (Location Location, string Problem)? KeysProblem(INamedTypeSymbol type, ITypeSymbol given, ITypeSymbol key)
    {
        var right = $"static IEnumerable<{key.ToDisplayString()}> KeysOf({given.Name} given)";
        var all = KeysOf(type).ToList();
        if (all.Count == 0)
        {
            return (type.Locations[0], $"must say which actors are given an event, by '{right}'");
        }

        if (all.Count > 1)
        {
            return (all[1].Locations[0], "must have one KeysOf, but has another here");
        }

        var method = all[0];
        var info = method.Parameters.Length == 2 && ActorTypes.Is(method.Parameters[1].Type, Handler.EventInfo) ? method.Parameters[1].Type : null;
        var isRight = method is { IsStatic: true, IsGenericMethod: false, Parameters.Length: 1 or 2 }
            && method.Parameters.All(parameter => parameter.RefKind == RefKind.None)
            && SymbolEqualityComparer.Default.Equals(method.Parameters[0].Type, given)
            && (method.Parameters.Length == 1 || info is not null)
            && IsManyOf(method.ReturnType, key);
        if (!isRight)
        {
            return (method.Locations[0], $"must declare KeysOf as '{right}', which may also take an EventInfo<TKey>");
        }

        return info is not null && ActorTypes.InfoProblem(info, given) is { } problem ? (method.Locations[0], $"has a KeysOf that {problem}") : null;
    }

    private static bool IsManyOf(ITypeSymbol type, ITypeSymbol key) =>
        type.AllInterfaces.Concat(type is INamedTypeSymbol named ? [named] : []).Any(face =>
            face.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T && SymbolEqualityComparer.Default.Equals(face.TypeArguments[0], key));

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
