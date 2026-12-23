namespace Meadowlark.Foundation.Actors;

/// <summary>The address of a projection, which can wait until its kind has caught up.</summary>
internal sealed class ProjectionRef<TMessage> : IProjectionRef<TMessage>
{
    private readonly IKeyedActorRef<TMessage> _actor;
    private readonly Func<ActorPath, TimeSpan, CancellationToken, Task<CatchUpOutcome>> _catchUp;
    private readonly TimeSpan _replyTimeout;
    private readonly TimeProvider _time;

    /// <param name="actor">The projection.</param>
    /// <param name="catchUp">Waits until its kind has the events of an actor.</param>
    /// <param name="replyTimeout">How long to wait when the caller does not say.</param>
    /// <param name="time">The clock.</param>
    public ProjectionRef(IKeyedActorRef<TMessage> actor, Func<ActorPath, TimeSpan, CancellationToken, Task<CatchUpOutcome>> catchUp, TimeSpan replyTimeout, TimeProvider time)
    {
        _actor = actor;
        _catchUp = catchUp;
        _replyTimeout = replyTimeout;
        _time = time;
    }

    public ActorPath Path => _actor.Path;

    public TellOutcome Tell(TMessage message) => _actor.Tell(message);

    public ValueTask<TellOutcome> TellAsync(TMessage message, CancellationToken cancellationToken) => _actor.TellAsync(message, cancellationToken);

    public ValueTask<DeliveryOutcome> DeliverAsync(TMessage message, TimeSpan? timeout, CommandId? command, CancellationToken cancellationToken) =>
        _actor.DeliverAsync(message, timeout, command, cancellationToken);

    public ValueTask<AskOutcome<TReply>> Ask<TReply>(TMessage request, TimeSpan? timeout, CancellationToken cancellationToken) =>
        _actor.Ask<TReply>(request, timeout, cancellationToken);

    public TellOutcome Forward<TReply>(TMessage request, IReplyTo<TReply> replyTo) => _actor.Forward(request, replyTo);

    public IAsyncEnumerable<TReply> Follow<TReply>(TMessage question, CancellationToken cancellationToken) => _actor.Follow<TReply>(question, cancellationToken);

    public async ValueTask<AskOutcome<TReply>> Ask<TReply>(TMessage question, TimeSpan? timeout, IActorRef? after, CancellationToken cancellationToken)
    {
        if (after is null)
        {
            return await _actor.Ask<TReply>(question, timeout, cancellationToken).ConfigureAwait(false);
        }

        var limit = timeout ?? _replyTimeout;
        var startedAt = _time.GetTimestamp();
        switch (await _catchUp(after.Path, limit, cancellationToken).ConfigureAwait(false))
        {
            case CatchUpOutcome.TimedOut:
                return new AskOutcome<TReply>.TimedOut();
            case CatchUpOutcome.Held:
                return new AskOutcome<TReply>.Failed();
            case CatchUpOutcome.NotServed:
                return new AskOutcome<TReply>.NotAccepted(new TellOutcome.Unreachable($"any node that serves {Path.Parent?.Name}"));
        }

        var left = limit - _time.GetElapsedTime(startedAt);
        return left > TimeSpan.Zero
            ? await _actor.Ask<TReply>(question, left, cancellationToken).ConfigureAwait(false)
            : new AskOutcome<TReply>.TimedOut();
    }
}
