namespace Meadowlark.Foundation.Actors;

/// <summary>
/// Marks a partial class implementing <see cref="IActor{TMessage}"/> whose <c>Receive</c> is generated from its
/// <c>Handle</c> methods, one per case of the message union.
/// </summary>
/// <remarks>
/// A handler takes the case, and optionally the <see cref="IActorContext{TMessage}"/>, and returns <c>void</c> or
/// <see cref="ValueTask"/>; it may be static. A case with no handler, or a handler for a type that is not a case, fails the build.
/// </remarks>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class ActorAttribute : Attribute;
