using Microsoft.AspNetCore.HttpsPolicy;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// Represents the HTTP Strict Transport Security settings, bound from the <c>Hsts</c> configuration section.
/// </summary>
/// <remarks>Browsers are told to use only HTTPS for a year, renewed by each visit.</remarks>
public sealed record HstsSettings
{
    internal const string SectionName = "Hsts";

    internal static readonly TimeSpan MaxAge = TimeSpan.FromDays(365);

    /// <summary>
    /// Gets a value indicating whether subdomains of the site's host are also restricted to HTTPS. The default is
    /// <see langword="false"/>.
    /// </summary>
    /// <remarks>Set it only on a domain you control, not a shared platform domain.</remarks>
    public bool IncludeSubDomains { get; init; }

    internal void ApplyTo(HstsOptions options)
    {
        options.MaxAge = MaxAge;
        options.IncludeSubDomains = IncludeSubDomains;
    }
}
