using Microsoft.AspNetCore.HttpsPolicy;

namespace Meadowlark.Foundation.Web;

/// <summary>How browsers are told to reach the site only over HTTPS: for a year, renewed by each visit.</summary>
internal sealed record HstsSettings
{
    public const string SectionName = "Hsts";

    public static readonly TimeSpan MaxAge = TimeSpan.FromDays(365);

    /// <summary>
    /// Whether every subdomain of the site's host is held to HTTPS too. Off unless set, because it binds names the site
    /// may not control, such as a shared platform domain.
    /// </summary>
    public bool IncludeSubDomains { get; init; }

    public void ApplyTo(HstsOptions options)
    {
        options.MaxAge = MaxAge;
        options.IncludeSubDomains = IncludeSubDomains;
    }
}
