using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>The role that a class says it has, by the interfaces it implements.</summary>
/// <param name="Sort">Which role.</param>
/// <param name="Protocol">What it takes, or <see langword="null"/> for a reaction that takes no messages.</param>
internal sealed record ActorRole(ActorSort Sort, ITypeSymbol? Protocol)
{
    private const string Runtime = "global::Meadowlark.Foundation.Actors.";

    /// <summary>Gets a value indicating whether all it does is saved first.</summary>
    public bool IsSaved => Sort is ActorSort.Saved or ActorSort.Reaction;

    /// <summary>Gets the protocol as generated code names it.</summary>
    public string ProtocolName => Protocol?.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) ?? Runtime + "NoMessages";

    /// <summary>Gets the context that its handlers may take, or <see langword="null"/> if they get none.</summary>
    public string? ContextName => Sort switch
    {
        ActorSort.Worker => $"IActorContext<{Protocol!.Name}>", // Not null for any but a reaction.
        ActorSort.Saved => $"ISavedContext<{Protocol!.Name}>",
        ActorSort.Reaction => "ISavedContext",
        _ => null,
    };

    /// <summary>Finds the role of a class, or what is wrong with it.</summary>
    /// <returns>The role and no problem, a problem and no role, or neither for a class that is no actor.</returns>
    public static (ActorRole? Role, string? Problem) Of(INamedTypeSymbol type)
    {
        var faces = type.AllInterfaces;
        var roles = faces
            .Select(face => face switch
            {
                _ when ActorTypes.Is(face, "IActor") => new ActorRole(ActorSort.Worker, face.TypeArguments[0]),
                _ when RoleFaces.IsSavedActor(face) => new ActorRole(ActorSort.Saved, face.TypeArguments[0]),
                _ when RoleFaces.IsProjection(face) => new ActorRole(ActorSort.Projection, face.TypeArguments[1]),
                _ => null,
            })
            .OfType<ActorRole>()
            .ToList();
        var isReaction = faces.Any(RoleFaces.IsReaction);
        if (roles.Count > 1)
        {
            return (null, $"must have one role, but implements {string.Join(" and ", faces.Where(face => ActorTypes.Is(face, "IActor") || RoleFaces.IsSavedActor(face) || RoleFaces.IsProjection(face)).Select(Name))}");
        }

        if (roles.Count == 0)
        {
            return isReaction ? (new ActorRole(ActorSort.Reaction, null), null) : (null, null);
        }

        var role = roles[0];
        if (role.Sort == ActorSort.Worker && faces.FirstOrDefault(face => ActorTypes.Is(face, "IStateful")) is { } state)
        {
            var (message, kept) = (role.Protocol!.Name, state.TypeArguments[0].Name); // Not null for a worker.
            return (null, $"must implement ISavedActor<{message}, {kept}>, in place of IActor<{message}> and IStateful<{kept}>, so that all it does is saved");
        }

        if (isReaction && role.Sort != ActorSort.Saved)
        {
            var message = role.Protocol!.Name; // Not null for a worker or projection.
            return (null, role.Sort == ActorSort.Projection
                ? "must not be both a projection, which only works out its state, and a reaction; make them two classes"
                : $"must keep what it is to do about an event, so implement ISavedActor<{message}, TState> in place of IActor<{message}>, or only IReaction<TEvent> if it takes no messages");
        }

        return (role, null);
    }

    /// <summary>Tells whether a parameter is a context that this role is given.</summary>
    public bool IsContext(ITypeSymbol type) => type is INamedTypeSymbol context && Sort switch
    {
        ActorSort.Worker => ActorTypes.Is(context, "IActorContext") && IsOwn(context),
        ActorSort.Saved => (ActorTypes.Is(context, "ISavedContext") && IsOwn(context)) || IsBaseContext(context),
        ActorSort.Reaction => IsBaseContext(context),
        _ => false,
    };

    private static bool IsBaseContext(INamedTypeSymbol context) => context.Arity == 0 && ActorTypes.IsNamed(context, "ISavedContext");

    private static string Name(INamedTypeSymbol face) => face.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);

    private bool IsOwn(INamedTypeSymbol context) => SymbolEqualityComparer.Default.Equals(context.TypeArguments[0], Protocol);
}
