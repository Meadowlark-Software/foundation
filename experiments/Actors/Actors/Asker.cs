namespace Meadowlark.Foundation.Actors;

/// <summary>Who waits for the reply to a request, kept in an actor's state until the reply can be given.</summary>
/// <typeparam name="TReply">The reply's type.</typeparam>
/// <param name="Address">Where the reply goes, which only the runtime reads.</param>
/// <remarks>
/// A handler takes one after the request, and must put it in the state or reply to it. <see cref="IActorContext{TMessage}.Reply"/>
/// replies to it, however many messages, restarts or crashes later.
/// </remarks>
public sealed record Asker<TReply>(string Address);
