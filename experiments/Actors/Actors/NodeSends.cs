using System.Diagnostics.CodeAnalysis;

namespace Meadowlark.Foundation.Actors;

/// <summary>
/// Delivers what a node's actors have saved to send, trying again until each message is handled, and then has its sender
/// forget it, and the receiver told so. Those from one sender to one receiver go one at a time, as the receiver knows a repeat by its number.
/// </summary>
internal sealed class NodeSends : INodeSends
{
    private readonly Lock _gate = new();
    private readonly Dictionary<(string Source, string Kind, string Key), Lane> _lanes = [];
    private readonly HashSet<(string Source, ulong Number)> _known = [];
    private readonly NodeWork _work;
    private readonly INodeActors _actors;

    public NodeSends(NodeWork work, INodeActors actors)
    {
        _work = work;
        _actors = actors;
    }

    public void Add(ActorPath sender, string source, IEnumerable<UnsentMessage> messages)
    {
        lock (_gate)
        {
            // One that stops as it moves saves a last time, and what it has to send is then the other node's to deliver.
            if (!_actors.IsHere(sender))
            {
                return;
            }

            foreach (var message in messages.Where(message => _known.Add((source, message.Number))))
            {
                var to = (source, message.Kind, message.Key);
                if (_lanes.TryGetValue(to, out var known))
                {
                    known.Waiting.Enqueue(message);
                }
                else
                {
                    var lane = new Lane(Sender: sender, Source: source, Waiting: new Queue<UnsentMessage>([message]), Moved: new CancellationTokenSource());
                    _lanes[to] = lane;
                    _work.Run(stopping => DeliverLaneAsync(lane, to, stopping), lane.Moved.Token);
                }
            }
        }
    }

    public void HandOverIfMoved(ActorPath actor)
    {
        if (!_actors.IsHere(actor))
        {
            HandOver(actor, Task.CompletedTask);
        }
    }

    /// <summary>Has an actor read its state again where it is now, once it has stopped here, and so saved a last time.</summary>
    public void HandOver(ActorPath actor, Task stopped) => _work.Run(async stopping =>
    {
        await stopped.WaitAsync(stopping).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        stopping.ThrowIfCancellationRequested();
        await _work.TryUntilDoneAsync(() => _actors.HandOverAsync(actor, stopping), stopping).ConfigureAwait(false);
    });

    /// <summary>Stops delivering for the actors that another node owns now, which goes on where this one was.</summary>
    /// <remarks>What this one has under way may arrive too, which the receiver knows by its number.</remarks>
    public void DropMoved()
    {
        lock (_gate)
        {
            foreach (var (to, lane) in _lanes.Where(each => !_actors.IsHere(each.Value.Sender)).ToList())
            {
                _lanes.Remove(to);
                foreach (var message in lane.Waiting)
                {
                    _known.Remove((lane.Source, message.Number));
                }

                lane.Moved.Cancel();

                // It may have stopped here long ago, for being idle.
                HandOver(lane.Sender, Task.CompletedTask);
            }
        }
    }

    public void Recover(ActorPath actor)
    {
        // Only an actor found by key can send, or be started again by it.
        if (actor.Parent is { Parent: null })
        {
            _work.Run(stopping => _work.TryUntilDoneAsync(() => _actors.StartIfUnsentAsync(actor), stopping));
        }
    }

    /// <summary>Starts every actor of this node that a stop or crash, or another node, left with work to finish.</summary>
    public void RecoverAll() => _work.Run(stopping => _work.TryUntilDoneAsync(() => _actors.StartAllUnsentAsync(stopping), stopping));

    private async Task DeliverLaneAsync(Lane lane, (string Source, string Kind, string Key) to, CancellationToken stopping)
    {
        // A lane starts with a message.
        var command = new CommandId(lane.Source, 0);
        while (TryPeek(lane, to, out var message))
        {
            command = command with { Number = message.Number };
            var answer = await DeliverAsync(lane.Sender, message, command, stopping).ConfigureAwait(false);
            await ForgetAsync(lane.Sender, message, (command, answer with { Trace = message.Trace }), stopping).ConfigureAwait(false);
            lock (_gate)
            {
                // Had it moved, the message may be under way again already.
                stopping.ThrowIfCancellationRequested();
                lane.Waiting.Dequeue();
                _known.Remove((lane.Source, message.Number));
            }
        }

        _actors.Finish(to.Kind, to.Key, command);
    }

    /// <returns>What came back once it was handled.</returns>
    private async Task<SentAnswer> DeliverAsync(ActorPath sender, UnsentMessage message, CommandId command, CancellationToken stopping)
    {
        var failures = 0;
        var answer = SentAnswer.None;
        await _work.TryUntilDoneAsync(
            async () =>
            {
                (var reason, answer) = await _actors.DeliverAsync(message, command, failures, stopping).ConfigureAwait(false);

                // Others, such as a node that is down, are not the message's fault.
                if (reason is nameof(WireAnswer.Failed) or nameof(WireAnswer.Refused) or nameof(WireAnswer.TimedOut) or INodeActors.NotServed && ++failures == NodeWork.FailuresToReport)
                {
                    var why = reason == INodeActors.NotServed
                        ? $"has waited through {failures} tries, as no node serves '{message.Kind}'"
                        : $"was given {failures} times without being handled, the last being {reason}";
                    _actors.ReportStuck(message.Kind, message.Key, $"Message {message.Number} from '{sender}' {why}. It is tried again until it is handled, and later ones from there wait.");
                }

                return reason;
            },
            stopping).ConfigureAwait(false);
        return answer;
    }

    private async Task ForgetAsync(ActorPath sender, UnsentMessage message, (CommandId Command, SentAnswer Answer) handled, CancellationToken stopping)
    {
        var failures = 0;
        await _work.TryUntilDoneAsync(
            async () =>
            {
                var reason = await _actors.ForgetAsync(sender, handled.Command, handled.Answer).WaitAsync(stopping).ConfigureAwait(false);
                if (reason is not null && ++failures == NodeWork.FailuresToReport)
                {
                    _actors.ReportStuck(
                        sender.Parent!.Name, // Not null, as only an actor of a kind can send.
                        sender.Name, $"'{sender}' failed {failures} times to save that message {message.Number}, which it sent to '{message.Kind}/{message.Key}', was handled, or to handle its reply. It is tried again until it does.");
                }

                return reason;
            },
            stopping).ConfigureAwait(false);
    }

    /// <returns>Whether the lane has a message, without which it is removed.</returns>
    private bool TryPeek(Lane lane, (string Source, string Kind, string Key) to, [NotNullWhen(true)] out UnsentMessage? message)
    {
        lock (_gate)
        {
            if (lane.Waiting.TryPeek(out message))
            {
                return true;
            }

            _lanes.Remove(to);
            lane.Moved.Dispose();
            return false;
        }
    }

    /// <param name="Sender">The actor that sent the messages.</param>
    /// <param name="Source">What they are numbered under.</param>
    /// <param name="Waiting">The messages, the first of which is being delivered.</param>
    /// <param name="Moved">Cancelled when the sender is another node's.</param>
    private sealed record Lane(ActorPath Sender, string Source, Queue<UnsentMessage> Waiting, CancellationTokenSource Moved);
}
