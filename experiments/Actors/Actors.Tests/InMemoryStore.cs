using System.Collections.Concurrent;

namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>States kept for one test, whose saves it can hold up or break.</summary>
internal sealed class InMemoryStore : INodeStore
{
    private readonly ConcurrentDictionary<string, StoredState> _states = new(StringComparer.Ordinal);

    private readonly ConcurrentDictionary<string, ulong> _marks = new(StringComparer.Ordinal);
    private readonly Lock _gate = new();
    private readonly Dictionary<string, NodeClaim> _claims = new(StringComparer.Ordinal);
    private ulong _lastMark;

    public int Saves { get; private set; }

    /// <summary>Gets the actors marked as having work to finish.</summary>
    public IEnumerable<string> Marked => _marks.Keys;

    /// <summary>Gets the nodes that hold their names.</summary>
    public IEnumerable<string> Claims => _claims.Keys;

    /// <summary>Gets a value indicating whether no actor has anything still to send or publish.</summary>
    public bool AreAllSent => _states.Values.All(state => state.Json is not { } json || !System.Text.Encoding.UTF8.GetString(json).Contains("\"unsent\":[{", StringComparison.Ordinal));

    /// <summary>Gets how many saves wait for <see cref="BeforeSave"/>.</summary>
    public int Waiting { get; private set; }

    /// <summary>Gets or sets what each save waits for before it is done.</summary>
    public Task BeforeSave { get; set; } = Task.CompletedTask;

    /// <summary>Gets or sets a value indicating whether the next save is done, but fails as if its answer was lost.</summary>
    public bool LoseNextAnswer { get; set; }

    /// <summary>Gets or sets a value indicating whether nodes cannot say that they run, nor see which others do.</summary>
    public bool AreClaimsDown { get; set; }

    /// <summary>Gets or sets a value indicating whether the next claim is saved again, but that fails as if its answer was lost.</summary>
    public bool LoseNextRenewal { get; set; }

    /// <summary>Gets or sets a value indicating whether no state can be read.</summary>
    public bool FailLoads { get; set; }

    /// <summary>Gets or sets the one actor whose saves fail, if any.</summary>
    public string? FailSavesOf { get; set; }

    public string? this[string path]
    {
        get => _states.TryGetValue(path, out var state) && state.Json is not null ? System.Text.Encoding.UTF8.GetString(state.Json) : null;
        set
        {
            var json = System.Text.Encoding.UTF8.GetBytes(value ?? string.Empty);
            _states[path] = new StoredState(json, (_states.TryGetValue(path, out var old) ? old.Revision : 0) + 1);

            // As the run that saved it would have.
            if (value?.Contains("\"unsent\"", StringComparison.Ordinal) is true || value?.Contains("\"setAside\"", StringComparison.Ordinal) is true)
            {
                _marks[path] = Interlocked.Increment(ref _lastMark);
            }
        }
    }

    public ValueTask<StoredState?> LoadAsync(ActorPath actor) => FailLoads ? throw new IOException("The store is down.") : ValueTask.FromResult(_states.GetValueOrDefault(actor.ToString()));

    public IAsyncEnumerable<string> ListMarkedAsync(string kind, CancellationToken cancellationToken) => _marks.Keys
        .Where(path => path.StartsWith($"/{kind}/", StringComparison.Ordinal))
        .Select(path => path[(kind.Length + 2)..])
        .ToAsyncEnumerable();

    public async ValueTask<ulong?> SaveAsync(ActorPath actor, byte[] json, ulong revision)
    {
        var path = actor.ToString();
        var isFailing = path == FailSavesOf;
        Waiting++;
        await BeforeSave;
        Waiting--;
        if (isFailing)
        {
            throw new TimeoutException("The store is down.");
        }

        if ((_states.TryGetValue(path, out var old) ? old.Revision : 0) != revision)
        {
            return null;
        }

        Saves++;
        _states[path] = new StoredState(json, revision + 1);
        if (LoseNextAnswer)
        {
            LoseNextAnswer = false;
            throw new TimeoutException("The save's answer was lost.");
        }

        return revision + 1;
    }

    public ValueTask<ulong?> DeleteAsync(ActorPath actor, ulong revision) => ValueTask.FromResult<ulong?>(
        _states.TryGetValue(actor.ToString(), out var old) && old.Revision == revision && _states.TryUpdate(actor.ToString(), new StoredState(null, revision + 1), old)
            ? revision + 1
            : null);

    public ValueTask<ulong> ClaimAsync(NodeClaim claim)
    {
        lock (_gate)
        {
            _claims[claim.Node] = claim with { Revision = ++_lastMark };
            return ValueTask.FromResult(_lastMark);
        }
    }

    public ValueTask<ulong?> RenewAsync(NodeClaim claim)
    {
        ThrowIfDown();
        lock (_gate)
        {
            if (_claims.GetValueOrDefault(claim.Node)?.Revision != claim.Revision)
            {
                return ValueTask.FromResult<ulong?>(null);
            }

            _claims[claim.Node] = claim with { Revision = ++_lastMark };
            if (LoseNextRenewal)
            {
                LoseNextRenewal = false;
                throw new TimeoutException("The renewal's answer was lost.");
            }

            return ValueTask.FromResult<ulong?>(_lastMark);
        }
    }

    public ValueTask<bool> ReleaseAsync(NodeClaim claim)
    {
        lock (_gate)
        {
            return ValueTask.FromResult(_claims.GetValueOrDefault(claim.Node)?.Revision == claim.Revision && _claims.Remove(claim.Node));
        }
    }

    public ValueTask<IReadOnlyList<NodeClaim>> ListAsync(CancellationToken cancellationToken)
    {
        ThrowIfDown();
        lock (_gate)
        {
            return ValueTask.FromResult<IReadOnlyList<NodeClaim>>([.. _claims.Values]);
        }
    }

    public ValueTask<ulong> MarkAsync(ActorPath actor) => ValueTask.FromResult(_marks[actor.ToString()] = Interlocked.Increment(ref _lastMark));

    public ValueTask UnmarkAsync(ActorPath actor, ulong mark)
    {
        _marks.TryRemove(KeyValuePair.Create(actor.ToString(), mark));
        return ValueTask.CompletedTask;
    }

    private void ThrowIfDown()
    {
        if (AreClaimsDown)
        {
            throw new TimeoutException("The store is down.");
        }
    }
}
