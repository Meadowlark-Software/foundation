using System.Diagnostics.CodeAnalysis;
using System.Threading.Channels;

namespace Meadowlark.Foundation.Actors;

/// <summary>
/// One actor: its mailbox, the loop that handles what arrives one envelope at a time, its supervision and its place in
/// the hierarchy. It is also the actor's address and the context its handlers are given.
/// </summary>
[SuppressMessage(
    "Design",
    "CA1001:Types that own disposable fields should be disposable",
    Justification = "An address outlives its actor, and a late tell must not throw. Neither field holds an unmanaged resource: the semaphore's wait handle is never made, and the token source has no timer.")]
internal sealed class MailboxActorCell<TMessage> : IActorCell, IActorRef<TMessage>, IActorContext<TMessage>
{
    private readonly Channel<Envelope> _mailbox = Channel.CreateUnbounded<Envelope>(new UnboundedChannelOptions { SingleReader = true });
    private readonly CancellationTokenSource _stopping = new();
    private readonly TaskCompletionSource _terminated = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly WatchList _watches = new();
    private readonly Lock _timersGate = new();
    private readonly List<ITimer> _timers = [];
    private readonly SemaphoreSlim _room;
    private readonly Func<IActor<TMessage>> _factory;
    private readonly SpawnOptions _options;
    private readonly ActorChildren _siblings;
    private readonly ActorChildren _children;
    private readonly RestartBudget _restarts;
    private IActor<TMessage> _actor;

    public MailboxActorCell(
        ActorPath path, Func<IActor<TMessage>> factory, SpawnOptions options, TimeProvider time, ActorChildren siblings)
    {
        Path = path;
        Time = time;
        _factory = factory;
        _options = options;
        _siblings = siblings;
        // Counts user messages only, so signals and stops are never refused for a full mailbox.
        _room = new SemaphoreSlim(options.MailboxCapacity);
        _children = new ActorChildren(this, time);
        _restarts = new RestartBudget(time);
        _actor = factory();
    }

    public ActorPath Path { get; }

    public TimeProvider Time { get; }

    public IActorRef<TMessage> Self => this;

    public CancellationToken Stopping => _stopping.Token;

    public Task Terminated => _terminated.Task;

    public void Start()
    {
        PostSignal(new Signal.Started());
        // RunAsync catches everything and reports it through Terminated, so the task itself is not observed.
        _ = Task.Run(RunAsync);
    }

    public TellOutcome Tell(TMessage message)
    {
        if (_stopping.IsCancellationRequested)
        {
            return TellOutcomes.Stopped;
        }

        return _room.Wait(0) ? Enqueue(message) : TellOutcomes.MailboxFull;
    }

    public async ValueTask<TellOutcome> TellAsync(TMessage message, CancellationToken cancellationToken)
    {
        if (_stopping.IsCancellationRequested)
        {
            return TellOutcomes.Stopped;
        }

        using var wait = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _stopping.Token);
        try
        {
            await _room.WaitAsync(wait.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return TellOutcomes.Stopped;
        }

        return Enqueue(message);
    }

    public async ValueTask<AskOutcome<TReply>> Ask<TReply>(
        Func<IReplyTo<TReply>, TMessage> request, TimeSpan timeout, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(timeout, TimeSpan.Zero);

        using var deadline = new CancellationTokenSource(timeout, Time);
        using var wait = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, deadline.Token);
        var reply = new TaskReply<TReply>();
        try
        {
            if (await TellAsync(request(reply), wait.Token).ConfigureAwait(false) is TellOutcome.Stopped)
            {
                return new AskOutcome<TReply>.Stopped();
            }

            return new AskOutcome<TReply>.Replied(await reply.Task.WaitAsync(wait.Token).ConfigureAwait(false));
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new AskOutcome<TReply>.TimedOut();
        }
    }

    public IActorRef<TChild> Spawn<TChild>(string name, Func<IActor<TChild>> factory, SpawnOptions? options = null) =>
        _children.Spawn(name, factory, options);

    public void Watch<TOther>(IActorRef<TOther> other) => _watches.Watch(this, WatchList.CellOf(other));

    public void Unwatch<TOther>(IActorRef<TOther> other) => _watches.Unwatch(this, WatchList.CellOf(other));

    public ITimer Schedule(TMessage message, TimeSpan delay, TimeSpan? period = null)
    {
        // A tick that finds the mailbox full or the actor stopped is dropped, as a timer cannot wait.
        var timer = Time.CreateTimer(_ => Tell(message), null, delay, period ?? Timeout.InfiniteTimeSpan);
        lock (_timersGate)
        {
            _timers.Add(timer);
        }

        return timer;
    }

    public void Stop() => RequestStop();

    public void RequestStop()
    {
        if (_stopping.IsCancellationRequested)
        {
            return;
        }

        _stopping.Cancel();
        _mailbox.Writer.TryWrite(new Envelope.StopRequested());
    }

    public void PostSignal(Signal signal) => _mailbox.Writer.TryWrite(new Envelope.SystemSignal(signal));

    public void EscalateFromChild(Exception error) => _mailbox.Writer.TryWrite(new Envelope.ChildEscalated(error));

    public bool AddWatcher(IActorCell watcher) => _watches.AddWatcher(watcher);

    public void RemoveWatcher(IActorCell watcher) => _watches.RemoveWatcher(watcher);

    private TellOutcome Enqueue(TMessage message)
    {
        if (_mailbox.Writer.TryWrite(new Envelope.Message(message)))
        {
            return TellOutcomes.Delivered;
        }

        _room.Release();
        return TellOutcomes.Stopped;
    }

    private async Task RunAsync()
    {
        Exception? runtimeFailure = null;
        try
        {
            await foreach (var envelope in _mailbox.Reader.ReadAllAsync().ConfigureAwait(false))
            {
                if (envelope is Envelope.StopRequested)
                {
                    break;
                }

                if (envelope is Envelope.Message)
                {
                    _room.Release();
                }

                // Once stopping, what is still queued is dropped rather than handled.
                if (!_stopping.IsCancellationRequested)
                {
                    await HandleAsync(envelope).ConfigureAwait(false);
                }
            }

            await FinishAsync().ConfigureAwait(false);
        }
#pragma warning disable CA1031 // A failure of the runtime or of a supervision strategy is a bug, reported through Terminated.
        catch (Exception error)
#pragma warning restore CA1031
        {
            runtimeFailure = error;
            _watches.Close(this);
            _siblings.Remove(this);
        }

        if (runtimeFailure is null)
        {
            _terminated.SetResult();
        }
        else
        {
            _terminated.SetException(runtimeFailure);
        }
    }

    private async Task HandleAsync(Envelope envelope)
    {
        try
        {
            switch (envelope)
            {
                case Envelope.Message message:
                    await _actor.Receive(message.Value, this).ConfigureAwait(false);
                    break;
                case Envelope.SystemSignal signal:
                    await _actor.OnSignal(signal.Signal, this).ConfigureAwait(false);
                    break;
                case Envelope.ChildEscalated escalated:
                    await SuperviseAsync(escalated.Error).ConfigureAwait(false);
                    break;
                case Envelope.StopRequested:
                    break;
            }
        }
#pragma warning disable CA1031 // Whatever a handler throws is the supervision strategy's to judge.
        catch (Exception error)
#pragma warning restore CA1031
        {
            await SuperviseAsync(error).ConfigureAwait(false);
        }
    }

    private async Task SuperviseAsync(Exception error)
    {
        switch (_options.Supervision(Path, error))
        {
            case SupervisorDirective.Resume:
                break;
            case SupervisorDirective.Restart restart when _restarts.TryTake(restart):
                await _children.StopAllAsync(close: false).ConfigureAwait(false);
                _actor = _factory();
                await HandleAsync(new Envelope.SystemSignal(new Signal.Restarted(error))).ConfigureAwait(false);
                break;
            case SupervisorDirective.Restart:
            case SupervisorDirective.Stop:
                RequestStop();
                break;
            case SupervisorDirective.Escalate:
                RequestStop();
                _siblings.Escalate(error);
                break;
        }
    }

    private async Task FinishAsync()
    {
        await _children.StopAllAsync(close: true).ConfigureAwait(false);

        ITimer[] timers;
        lock (_timersGate)
        {
            timers = [.. _timers];
            _timers.Clear();
        }

        foreach (var timer in timers)
        {
            await timer.DisposeAsync().ConfigureAwait(false);
        }

        try
        {
            await _actor.OnSignal(new Signal.Stopping(), this).ConfigureAwait(false);
        }
        finally
        {
            _mailbox.Writer.TryComplete();
            _watches.Close(this);
            _siblings.Remove(this);
        }
    }

    private closed record Envelope
    {
        public sealed record Message(TMessage Value) : Envelope;

        public sealed record SystemSignal(Signal Signal) : Envelope;

        public sealed record ChildEscalated(Exception Error) : Envelope;

        public sealed record StopRequested : Envelope;
    }
}
