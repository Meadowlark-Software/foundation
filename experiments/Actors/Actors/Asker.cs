namespace Meadowlark.Foundation.Actors;

/// <summary>Who waits for the reply to a request, kept in an actor's state until the reply can be given.</summary>
/// <typeparam name="TReply">The reply's type.</typeparam>
/// <param name="Address">Where the reply goes, which only the runtime reads.</param>
/// <remarks>
/// <see cref="IActorContext{TMessage}.Keep"/> makes one, and <see cref="IActorContext{TMessage}.Reply"/> replies to it, however
/// many messages, restarts or crashes later.
/// </remarks>
public sealed record Asker<TReply>(string Address);
