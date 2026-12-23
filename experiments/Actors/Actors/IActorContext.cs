namespace Meadowlark.Foundation.Actors;

/// <summary>What an actor may do while it handles a message or signal.</summary>
/// <typeparam name="TMessage">The actor's protocol.</typeparam>
public interface IActorContext<TMessage>
{
    /// <summary>Gets the actor's own address, which stops working when the actor stops.</summary>
    /// <remarks>Others should find an actor served by a node by its key, which starts it again.</remarks>
    IActorRef<TMessage> Self { get; }

    /// <summary>Gets the clock the actor system was given.</summary>
    TimeProvider Time { get; }

    /// <summary>Gets a token cancelled when the actor starts to stop.</summary>
    CancellationToken Stopping { get; }

    /// <summary>
    /// Gets which message is being handled, the same however often it is handled again, or <see langword="null"/> for one that
    /// was only told or asked, a reply or a signal. Give it to an outside service, so that the service can tell a repeat.
    /// </summary>
    CommandId? Command { get; }

    /// <summary>Gets where the reply to the request being handled goes. The generated Receive uses it; a handler takes it as a parameter.</summary>
    /// <typeparam name="TReply">The reply's type.</typeparam>
    /// <param name="request">The request being handled.</param>
    /// <returns>The reply channel, which drops the reply when nobody waits for one.</returns>
    IReplyTo<TReply> ReplyTo<TReply>(IRequest<TReply> request);

    /// <summary>
    /// Makes who asked something the actor's state can hold, to <see cref="Reply"/> to while handling a later message. The
    /// handler takes the <see cref="IReplyTo{TReply}"/>, and must save what this returns.
    /// </summary>
    /// <typeparam name="TReply">The reply's type.</typeparam>
    /// <param name="replyTo">Where the reply would go now.</param>
    /// <returns>Who asked.</returns>
    /// <remarks>
    /// Only an actor that keeps its state and is served by a node can. One who asked waits only as long as they said, so give
    /// the ask a long timeout, and ask again after it. An actor that used <see cref="Send"/> waits for good, and handles the reply once.
    /// </remarks>
    Asker<TReply> Keep<TReply>(IReplyTo<TReply> replyTo);

    /// <summary>Replies to one kept from an earlier message, once the message being handled is saved.</summary>
    /// <typeparam name="TReply">The reply's type.</typeparam>
    /// <param name="asker">Who asked. Take it out of the state now, as each call sends a reply.</param>
    /// <param name="reply">The reply.</param>
    void Reply<TReply>(Asker<TReply> asker, TReply reply);

    /// <summary>Starts a child actor, which stops when this actor stops or restarts.</summary>
    /// <typeparam name="TChild">The child's protocol.</typeparam>
    /// <param name="name">The child's name, unique among this actor's children, without <c>/</c>.</param>
    /// <param name="factory">Makes the child, again on each restart.</param>
    /// <param name="options">The child's mailbox and supervision, or <see cref="SpawnOptions.Default"/>.</param>
    /// <returns>The child's address.</returns>
    IActorRef<TChild> Spawn<TChild>(string name, Func<IActor<TChild>> factory, SpawnOptions? options = null);

    /// <summary>Sends a message that must arrive: it is saved with this actor's state, and then sent until it is handled.</summary>
    /// <typeparam name="TOther">The other actor's protocol.</typeparam>
    /// <param name="actor">The other actor, found by kind and key from a node.</param>
    /// <param name="message">
    /// The message. If it is a request, its reply comes to this actor's <c>HandleReply</c> for it, a method that takes the request and
    /// the reply, and if it likes the other's key and the context.
    /// </param>
    /// <remarks>
    /// Only an actor that keeps its state and is served by a node can send, and only while it handles a message. If the
    /// handler then fails, nothing is sent. Messages to one actor arrive in order. One that keeps its state handles each
    /// once; another may be given one twice. A reply is handled once, however often either process ends in between, and a
    /// receiver must give it before its handler returns, or <see cref="Keep"/> who sent the request.
    /// </remarks>
    void Send<TOther>(IActorRef<TOther> actor, TOther message);

    /// <summary>Asks for a <see cref="Signal.Terminated"/> when another actor stops, at once if it already has.</summary>
    /// <typeparam name="TOther">The other actor's protocol.</typeparam>
    /// <param name="other">The other actor.</param>
    void Watch<TOther>(IActorRef<TOther> other);

    /// <summary>Withdraws a <see cref="Watch{TOther}"/>.</summary>
    /// <typeparam name="TOther">The other actor's protocol.</typeparam>
    /// <param name="other">The other actor.</param>
    void Unwatch<TOther>(IActorRef<TOther> other);

    /// <summary>Tells the actor a message after a delay, and then every period if one is given, until it stops.</summary>
    /// <param name="message">The message.</param>
    /// <param name="delay">The delay before the first.</param>
    /// <param name="period">The time between later ones, or <see langword="null"/> for one only.</param>
    /// <returns>The timer, which the caller may dispose to cancel it. One with no period is done once it has ticked.</returns>
    ITimer Schedule(TMessage message, TimeSpan delay, TimeSpan? period = null);

    /// <summary>Runs work beside the actor, which goes on handling messages, and tells the actor its result.</summary>
    /// <typeparam name="TResult">What the work gives.</typeparam>
    /// <param name="work">The work, on the thread pool. Its token is cancelled when the actor starts to stop.</param>
    /// <param name="done">Makes the message the result is told as.</param>
    /// <param name="failed">
    /// Makes the message a failure is told as, or <see langword="null"/> to have it handled by the actor's supervision, as if
    /// a handler had thrown it.
    /// </param>
    /// <remarks>
    /// An actor is not idle while it has work. Neither <paramref name="work"/> nor the others may use the actor's fields, as they run at the
    /// same time as its handlers. For an actor that keeps its state, the work starts once the message being handled is saved,
    /// and not at all if that fails. Work is lost when the actor stops or its process ends; its result still comes if the actor restarts.
    /// </remarks>
    void Run<TResult>(Func<CancellationToken, Task<TResult>> work, Func<TResult, TMessage> done, Func<Exception, TMessage>? failed = null);

    /// <summary>Runs work beside the actor, which goes on handling messages, and replies to a request with its result.</summary>
    /// <typeparam name="TReply">The reply's type.</typeparam>
    /// <param name="replyTo">Where the reply goes: the handler's own, or one kept from an earlier request.</param>
    /// <param name="work">The work, on the thread pool, such as asking another actor. Its token is cancelled when the actor starts to stop.</param>
    /// <remarks>
    /// As with the other <c>Run</c>, the work may not use the actor's fields, and for an actor that keeps its state it starts
    /// once the message is saved. If it throws, or the actor stops before it is done, the asker is told
    /// <see cref="AskOutcome{TReply}.Failed"/>, and what it threw is the actor's supervision to deal with. To change the actor
    /// with the result, have it told as a message instead.
    /// </remarks>
    void Run<TReply>(IReplyTo<TReply> replyTo, Func<CancellationToken, Task<TReply>> work);

    /// <summary>Stops the actor once it has handled the current message; messages still queued are dropped.</summary>
    void Stop();
}
