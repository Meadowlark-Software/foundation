using System.Security.Claims;
using Meadowlark.Foundation.Hosting;
using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.Web.Sessions;

/// <summary>
/// Signs people out everywhere for the session cookie's events, through the app's <see cref="IPersonSignOuts"/>.
/// </summary>
/// <remarks>
/// Only the package's own record of sign-outs has to be asked about each session: any other implementation, such as the one
/// that deletes stored sessions, has ended them already.
/// </remarks>
internal sealed class SessionSignOuts
{
    private readonly IPersonSignOuts _signOuts;
    private readonly ILogger<SessionSignOuts> _logger;

    public SessionSignOuts(IPersonSignOuts signOuts, ILogger<SessionSignOuts> logger)
    {
        _signOuts = signOuts;
        _logger = logger;
    }

    /// <summary>
    /// Ends every session of <paramref name="signingOut"/>, logging a failure; does nothing when no one is signed in, such
    /// as for a session refused during validation.
    /// </summary>
    public async Task SignOutAsync(ClaimsPrincipal signingOut, CancellationToken cancellationToken)
    {
        if (signingOut.Identity?.IsAuthenticated is not true || signingOut.PersonKey() is not { Length: > 0 } person)
        {
            return;
        }

        try
        {
            await _signOuts.SignOutEverywhereAsync(person, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            WebLog.SignOutNotRecorded(_logger, exception);
        }
    }

    /// <summary>Determines whether a session of <paramref name="person"/> is refused, as they signed out after it began.</summary>
    public async Task<bool> SignedOutSinceAsync(string person, DateTimeOffset signedInAt, CancellationToken cancellationToken) =>
        _signOuts is DistributedCacheSignOuts recorded
        && await recorded.SignedOutSinceAsync(person, signedInAt, cancellationToken).ConfigureAwait(false);
}
