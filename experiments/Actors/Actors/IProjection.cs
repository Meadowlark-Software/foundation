namespace Meadowlark.Foundation.Actors;

/// <summary>An actor whose state is worked out from events, whatever they are. Implement <see cref="IProjection{TEvent, TMessage, TState}"/>.</summary>
public interface IProjection : IStateful
{
    /// <summary>Works an event into the state. The generator implements it.</summary>
    /// <param name="given">The event.</param>
    void Apply(GivenEvent given);
}

/// <summary>An actor whose state is worked out from events alone, from the first there ever was, and which answers questions about it.</summary>
/// <typeparam name="TEvent">The union of events, marked with <see cref="EventStreamAttribute{TKey}"/>.</typeparam>
/// <typeparam name="TMessage">The questions it answers: a union marked with <see cref="ProjectionAttribute{TKey}"/>, which has the type of its keys.</typeparam>
/// <typeparam name="TState">The state: an immutable positional record of what a message can hold.</typeparam>
/// <remarks>
/// Its class says which actors an event is given to, with <c>static IEnumerable&lt;TKey&gt; KeysOf(TEvent given)</c>, and what the
/// event changes, with <c>void Handle(TEvent given)</c>. Either may also take an <see cref="EventInfo{TKey}"/>.
/// <para>
/// It handles each event once. It can be worked out again at any time by serving it as another kind, see
/// <see cref="ProjectionKind{TMessage, TKey}.As"/>. So it may do nothing else, and must come out the same each time, or the build fails:
/// its handlers get no context, its constructor takes only its key, it does not use the time or anything random, and every
/// message of its protocol must be an <see cref="IQuestion{TReply}"/>.
/// </para>
/// </remarks>
public interface IProjection<TEvent, TMessage, TState> : IActorRole<TMessage>, IProjection, IStateful<TState>
{
    /// <summary>Answers one question.</summary>
    /// <param name="message">The question.</param>
    /// <param name="context">Where the reply goes.</param>
    /// <returns>A task that completes when it is answered.</returns>
    ValueTask Receive(TMessage message, IHandlerContext context);

    ValueTask IActorRole<TMessage>.ReceiveAsync(TMessage message, CellContext<TMessage> context) => Receive(message, context);

    ValueTask IActorRole<TMessage>.SignalAsync(Signal signal, CellContext<TMessage> context) => ValueTask.CompletedTask;

    ValueTask IActorRole<TMessage>.ReceiveEventAsync(GivenEvent given, CellContext<TMessage> context)
    {
        Apply(given);
        return ValueTask.CompletedTask;
    }
}
