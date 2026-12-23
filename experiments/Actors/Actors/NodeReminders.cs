namespace Meadowlark.Foundation.Actors;

/// <summary>Waits for the reminders of a node's actors, whether these are running or not, and gives each when it is due.</summary>
internal sealed class NodeReminders
{
    // A timer has a longest wait of its own, and does not see the wall clock being set.
    private static readonly TimeSpan LongestWait = TimeSpan.FromHours(1);

    private readonly Lock _gate = new();
    private readonly Dictionary<ActorPath, Dictionary<CommandId, CancellationTokenSource>> _waiting = [];
    private readonly NodeWork _work;
    private readonly INodeActors _actors;
    private readonly TimeProvider _time;

    public NodeReminders(NodeWork work, INodeActors actors, TimeProvider time)
    {
        _work = work;
        _actors = actors;
        _time = time;
    }

    /// <summary>Waits no longer for the reminders of actors that another node owns now, which it does.</summary>
    public void DropMoved()
    {
        lock (_gate)
        {
            foreach (var actor in _waiting.Keys.Where(actor => !_actors.IsHere(actor)).ToList())
            {
                Set(actor, []);
            }
        }
    }

    /// <summary>Waits for all the reminders an actor has saved, and no longer for others it had.</summary>
    public void Set(ActorPath actor, IReadOnlyList<Reminder> reminders)
    {
        lock (_gate)
        {
            // One that stops as it moves saves a last time. Seen under the lock, so that DropMoved misses none.
            if (reminders.Count > 0 && !_actors.IsHere(actor))
            {
                return;
            }

            if (!_waiting.TryGetValue(actor, out var waiting))
            {
                if (reminders.Count == 0)
                {
                    return;
                }

                _waiting[actor] = waiting = [];
            }

            foreach (var (command, stop) in waiting.Where(each => reminders.All(reminder => reminder.Command != each.Key)).ToList())
            {
                waiting.Remove(command);
                stop.Cancel();
                stop.Dispose();
            }

            foreach (var reminder in reminders.Where(reminder => !waiting.ContainsKey(reminder.Command)))
            {
                var stop = new CancellationTokenSource();
                waiting[reminder.Command] = stop;
                _work.Run(stopping => GiveAsync(actor, reminder, stopping), stop.Token);
            }

            if (waiting.Count == 0)
            {
                _waiting.Remove(actor);
            }
        }
    }

    private async Task GiveAsync(ActorPath actor, Reminder reminder, CancellationToken stopping)
    {
        while (reminder.Due - _time.GetUtcNow() is var left && left > TimeSpan.Zero)
        {
            // Rounded up, as a timer that ticks a little early would otherwise be followed by many of no wait.
            var wait = left < LongestWait ? left + TimeSpan.FromMilliseconds(1) : LongestWait;
            var waited = Task.Delay(wait, _time, stopping);

            // A clock moved on since it was read, as a test's own is, would otherwise have passed the reminder before the wait began.
            if (reminder.Due > _time.GetUtcNow())
            {
                await waited.ConfigureAwait(false);
            }
        }

        var failures = 0;
        await _work.TryUntilDoneAsync(
            async () =>
            {
                var reason = await _actors.RemindAsync(actor, reminder).WaitAsync(stopping).ConfigureAwait(false);
                if (reason is not null && ++failures == NodeWork.FailuresToReport)
                {
                    _actors.ReportStuck(
                        actor.Parent!.Name, // Not null, as only an actor of a kind can be reminded.
                        actor.Name, $"'{actor}' failed {failures} times to handle a reminder that was due at {reminder.Due:O}. It is given again until it does.");
                }

                return reason;
            },
            stopping).ConfigureAwait(false);
    }
}
