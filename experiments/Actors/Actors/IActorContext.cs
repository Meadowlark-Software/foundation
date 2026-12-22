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
    /// <param name="message">The message, which cannot expect a reply.</param>
    /// <remarks>
    /// Only an actor that keeps its state and is served by a node can send, and only while it handles a message. If the
    /// handler then fails, nothing is sent. Messages to one actor arrive in order. One that keeps its state handles each
    /// once; another may be given one twice.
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

    /// <summary>Stops the actor once it has handled the current message; messages still queued are dropped.</summary>
    void Stop();
}
