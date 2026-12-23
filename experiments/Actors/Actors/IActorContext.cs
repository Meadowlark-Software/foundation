namespace Meadowlark.Foundation.Actors;

/// <summary>What a worker may do while it handles a message or signal. All of it ends with the actor and its process.</summary>
/// <typeparam name="TMessage">The actor's protocol.</typeparam>
public interface IActorContext<TMessage> : IHandlerContext
{
    /// <summary>Gets the actor's own address, which stops working when the actor stops.</summary>
    /// <remarks>Others should find an actor served by a node by its key, which starts it again.</remarks>
    IActorRef<TMessage> Self { get; }

    /// <summary>Starts a child actor, which stops when this actor stops or restarts.</summary>
    /// <typeparam name="TChild">The child's protocol.</typeparam>
    /// <param name="name">The child's name, unique among this actor's children, without <c>/</c>.</param>
    /// <param name="factory">Makes the child, again on each restart.</param>
    /// <param name="options">The child's mailbox and supervision, or <see cref="SpawnOptions.Default"/>.</param>
    /// <returns>The child's address.</returns>
    IActorRef<TChild> Spawn<TChild>(string name, Func<IActor<TChild>> factory, SpawnOptions? options = null);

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
    /// <remarks>
    /// The timer ends with the actor, and with its process. For what must happen, however long from now, use the
    /// <see cref="ISavedContext{TMessage}.Remind"/> of an actor that keeps its state. An actor with a timer is not idle.
    /// </remarks>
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
    /// same time as its handlers. Work is lost when the actor stops or its process ends; its result still comes if the actor restarts.
    /// </remarks>
    void Run<TResult>(Func<CancellationToken, Task<TResult>> work, Func<TResult, TMessage> done, Func<Exception, TMessage>? failed = null);

    /// <summary>Runs work beside the actor, which goes on handling messages, and replies to a request with its result.</summary>
    /// <typeparam name="TReply">The reply's type.</typeparam>
    /// <param name="replyTo">Where the reply goes: the handler's own, or one kept from an earlier request.</param>
    /// <param name="work">The work, on the thread pool, such as asking another actor. Its token is cancelled when the actor starts to stop.</param>
    /// <remarks>
    /// As with the other <c>Run</c>, the work may not use the actor's fields. If it throws, or the actor stops before it is done, the
    /// asker is told <see cref="AskOutcome{TReply}.Failed"/>, and what it threw is the actor's supervision to deal with. To change
    /// the actor with the result, have it told as a message instead.
    /// </remarks>
    void Run<TReply>(IReplyTo<TReply> replyTo, Func<CancellationToken, Task<TReply>> work);

    /// <summary>Stops the actor once it has handled the current message; messages still queued are dropped.</summary>
    void Stop();
}
