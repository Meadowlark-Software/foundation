namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>What sort of actor a class is.</summary>
internal enum ActorSort
{
    /// <summary>An <c>IActor</c>, which keeps nothing.</summary>
    Worker,

    /// <summary>An <c>ISavedActor</c>.</summary>
    Saved,

    /// <summary>An <c>IProjection</c>.</summary>
    Projection,

    /// <summary>An <c>IReaction</c> and nothing else.</summary>
    Reaction,
}
