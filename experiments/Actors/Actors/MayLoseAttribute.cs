namespace Meadowlark.Foundation.Actors;

/// <summary>Lets a method of an actor that keeps its state start work or a timer that a crash loses, which <c>ACT017</c> otherwise reports.</summary>
/// <remarks>For what the state does not wait for, such as work that refreshes a cache, or that the next message starts again.</remarks>
[AttributeUsage(AttributeTargets.Method)]
public sealed class MayLoseAttribute : Attribute;
