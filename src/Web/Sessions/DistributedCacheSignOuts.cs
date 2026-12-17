using System.Globalization;
using System.Security.Claims;
using System.Text;
using Meadowlark.Foundation.Hosting;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.Web.Sessions;

/// <summary>
/// Stores when each person last signed out in the app's <see cref="IDistributedCache"/>, so every instance sharing the
/// cache refuses sessions signed in before then.
/// </summary>
/// <remarks>
/// <para>
/// When the cache is unreachable, a session is checked by its age alone, and signing out still clears the browser's
/// cookie; both are logged. Each call times out after <see cref="CallTimeout"/>, and after a failed read, reads are
/// skipped for <see cref="SkipAfterFailure"/>, so an outage delays at most one request. The wait is abandoned rather than
/// the call cancelled, since some clients, such as StackExchange.Redis, ignore cancellation.
/// </para>
/// <para>
/// Records expire after <see cref="SignInSettings.MaxAge"/>, since no session lasts longer.
/// </para>
/// </remarks>
internal sealed class DistributedCacheSignOuts : IPersonSignOuts
{
    /// <summary>The time after which a call to the cache counts as failed.</summary>
    internal static readonly TimeSpan CallTimeout = TimeSpan.FromSeconds(1);

    /// <summary>The time for which reads are skipped after one fails.</summary>
    internal static readonly TimeSpan SkipAfterFailure = TimeSpan.FromSeconds(10);

    private const string KeyPrefix = "Meadowlark.Foundation.Web:signed-out:";
    private const string TimeFormat = "O";

    private readonly IDistributedCache _cache;
    private readonly SignInSettings _sessions;
    private readonly TimeProvider _time;
    private readonly ILogger<DistributedCacheSignOuts> _logger;

    /// <summary>The time, in UTC ticks, until which reads skip the cache; 0 while it is reachable.</summary>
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
    /// Records that <paramref name="signingOut"/> signed out of every session; does nothing when no one is signed in, such
    /// as for a session refused during validation.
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
    /// Determines whether <paramref name="person"/> signed out strictly after <paramref name="signedInAt"/>; returns
    /// <see langword="false"/> when the cache cannot be read, and <see langword="true"/> for an unreadable record.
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
