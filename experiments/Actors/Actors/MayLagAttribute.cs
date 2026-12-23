namespace Meadowlark.Foundation.Actors;

/// <summary>Lets a method of an actor use the answer of a projection, which may be old, and which <c>ACT021</c> otherwise reports.</summary>
/// <remarks>
/// A projection knows of an event only some time after it happened. So mark only a method that does no harm when the answer lacks
/// the latest events, such as one that picks what to recommend, and not one that sells the last of something.
/// </remarks>
[AttributeUsage(AttributeTargets.Method)]
public sealed class MayLagAttribute : Attribute;
