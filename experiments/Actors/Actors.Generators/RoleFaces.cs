using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>Recognizes the interfaces that say what an actor is and does.</summary>
/// <remarks>Static: pure functions of a symbol.</remarks>
internal static class RoleFaces
{
    /// <summary>Tells whether an interface says that an actor's state is worked out from events.</summary>
    public static bool IsProjection(INamedTypeSymbol face) => face.Arity == 3 && ActorTypes.IsNamed(face, "IProjection");

    /// <summary>Tells whether an interface says that an actor keeps its state.</summary>
    public static bool IsSavedActor(INamedTypeSymbol face) => face.Arity == 2 && ActorTypes.IsNamed(face, "ISavedActor");

    /// <summary>Tells whether an interface says that an actor does something on events.</summary>
    public static bool IsReaction(INamedTypeSymbol face) => ActorTypes.Is(face, "IReaction");

    /// <summary>Tells whether a class is an actor, once what the generator adds to it is there.</summary>
    public static bool IsActor(INamedTypeSymbol? type) => type is not null && type.AllInterfaces.Any(face => ActorTypes.Is(face, "IActorRole"));

    /// <summary>Tells whether a class is an actor that keeps its state.</summary>
    public static bool IsStateful(INamedTypeSymbol? type) => type is not null && type.AllInterfaces.Any(face => ActorTypes.Is(face, "IStateful"));

    /// <summary>Finds the union of events that an actor says it is given, if any.</summary>
    public static ITypeSymbol? ReadBy(INamedTypeSymbol type) => type.AllInterfaces.FirstOrDefault(face => IsProjection(face) || IsReaction(face))?.TypeArguments[0];

    /// <summary>Finds the unions of events that an actor says it publishes.</summary>
    public static IEnumerable<ITypeSymbol> PublishedBy(INamedTypeSymbol type) =>
        type.AllInterfaces.Where(face => ActorTypes.Is(face, "IPublisher")).Select(face => face.TypeArguments[0]);
}
