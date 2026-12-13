using System.Globalization;
using System.Security.Claims;
using System.Text;
using Meadowlark.Foundation.Hosting;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.Web.Sessions;

/// <summary>
/// When each person last signed out, kept in the app's <see cref="IDistributedCache"/> for as long as a session can last,
/// so every instance sharing the cache refuses a session signed in before it.
/// </summary>
/// <remarks>
/// A cache out of reach is no reason to sign everyone out, nor to keep someone signed in in the browser they are leaving:
/// a session then stands by its age alone, and signing out still clears the browser's cookie; both are logged. Every
/// request with a session reads the cache, so a cache that hangs must not hang them: each call is given up after
/// <see cref="CallTimeout"/>, and once a read fails, reads are skipped for <see cref="SkipAfterFailure"/>, so an outage
/// costs a request at most one timeout and the rest nothing. A cache's client may not stop when its token is cancelled, as
/// StackExchange.Redis does not, so the wait is given up rather than the call cancelled. A session lasts no longer than
/// <see cref="SignInSettings.MaxAge"/>, so a sign-out older than that has nothing left to refuse.
/// </remarks>
internal sealed class DistributedCacheSignOuts : IPersonSignOuts
{
    /// <summary>How long a call to the cache may take before it counts as out of reach; a reachable cache answers in milliseconds.</summary>
    internal static readonly TimeSpan CallTimeout = TimeSpan.FromSeconds(1);

    /// <summary>How long reads are skipped after one fails, before the next request tries the cache again.</summary>
    internal static readonly TimeSpan SkipAfterFailure = TimeSpan.FromSeconds(10);

    private const string KeyPrefix = "Meadowlark.Foundation.Web:signed-out:";
    private const string TimeFormat = "O";

    private readonly IDistributedCache _cache;
    private readonly SignInSettings _sessions;
    private readonly TimeProvider _time;
    private readonly ILogger<DistributedCacheSignOuts> _logger;

    /// <summary>Until when, in UTC ticks, reads skip the cache; 0 while it answers.</summary>
    private long _skipReadsUntil;

    public DistributedCacheSignOuts(IDistributedCache cache, SignInSettings sessions, TimeProvider time, ILogger<DistributedCacheSignOuts> logger)
    {
        _cache = cache;
        _sessions = sessions;
        _time = time;
        _logger = logger;
    }

    public Task SignOutEverywhereAsync(string person, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(person);
        return RecordAsync(person, cancellationToken);
    }

    /// <summary>
    /// Records that <paramref name="signingOut"/>, the request's signed-in person, ended every session of theirs; nothing
    /// for a request with no one signed in, such as a session refused on its way in.
    /// </summary>
    internal async Task RecordSigningOutAsync(ClaimsPrincipal signingOut, CancellationToken cancellationToken)
    {
        if (signingOut.Identity?.IsAuthenticated is not true || signingOut.PersonKey() is not { } person)
        {
            return;
        }

        try
        {
            await RecordAsync(person, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            WebLog.SignOutNotRecorded(_logger, exception);
        }
    }

    /// <summary>
    /// Whether <paramref name="person"/> signed out after a session of theirs signed in at <paramref name="signedInAt"/>,
    /// not at the same moment; false when the cache cannot be read, and true for a record that is not a time, which only
    /// this class writes.
    /// </summary>
    internal async Task<bool> SignedOutSinceAsync(string person, DateTimeOffset signedInAt, CancellationToken cancellationToken)
    {
        if (_time.GetUtcNow().UtcTicks < Volatile.Read(ref _skipReadsUntil))
        {
            return false;
        }

        byte[]? value;
        try
        {
            value = await _cache.GetAsync(Key(person), cancellationToken).WaitAsync(CallTimeout, _time, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // A cache's own timeout may surface as a cancellation the request did not ask for; it is an outage all the same.
            Volatile.Write(ref _skipReadsUntil, (_time.GetUtcNow() + SkipAfterFailure).UtcTicks);
            WebLog.SignOutsUnread(_logger, SkipAfterFailure.TotalSeconds, exception);
            return false;
        }

        Volatile.Write(ref _skipReadsUntil, 0);
        if (value is null)
        {
            return false;
        }

        var text = Encoding.UTF8.GetString(value);
        if (!DateTimeOffset.TryParseExact(text, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var signedOutAt))
        {
            WebLog.SignOutUnreadable(_logger, text);
            return true;
        }

        // Strictly before: a sign-in that replaces a session in the same request, as the development sign-in's does, may
        // be stamped with the very time its sign-out was.
        return signedInAt < signedOutAt;
    }

    private static string Key(string person) => KeyPrefix + person;

    private Task RecordAsync(string person, CancellationToken cancellationToken) =>
        _cache.SetAsync(
                Key(person),
                Encoding.UTF8.GetBytes(_time.GetUtcNow().ToString(TimeFormat, CultureInfo.InvariantCulture)),
                new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = _sessions.MaxAge },
                cancellationToken)
            .WaitAsync(CallTimeout, _time, cancellationToken);
}
