namespace Meadowlark.Foundation.Actors;

/// <summary>The reply channel of an ask made in this process, completed through a task.</summary>
internal sealed class TaskReply<TReply> : IReplyTo<TReply>
{
    private readonly TaskCompletionSource<TReply> _reply = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Lock _gate = new();
    private readonly List<Action> _whenEnded = [];
    private bool _ended;
    private bool _replied;

    public Task<TReply> Task => _reply.Task;

    public void Reply(TReply reply)
    {
        if (Interlocked.Exchange(ref _replied, true))
        {
            throw new InvalidOperationException("A request can be replied to once, but was replied to again.");
        }

        HeldReplies.Send(() => Complete(reply));
    }

    /// <summary>Completes the ask at once, with a reply that came from another node or was held until now.</summary>
    public void Complete(TReply reply) => _reply.TrySetResult(reply);

    public void Fail(Exception error) => _reply.TrySetException(error);

    /// <summary>Runs an action once the ask is over, whatever its outcome, or at once if it already is.</summary>
    public void WhenEnded(Action action)
    {
        lock (_gate)
        {
            if (!_ended)
            {
                _whenEnded.Add(action);
                return;
            }
        }

        action();
    }

    public void End()
    {
        Action[] actions;
        lock (_gate)
        {
            _ended = true;
            actions = [.. _whenEnded];
            _whenEnded.Clear();
        }

        foreach (var action in actions)
        {
            action();
        }
    }
}
