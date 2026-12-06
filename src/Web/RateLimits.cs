namespace Meadowlark.Foundation.Web;

/// <summary>The rate limit policies <c>AddWebDefaults</c> registers, for endpoints to require by name.</summary>
/// <remarks>Static because it holds only constants.</remarks>
public static class RateLimits
{
    /// <summary>
    /// The policy for endpoints that sign people in, or check a code or a password: <c>RateLimits:SignInPermitsPerMinute</c>
    /// requests a minute from each address, ten unless set. Require it with <c>.RequireRateLimiting(RateLimits.SignIn)</c>.
    /// </summary>
    public const string SignIn = "sign-in";

    /// <summary>
    /// The policy for endpoints that cost much more than a read, such as a search across many rows or a call to another
    /// service: <c>RateLimits:CostlyPermitsPerMinute</c> requests a minute from each signed-in person, or address not signed
    /// in, thirty unless set. Require it with <c>.RequireRateLimiting(RateLimits.Costly)</c>.
    /// </summary>
    public const string Costly = "costly";
}
