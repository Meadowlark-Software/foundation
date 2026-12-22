using System.Diagnostics.CodeAnalysis;

namespace Meadowlark.Foundation.Actors;

/// <summary>
/// Delivers what a node's actors have saved to send, trying again until each message is handled, and then has its sender
/// forget it, and the receiver told so. Those from one sender to one receiver go one at a time, as the receiver knows a repeat by its number.
/// </summary>
internal sealed class NodeSends : INodeSends, IAsyncDisposable
{
    private static readonly TimeSpan FirstDelay = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan LongestDelay = TimeSpan.FromSeconds(30);

    private readonly CancellationTokenSource _stopping = new();
    private readonly Lock _gate = new();
    private readonly Dictionary<(string Source, string Kind, string Key), Queue<UnsentMessage>> _lanes = [];
    private readonly HashSet<(string Source, ulong Number)> _known = [];
    private readonly HashSet<Task> _running = [];
    private readonly NodeLink _link;
    private readonly INodeActors _actors;

    public NodeSends(NodeLink link, INodeActors actors)
    {
        _link = link;
        _actors = actors;
    }

    public void Add(ActorPath sender, string source, IEnumerable<UnsentMessage> messages)
    {
        lock (_gate)
        {
            foreach (var message in messages.Where(message => _known.Add((source, message.Number))))
            {
                var lane = (source, message.Kind, message.Key);
                if (_lanes.TryGetValue(lane, out var waiting))
                {
                    waiting.Enqueue(message);
                }
                else
                {
                    _lanes[lane] = new Queue<UnsentMessage>([message]);
                    Run(stopping => DeliverLaneAsync(sender, lane, stopping));
                }
            }
        }
    }

    public void Recover(ActorPath actor)
    {
        // Only an actor found by key can send, or be started again by it.
        if (actor.Parent is { Parent: null })
        {
            Run(stopping => TryUntilDoneAsync(() => _actors.StartIfUnsentAsync(actor), stopping));
        }
    }

    /// <summary>Starts every actor of this node that a stop or crash left with unsent messages.</summary>
    public void RecoverAll() => Run(stopping => TryUntilDoneAsync(() => _actors.StartAllUnsentAsync(stopping), stopping));

    /// <summary>Stops delivering. What is not yet handled stays saved, for the next start.</summary>
    public async ValueTask DisposeAsync()
    {
        Task[] running;
        lock (_gate)
        {
            if (_stopping.IsCancellationRequested)
            {
                return;
            }

            _stopping.Cancel();
            running = [.. _running];
        }

        await Task.WhenAll(running).ConfigureAwait(false);
        _stopping.Dispose();
    }

    private void Run(Func<CancellationToken, Task> work)
    {
        lock (_gate)
        {
            if (_stopping.IsCancellationRequested)
            {
                return;
            }

            var stopping = _stopping.Token;
            var task = Task.Run(() => RunUntilStoppedAsync(work, stopping), CancellationToken.None);
            _running.Add(task);
            _ = task.ContinueWith(Forget, TaskScheduler.Default);
        }
    }

    private void Forget(Task task)
    {
        lock (_gate)
        {
            _running.Remove(task);
        }
    }

    private static async Task RunUntilStoppedAsync(Func<CancellationToken, Task> work, CancellationToken stopping)
    {
        try
        {
            await work(stopping).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested)
        {
            // The node is stopping, and what was left is saved.
        }
    }

    private async Task DeliverLaneAsync(ActorPath sender, (string Source, string Kind, string Key) lane, CancellationToken stopping)
    {
        // A lane starts with a message.
        var command = new CommandId(lane.Source, 0);
        while (TryPeek(lane, out var message))
        {
            command = command with { Number = message.Number };
            await TryUntilDoneAsync(() => _actors.DeliverAsync(message, command, stopping), stopping).ConfigureAwait(false);
            await TryUntilDoneAsync(() => _actors.ForgetAsync(sender, command).WaitAsync(stopping), stopping).ConfigureAwait(false);
            lock (_gate)
            {
                _lanes[lane].Dequeue();
                _known.Remove((lane.Source, message.Number));
            }
        }

        _actors.Finish(lane.Kind, lane.Key, command);
    }

    /// <returns>Whether the lane has a message, without which it is removed.</returns>
    private bool TryPeek((string Source, string Kind, string Key) lane, [NotNullWhen(true)] out UnsentMessage? message)
    {
        lock (_gate)
        {
            if (_lanes[lane].TryPeek(out message))
            {
                return true;
            }

            _lanes.Remove(lane);
            return false;
        }
    }

    /// <param name="attempt">Gives <see langword="null"/> once done, or a word for why not.</param>
    /// <param name="stopping">Ends the attempts.</param>
    private async Task TryUntilDoneAsync(Func<Task<string?>> attempt, CancellationToken stopping)
    {
        for (var delay = FirstDelay; ; delay = delay * 2 < LongestDelay ? delay * 2 : LongestDelay)
        {
            string? reason;
            try
            {
                reason = await attempt().ConfigureAwait(false);
            }
#pragma warning disable CA1031 // Whatever went wrong, the message is saved, so trying again is all there is to do.
            catch (Exception error) when (!stopping.IsCancellationRequested)
#pragma warning restore CA1031
            {
                reason = error.GetType().Name;
            }

            if (reason is null)
            {
                return;
            }

            _link.CountRetried(reason);
            await Task.Delay(delay, _link.Time, stopping).ConfigureAwait(false);
        }
    }
}
