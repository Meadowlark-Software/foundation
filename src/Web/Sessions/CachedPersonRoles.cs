using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.Web.Sessions;

/// <summary>Keeps the roles <typeparamref name="TRoles"/> answers, as <see cref="PersonRolesCaching"/> describes.</summary>
/// <remarks>
/// Each call to the source runs in a scope of its own, because requests share it and it may outlive the request that
/// started it.
/// </remarks>
internal sealed class CachedPersonRoles<TRoles> : IPersonRoles
    where TRoles : IPersonRoles
{
    /// <summary>
    /// Once this many people are kept, those whose roles are neither fresh nor recent, and whose call to the source has
    /// ended, are forgotten.
    /// </summary>
    internal const int PruneThreshold = 256;

    private readonly IServiceScopeFactory _scopes;
    private readonly TimeProvider _time;
    private readonly PersonRolesCaching _caching;
    private readonly ILogger<CachedPersonRoles<TRoles>> _logger;
    private readonly Lock _gate = new();
    private readonly Dictionary<string, Entry> _people = new(StringComparer.Ordinal);

    public CachedPersonRoles(IServiceScopeFactory scopes, TimeProvider time, PersonRolesCaching caching, ILogger<CachedPersonRoles<TRoles>> logger)
    {
        _scopes = scopes;
        _time = time;
        _caching = caching;
        _logger = logger;
    }

    internal int Kept
    {
        get
        {
            lock (_gate)
            {
                return _people.Count;
            }
        }
    }

    public async ValueTask<IReadOnlyCollection<string>> RolesOfAsync(string person, CancellationToken cancellationToken)
    {
        Task<IReadOnlyCollection<string>?> lookup;
        IReadOnlyCollection<string>? recent;
        lock (_gate)
        {
            var now = _time.GetUtcNow();
            if (!_people.TryGetValue(person, out var entry))
            {
                Prune(now);
                entry = new Entry();
                _people[person] = entry;
            }

            // A call still under way is waited on rather than replaced, so a source slower than FreshFor still gets its
            // answer kept.
            if (entry.FreshUntil <= now && entry.Lookup.IsCompleted)
            {
                entry.FreshUntil = now + _caching.FreshFor;
                entry.Lookup = RefreshAsync(person, entry);
            }

            lookup = entry.Lookup;
            recent = entry.Known is { } known && now - entry.KnownAt <= _caching.LastKnownLimit ? known : null;
        }

        if (recent is null)
        {
            return await lookup.WaitAsync(cancellationToken).ConfigureAwait(false) ?? throw Unavailable();
        }

        try
        {
            return await lookup.WaitAsync(_caching.RefreshWait, _time, cancellationToken).ConfigureAwait(false) ?? recent;
        }
        catch (TimeoutException)
        {
            return recent;
        }
    }

    private PersonRolesUnavailableException Unavailable() =>
        new("The source of people's roles did not answer, and no recent roles are known.") { RetryAfter = _caching.RetryAfter };

    /// <summary>
    /// Asks the source and keeps a successful answer; a failure leaves the roles known as they were, and an exception
    /// other than a failure goes on to the requests waiting.
    /// </summary>
    /// <returns>A task whose result is the roles, or <see langword="null"/> if the source failed or did not answer in time.</returns>
    private async Task<IReadOnlyCollection<string>?> RefreshAsync(string person, Entry entry)
    {
        // The caller holds the lock and has yet to keep this task; the end of this method waits for the lock, so the entry
        // is updated before the task completes and before anyone can see it completed.
        await Task.Yield();
        IReadOnlyCollection<string>? roles = null;
        try
        {
            roles = await AskAsync(person).ConfigureAwait(false);
            return roles;
        }
        finally
        {
            lock (_gate)
            {
                if (roles is null)
                {
                    // Not kept, failed or thrown, so the next request asks again.
                    entry.FreshUntil = DateTimeOffset.MinValue;
                }
                else
                {
                    // Fresh from when it came, so a slow answer is still used for FreshFor.
                    entry.Known = roles;
                    entry.KnownAt = _time.GetUtcNow();
                    entry.FreshUntil = entry.KnownAt + _caching.FreshFor;
                }
            }
        }
    }

    private async Task<IReadOnlyCollection<string>?> AskAsync(string person)
    {
        using var timeout = new CancellationTokenSource(_caching.SourceTimeout, _time);
        try
        {
            var scope = _scopes.CreateAsyncScope();
            await using (scope.ConfigureAwait(false))
            {
                var source = scope.ServiceProvider.GetRequiredService<TRoles>();

                // WaitAsync, so a source that ignores the token still counts as failed once the time is up.
                var roles = await source.RolesOfAsync(person, timeout.Token).AsTask().WaitAsync(timeout.Token).ConfigureAwait(false);
                return [.. roles];
            }
        }
        catch (PersonRolesUnavailableException exception)
        {
            WebLog.PersonRolesUnanswered(_logger, exception);
            return null;
        }
        catch (OperationCanceledException exception) when (timeout.IsCancellationRequested)
        {
            WebLog.PersonRolesUnanswered(_logger, exception);
            return null;
        }
    }

    private void Prune(DateTimeOffset now)
    {
        if (_people.Count <= PruneThreshold)
        {
            return;
        }

        foreach (var stale in _people
                     .Where(pair => pair.Value.FreshUntil <= now
                                    && pair.Value.Lookup.IsCompleted
                                    && (pair.Value.Known is null || now - pair.Value.KnownAt > _caching.LastKnownLimit))
                     .Select(pair => pair.Key)
                     .ToList())
        {
            _people.Remove(stale);
        }
    }

    /// <summary>Represents what is kept for one person; every member is read and written under the lock.</summary>
    private sealed class Entry
    {
        public DateTimeOffset FreshUntil { get; set; } = DateTimeOffset.MinValue;

        /// <summary>Gets or sets the call to the source now under way, or the last one made.</summary>
        public Task<IReadOnlyCollection<string>?> Lookup { get; set; } = Task.FromResult<IReadOnlyCollection<string>?>(null);

        public IReadOnlyCollection<string>? Known { get; set; }

        public DateTimeOffset KnownAt { get; set; }
    }
}
