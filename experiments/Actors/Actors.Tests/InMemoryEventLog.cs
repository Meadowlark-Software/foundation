using System.Runtime.CompilerServices;

namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>Keeps events for one test's nodes, and can fail as a broker does.</summary>
internal sealed class InMemoryEventLog : IEventLog
{
    private readonly Lock _gate = new();
    private readonly List<LoggedEvent> _events = [];
    private readonly Dictionary<string, CommandId> _lastOf = new(StringComparer.Ordinal);
    private string _log = "1";
    private int _readers;
    private TaskCompletionSource _added = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Gets or sets how many of the next appends fail before they do anything.</summary>
    public int FailAppends { get; set; }

    /// <summary>Gets or sets how many of the next appends are done, but fail as if the answer was lost.</summary>
    public int LoseAnswers { get; set; }

    /// <summary>Gets or sets the event after which a reading fails, once.</summary>
    public ulong? BreakAfter { get; set; }

    /// <summary>Gets how many readings go on.</summary>
    public int Readers => Volatile.Read(ref _readers);

    public IReadOnlyList<LoggedEvent> Events
    {
        get
        {
            lock (_gate)
            {
                return [.. _events];
            }
        }
    }

    /// <summary>Has the log be another of the same name, as when a broker lost its disk.</summary>
    public void StartOver()
    {
        lock (_gate)
        {
            _events.Clear();
            _lastOf.Clear();
            _log += "1";
        }
    }

    public void Add(string key, byte[] json, DateTimeOffset publishedAt = default)
    {
        lock (_gate)
        {
            _events.Add(new LoggedEvent(Number: (ulong)_events.Count + 1, Key: key, Json: json, PublishedAt: publishedAt));
            _added.SetResult();
            _added = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }
    }

    public ValueTask AppendAsync(string stream, string key, byte[] json, DateTimeOffset publishedAt, CommandId id, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (FailAppends > 0)
            {
                FailAppends--;
                throw new TimeoutException("The log is down.");
            }

            if (_lastOf.TryGetValue(key, out var last) && last.Source == id.Source && last.Number >= id.Number)
            {
                return ValueTask.CompletedTask;
            }

            _lastOf[key] = id;
            Add(key, json, publishedAt);
            if (LoseAnswers > 0)
            {
                LoseAnswers--;
                throw new TimeoutException("The log's answer was lost.");
            }

            return ValueTask.CompletedTask;
        }
    }

    public ValueTask<EventLogEnd> FindEndAsync(string stream, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            return ValueTask.FromResult(new EventLogEnd(_log, (ulong)_events.Count));
        }
    }

    public async IAsyncEnumerable<LoggedEvent> ReadAsync(string stream, ulong after, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _readers);
        try
        {
            while (true)
            {
                LoggedEvent? next;
                Task added;
                lock (_gate)
                {
                    next = _events.ElementAtOrDefault((int)after);
                    added = _added.Task;
                }

                if (next is null)
                {
                    await added.WaitAsync(cancellationToken);
                    continue;
                }

                yield return next;
                after = next.Number;
                if (BreakAfter == after)
                {
                    BreakAfter = null;
                    throw new TimeoutException("The log broke off.");
                }
            }
        }
        finally
        {
            Interlocked.Decrement(ref _readers);
        }
    }
}
