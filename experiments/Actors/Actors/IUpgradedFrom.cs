namespace Meadowlark.Foundation.Actors;

/// <summary>A record that took the place of another, whose JSON it can still be read from.</summary>
/// <typeparam name="TOld">The record as it was, under a name of its own, such as <c>AccountStateV1</c>. It may have taken the place of an older one.</typeparam>
/// <typeparam name="TSelf">The record itself.</typeparam>
/// <remarks>
/// Any record in a saved state, an event or a message can be one. Its JSON then says which version it is, and JSON that says none is of the
/// first. The build checks that each version is as it was when it was recorded in <c>ActorShapes.txt</c>, so keep them all.
/// </remarks>
public interface IUpgradedFrom<TOld, TSelf>
    where TOld : class
    where TSelf : class, IUpgradedFrom<TOld, TSelf>
{
    /// <summary>Makes the record from what it was before. It may be done each time the old JSON is read, so it must always come out the same.</summary>
    /// <param name="old">The record as it was read.</param>
    /// <returns>The record as it is now.</returns>
#pragma warning disable CA1000 // It is how the record says how to make it, and generated code calls it.
    static abstract TSelf From(TOld old);
#pragma warning restore CA1000
}
