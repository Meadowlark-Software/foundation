using System.Globalization;
using System.Security.Claims;
using System.Text;
using Meadowlark.Foundation.Hosting;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// When each person last signed out, kept in the app's <see cref="IDistributedCache"/> for as long as a session can last,
/// so every instance sharing the cache refuses a session signed in before it.
/// </summary>
/// <remarks>
/// A cache out of reach is no reason to sign everyone out, nor to keep someone signed in in the browser they are leaving:
/// a session then stands by its age alone, and signing out still clears the browser's cookie; both are logged. A session
/// lasts no longer than <see cref="SignInSettings.MaxAge"/>, so a sign-out older than that has nothing left to refuse.
/// </remarks>
internal sealed class DistributedCacheSignOuts : IPersonSignOuts
{
    private const string KeyPrefix = "Meadowlark.Foundation.Web:signed-out:";
    private const string TimeFormat = "O";

    private readonly IDistributedCache _cache;
    private readonly SignInSettings _sessions;
    private readonly TimeProvider _time;
    private readonly ILogger<DistributedCacheSignOuts> _logger;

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
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            WebLog.SignOutNotRecorded(_logger, exception);
        }
    }

    /// <summary>
    /// Whether <paramref name="person"/> signed out after a session of theirs signed in at <paramref name="signedInAt"/>,
    /// not at the same moment;
    /// false when the cache cannot be read, and true for a record that is not a time, which only this class writes.
    /// </summary>
    internal async Task<bool> SignedOutSinceAsync(string person, DateTimeOffset signedInAt, CancellationToken cancellationToken)
    {
        byte[]? value;
        try
        {
            value = await _cache.GetAsync(Key(person), cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            WebLog.SignOutsUnread(_logger, exception);
            return false;
        }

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
            cancellationToken);
}
