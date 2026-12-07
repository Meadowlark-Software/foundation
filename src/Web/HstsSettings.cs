using Microsoft.AspNetCore.HttpsPolicy;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// How browsers are told to reach the site only over HTTPS, bound from the <c>Hsts</c> section: for a year, renewed by
/// each visit.
/// </summary>
public sealed record HstsSettings
{
    internal const string SectionName = "Hsts";

    internal static readonly TimeSpan MaxAge = TimeSpan.FromDays(365);

    /// <summary>
    /// Whether every subdomain of the site's host is held to HTTPS too. Off unless set, because it binds names the site
    /// may not control, such as a shared platform domain.
    /// </summary>
    public bool IncludeSubDomains { get; init; }

    internal void ApplyTo(HstsOptions options)
    {
        options.MaxAge = MaxAge;
        options.IncludeSubDomains = IncludeSubDomains;
    }
}
