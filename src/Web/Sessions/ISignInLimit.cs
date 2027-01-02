using Microsoft.AspNetCore.Http;

namespace Meadowlark.Foundation.Web.Sessions;

/// <summary>
/// Defines a limit for sign-in requests that no endpoint answers, such as those that an authentication handler answers
/// before the pipeline's rate limits run. <c>AddWebDefaults</c> registers it.
/// </summary>
/// <remarks>An endpoint requires <see cref="RateLimits.SignIn"/> instead, which counts separately.</remarks>
public interface ISignInLimit
{
    /// <summary>
    /// Counts the request against <see cref="RateLimitSettings.SignInPermitsPerMinute"/> for its address, and answers it 429
    /// if the address is over the limit.
    /// </summary>
    /// <param name="context">The request to count.</param>
    /// <param name="answer">
    /// A function that returns <see langword="true"/> if it answered a request over the limit itself, such as with a
    /// redirect, or <see langword="false"/> for the 429. The default is <see langword="null"/>, which always gives the 429.
    /// </param>
    /// <returns>
    /// A task whose result is <see langword="true"/> if the request may continue; otherwise, <see langword="false"/>, and the
    /// response is complete.
    /// </returns>
    Task<bool> AdmitAsync(HttpContext context, Func<HttpContext, bool>? answer = null);
}
