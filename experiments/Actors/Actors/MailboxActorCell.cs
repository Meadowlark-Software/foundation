using System.Diagnostics;

namespace Meadowlark.Foundation.Actors;

/// <summary>
/// One actor: its mailbox, its place in the hierarchy, and the loop that runs it. It is also the actor's address.
/// </summary>
internal sealed class MailboxActorCell<TMessage> : IActorCell, IActorRef<TMessage>
{
    private static readonly TimeSpan DefaultIdleTimeout = TimeSpan.FromMinutes(10);

    private readonly TaskCompletionSource _terminated = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly WatchList _watches = new();
    private readonly ActorInstance<TMessage> _actor;
    private readonly Mailbox<TMessage> _mailbox;
    private readonly SpawnOptions _options;
    private readonly ActorRuntime _runtime;
    private readonly ActorChildren _siblings;
    private readonly ActorLoop<TMessage> _loop;

    public MailboxActorCell(ActorInstance<TMessage> actor, SpawnOptions options, ActorRuntime runtime, ActorChildren siblings)
    {
        _actor = actor;
        _options = options;
        _runtime = runtime;
        _siblings = siblings;
        _mailbox = new Mailbox<TMessage>(options.MailboxCapacity);
        var children = new ActorChildren(this, runtime);
        var context = new CellContext<TMessage>(this, children, _watches, (actor.State, actor.Askers, actor.Kind));
        _loop = new ActorLoop<TMessage>(actor, _mailbox, context, options, (children, siblings), runtime);
    }

    public ActorPath Path => _actor.Path;

    public TimeProvider Time => _runtime.Time;

    public CancellationToken Stopping => _mailbox.Stopping;

    public bool IsEnding => _mailbox.IsEnding;

    /// <summary>Gets a value indicating whether the actor stopped for being idle.</summary>
    public bool IsRetired => _mailbox.IsRetired;

    public Task Terminated => _terminated.Task;

    private TimeSpan? IdleTimeout
    {
        get
        {
            // One not found by key could not be started again.
            var limit = _siblings.AreFoundByKey ? _options.IdleTimeout ?? (_actor.IsStateful ? DefaultIdleTimeout : null) : null;
            return limit == Timeout.InfiniteTimeSpan ? null : limit;
        }
    }

    public void Start(Task after)
    {
        PostSignal(new Signal.Started());
        // RunAsync catches everything and reports it through Terminated, so the task itself is not observed.
        _ = Task.Run(() => RunAsync(after));
    }

    public TellOutcome Tell(TMessage message) => Tell(message, null);

    public TellOutcome Tell(TMessage message, object? replyTo) => _mailbox.Tell(message, replyTo);

    public ValueTask<TellOutcome> TellAsync(TMessage message, CancellationToken cancellationToken) =>
        TellAsync(message, null, cancellationToken);

    public ValueTask<TellOutcome> TellAsync(TMessage message, object? replyTo, CancellationToken cancellationToken) =>
        _mailbox.TellAsync(new Envelope<TMessage>.Message(message) { ReplyTo = replyTo }, cancellationToken);

    public ValueTask<DeliveryOutcome> DeliverAsync(TMessage message, TimeSpan? timeout, CommandId? command, CancellationToken cancellationToken) =>
        DeliverAsync(message, timeout, new Delivery(command), cancellationToken);

    public async ValueTask<DeliveryOutcome> DeliverAsync(
        TMessage? message, TimeSpan? timeout, Delivery delivery, CancellationToken cancellationToken)
    {
        using var deadline = new CancellationTokenSource(timeout ?? _options.ReplyTimeout, Time);
        using var wait = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, deadline.Token);
        var handled = new TaskCompletionSource<DeliveryOutcome>(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            var envelope = new Envelope<TMessage>.Message(message) { Handled = handled, Delivery = delivery };
            var told = await _mailbox.TellAsync(envelope, wait.Token).ConfigureAwait(false);
            return told is TellOutcome.Accepted
                ? await handled.Task.WaitAsync(wait.Token).ConfigureAwait(false)
                : new DeliveryOutcome.NotAccepted(told);
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            return new DeliveryOutcome.TimedOut();
        }
    }

    public ValueTask<AskOutcome<TReply>> Ask<TReply>(TMessage request, TimeSpan? timeout, CancellationToken cancellationToken) =>
        AskExchange.RunAsync<TMessage, TReply>(request, (reply, wait) => TellAsync(request, reply, wait), timeout ?? _options.ReplyTimeout, Time, cancellationToken);

    public TellOutcome Forward<TReply>(TMessage request, IReplyTo<TReply> replyTo) => Request.Forward(request, replyTo, Tell);

    public void RequestStop() => _mailbox.RequestStop();

    public void PostSignal(Signal signal) => _mailbox.Post(new Envelope<TMessage>.SystemSignal(signal));

    public void Supervise(Exception error) => _mailbox.Post(new Envelope<TMessage>.FailedOutside(error));

    public bool AddWatcher(IActorCell watcher) => _watches.AddWatcher(watcher);

    public void RemoveWatcher(IActorCell watcher) => _watches.RemoveWatcher(watcher);

    /// <returns>Whether it was queued, which it is not once the actor has stopped.</returns>
    public bool Post(Envelope<TMessage> envelope) => _mailbox.Post(envelope);

    private async Task RunAsync(Task after)
    {
        // The message that started the actor is one of many, each with a span of its own.
        Activity.Current = null;
        await after.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        var failure = await _loop.RunAsync(IdleTimeout).ConfigureAwait(false);
        _mailbox.Close();
        _watches.Close(this);
        _siblings.Remove(this);
        if (failure is null)
        {
            _terminated.SetResult();
        }
        else
        {
            _terminated.SetException(failure);
            if (_actor.State.IsUnknown)
            {
                _runtime.Node?.Sends.Recover(Path);
            }

            _runtime.Failures.Tell(Path, failure);
        }

        TellOfLost(failure ?? _loop.StoppedFor);
    }

    private void TellOfLost(Exception? cause)
    {
        for (var each = 0; each < _mailbox.Lost; each++)
        {
            _runtime.Node?.CountDropped(nameof(TellOutcome.Stopped));
        }

        if (_mailbox.Lost > 0 && cause is not null)
        {
            _runtime.Failures.Tell(Path, new MessagesLostException($"'{Path}' stopped for a failure, which loses {(_mailbox.Lost == 1 ? "1 message" : $"{_mailbox.Lost} messages")} it had accepted.", cause));
        }
    }
}
