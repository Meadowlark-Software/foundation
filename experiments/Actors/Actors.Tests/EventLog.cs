namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>What the test actors saw, in order, and a way to wait until an entry is written.</summary>
internal sealed class EventLog
{
    private readonly Lock _gate = new();
    private readonly List<string> _entries = [];
    private readonly List<(string Entry, TaskCompletionSource Reached)> _waits = [];

    public IReadOnlyList<string> Entries
    {
        get
        {
            lock (_gate)
            {
                return [.. _entries];
            }
        }
    }

    public void Add(string entry)
    {
        TaskCompletionSource[] reached;
        lock (_gate)
        {
            _entries.Add(entry);
            reached = [.. _waits.Where(wait => wait.Entry == entry).Select(wait => wait.Reached)];
            _waits.RemoveAll(wait => wait.Entry == entry);
        }

        foreach (var wait in reached)
        {
            wait.SetResult();
        }
    }

    public Task Reached(string entry)
    {
        lock (_gate)
        {
            if (_entries.Contains(entry))
            {
                return Task.CompletedTask;
            }

            var wait = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _waits.Add((entry, wait));
            return wait.Task.WaitAsync(TestContext.Current.CancellationToken);
        }
    }

    public void Record(ActorPath actor, Signal signal) => Record(actor.ToString(), signal);

    public void Record(string actor, Signal signal) => Add(signal switch
    {
        Signal.Started => $"{actor} started",
        Signal.Restarted restarted => $"{actor} restarted: {restarted.Cause.Message}",
        Signal.Stopping => $"{actor} stopping",
        Signal.Terminated terminated => $"{actor} saw {terminated.Actor} terminate",
    });
}
