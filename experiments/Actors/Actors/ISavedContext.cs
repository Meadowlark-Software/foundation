namespace Meadowlark.Foundation.Actors;

/// <summary>What an actor whose work is saved may do while it handles a message, an event or a reply, whatever its protocol.</summary>
public interface ISavedContext : IHandlerContext
{
    /// <summary>Gets where to send another actor the messages that must arrive.</summary>
    /// <typeparam name="TOther">The other actor's protocol.</typeparam>
    /// <typeparam name="TKey">The type of its key.</typeparam>
    /// <param name="kind">The other actor's kind, which another node may serve.</param>
    /// <param name="key">Its key, not empty and without <c>/</c>.</param>
    /// <returns>Where to send, while the message is being handled.</returns>
    ISendTo<TOther> To<TOther, TKey>(ActorKind<TOther, TKey> kind, TKey key);
}

/// <summary>What an actor that keeps its state may do while it handles a message or signal. All of it happens once that state is saved, or not at all.</summary>
/// <typeparam name="TMessage">The actor's protocol.</typeparam>
public interface ISavedContext<TMessage> : ISavedContext
{
    /// <summary>
    /// Gets who asked for what is being handled, to keep in the state and <see cref="Reply"/> to, now or while handling a later
    /// message. The generated Receive uses it; a handler takes it as a parameter, and must do either.
    /// </summary>
    /// <typeparam name="TReply">The reply's type.</typeparam>
    /// <param name="request">The request being handled.</param>
    /// <returns>Who asked.</returns>
    /// <remarks>
    /// One who asked waits only as long as they said, so give the ask a long timeout, and ask again after it. An actor that
    /// sent the request waits for good, and handles the reply once.
    /// </remarks>
    Asker<TReply> AskerOf<TReply>(IRequest<TReply> request);

    /// <summary>Replies to one who asked, now or in an earlier message, once the message being handled is saved.</summary>
    /// <typeparam name="TReply">The reply's type.</typeparam>
    /// <param name="asker">Who asked. If it is in the state, take it out now, as each call sends a reply.</param>
    /// <param name="reply">The reply.</param>
    void Reply<TReply>(Asker<TReply> asker, TReply reply);

    /// <summary>Publishes an event about this actor: it is saved with this actor's state, and then added to its stream, once.</summary>
    /// <typeparam name="TEvent">The union of the stream's events.</typeparam>
    /// <typeparam name="TKey">What an event is about, which must be the type of this actor's key.</typeparam>
    /// <param name="stream">The stream, as the union's <c>Stream</c>.</param>
    /// <param name="published">The event, which has happened if this handler's change is saved.</param>
    /// <remarks>
    /// Implement <see cref="IPublisher{TEvent}"/>, and call the <c>Publish</c> that is generated for it, which takes only the event and
    /// uses this one. The actor's node must be given an <see cref="IEventLog"/>.
    /// </remarks>
    void Publish<TEvent, TKey>(EventStream<TEvent, TKey> stream, TEvent published);

    /// <summary>
    /// Has the actor handle a message after a delay, though it or its process stops before then. The reminder is saved with this
    /// actor's state, and is gone only when what its handler did is saved.
    /// </summary>
    /// <param name="message">The message. One equal to it that is still to come is replaced, so to remind again is to put off.</param>
    /// <param name="delay">The delay, by the wall clock. A node that was down at the time gives it when it is back.</param>
    /// <remarks>
    /// An actor that waits for a reminder may stop for being idle, and is started for it. One whose handler fails is handled again
    /// until it does not.
    /// </remarks>
    void Remind(TMessage message, TimeSpan delay);

    /// <summary>Withdraws a <see cref="Remind"/>, once what is being handled is saved.</summary>
    /// <param name="message">A message equal to the one to be reminded of. If there is none, nothing happens.</param>
    void CancelReminder(TMessage message);

    /// <summary>Runs work beside the actor, which goes on handling messages, and tells the actor its result.</summary>
    /// <typeparam name="TResult">What the work gives.</typeparam>
    /// <param name="work">The work, on the thread pool. Its token is cancelled when the actor starts to stop.</param>
    /// <param name="done">Makes the message the result is told as.</param>
    /// <param name="failed">
    /// Makes the message a failure is told as, or <see langword="null"/> to have it handled by the actor's supervision, as if
    /// a handler had thrown it.
    /// </param>
    /// <remarks>
    /// The work starts once the message being handled is saved, and not at all if that fails. It is lost when the actor stops or its
    /// process ends, so work that must be done is a message to an actor that does it. An actor is not idle while it has work. Neither
    /// <paramref name="work"/> nor the others may use the actor's fields, as they run at the same time as its handlers.
    /// </remarks>
    void Run<TResult>(Func<CancellationToken, Task<TResult>> work, Func<TResult, TMessage> done, Func<Exception, TMessage>? failed = null);

    /// <summary>Runs work beside the actor, which goes on handling messages, and replies to a request with its result.</summary>
    /// <typeparam name="TReply">The reply's type.</typeparam>
    /// <param name="replyTo">Where the reply goes: the handler's own, or one kept from an earlier request.</param>
    /// <param name="work">The work, on the thread pool, such as asking another actor. Its token is cancelled when the actor starts to stop.</param>
    /// <remarks>
    /// As with the other <c>Run</c>, the work may not use the actor's fields, and starts once the message is saved. If it throws, or
    /// the actor stops before it is done, the asker is told <see cref="AskOutcome{TReply}.Failed"/>, and what it threw is the
    /// actor's supervision to deal with. To change the actor with the result, have it told as a message instead.
    /// </remarks>
    void Run<TReply>(IReplyTo<TReply> replyTo, Func<CancellationToken, Task<TReply>> work);
}
