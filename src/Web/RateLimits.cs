namespace Meadowlark.Foundation.Web;

// Static because it holds only constants.

/// <summary>Provides the names of the rate limit policies that <c>AddWebDefaults</c> registers.</summary>
public static class RateLimits
{
    /// <summary>
    /// The policy for endpoints that sign people in or check a code or password, allowing
    /// <c>RateLimits:SignInPermitsPerMinute</c> requests per minute from each address. The default is 10.
    /// </summary>
    /// <remarks>Require it with <c>.RequireRateLimiting(RateLimits.SignIn)</c>.</remarks>
    public const string SignIn = "sign-in";

    /// <summary>
    /// The policy for endpoints that cost much more than a read, such as a search across many rows or a call to another
    /// service, allowing <c>RateLimits:CostlyPermitsPerMinute</c> requests per minute from each person or address. The
    /// default is 30.
    /// </summary>
    /// <remarks>Require it with <c>.RequireRateLimiting(RateLimits.Costly)</c>.</remarks>
    public const string Costly = "costly";
}
