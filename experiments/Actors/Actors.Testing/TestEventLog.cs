using System.Runtime.CompilerServices;

namespace Meadowlark.Foundation.Actors.Testing;

/// <summary>Represents the events of one test.</summary>
internal sealed class TestEventLog : IEventLog
{
    private const string Log = "test";

    private readonly Lock _gate = new();
    private readonly Dictionary<string, List<LoggedEvent>> _events = new(StringComparer.Ordinal);
    private readonly HashSet<CommandId> _added = [];
    private TaskCompletionSource _changed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public EventLogEnd EndOf(string stream)
    {
        lock (_gate)
        {
            return new EventLogEnd(Log, (ulong)EventsOf(stream).Count);
        }
    }

    public IReadOnlyList<LoggedEvent> All(string stream)
    {
        lock (_gate)
        {
            return [.. EventsOf(stream)];
        }
    }

    public void Add(string stream, string key, byte[] json, DateTimeOffset publishedAt)
    {
        lock (_gate)
        {
            var events = EventsOf(stream);
            events.Add(new LoggedEvent(Number: (ulong)events.Count + 1, Key: key, Json: json, PublishedAt: publishedAt));
            _changed.SetResult();
            _changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }
    }

    public ValueTask AppendAsync(string stream, string key, byte[] json, DateTimeOffset publishedAt, CommandId id, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_added.Add(id))
            {
                Add(stream, key, json, publishedAt);
            }

            return ValueTask.CompletedTask;
        }
    }

    public ValueTask<EventLogEnd> FindEndAsync(string stream, CancellationToken cancellationToken) => ValueTask.FromResult(EndOf(stream));

    public async IAsyncEnumerable<LoggedEvent> ReadAsync(string stream, ulong after, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        while (true)
        {
            LoggedEvent? next;
            Task changed;
            lock (_gate)
            {
                next = EventsOf(stream).ElementAtOrDefault((int)after);
                changed = _changed.Task;
            }

            if (next is null)
            {
                await changed.WaitAsync(cancellationToken).ConfigureAwait(false);
                continue;
            }

            yield return next;
            after = next.Number;
        }
    }

    // Called with the gate held.
    private List<LoggedEvent> EventsOf(string stream)
    {
        if (!_events.TryGetValue(stream, out var events))
        {
            _events[stream] = events = [];
        }

        return events;
    }
}
