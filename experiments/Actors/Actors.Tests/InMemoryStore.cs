using System.Collections.Concurrent;

namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>States kept for one test, whose saves it can hold up or break.</summary>
internal sealed class InMemoryStore : IActorStore
{
    private readonly ConcurrentDictionary<string, StoredState> _states = new(StringComparer.Ordinal);

    public int Saves { get; private set; }

    /// <summary>Gets or sets what each save waits for before it is done.</summary>
    public Task BeforeSave { get; set; } = Task.CompletedTask;

    /// <summary>Gets or sets a value indicating whether the next save is done, but fails as if its answer was lost.</summary>
    public bool LoseNextAnswer { get; set; }

    /// <summary>Gets or sets the one actor whose saves fail, if any.</summary>
    public string? FailSavesOf { get; set; }

    public string? this[string path]
    {
        get => _states.TryGetValue(path, out var state) ? System.Text.Encoding.UTF8.GetString(state.Json) : null;
        set => _states[path] = new StoredState(
            System.Text.Encoding.UTF8.GetBytes(value ?? string.Empty), (_states.TryGetValue(path, out var old) ? old.Revision : 0) + 1);
    }

    public ValueTask<StoredState?> LoadAsync(ActorPath actor) => ValueTask.FromResult(_states.GetValueOrDefault(actor.ToString()));

    public IAsyncEnumerable<string> ListKeysAsync(string kind, CancellationToken cancellationToken) => _states.Keys
        .Where(path => path.StartsWith($"/{kind}/", StringComparison.Ordinal))
        .Select(path => path[(kind.Length + 2)..])
        .ToAsyncEnumerable();

    public async ValueTask<ulong?> SaveAsync(ActorPath actor, byte[] json, ulong revision)
    {
        await BeforeSave;
        var path = actor.ToString();
        if (path == FailSavesOf)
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
}
