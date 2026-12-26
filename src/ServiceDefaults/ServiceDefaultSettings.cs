using Meadowlark.Foundation.ServiceDefaults.Health;

namespace Meadowlark.Foundation.ServiceDefaults;

/// <summary>Represents the settings of <c>AddServiceDefaults</c>: the health server, additional meters and activity sources, and paths to hide.</summary>
public sealed record ServiceDefaultSettings
{
    /// <summary>Gets the health server settings, read from the <c>Health</c> section.</summary>
    /// <remarks>You can replace them in code, such as to set the port of a host that has no configuration.</remarks>
    public HealthEndpointSettings Health { get; init; } = new();

    /// <summary>Gets the names of additional meters to export, each of which can end with a <c>*</c> wildcard. The default is empty.</summary>
    /// <remarks>The Foundation, ASP.NET Core, HttpClient, runtime, and Npgsql meters are always exported.</remarks>
    public IReadOnlyList<string> Meters { get; init; } = [];

    /// <summary>Gets the names of additional activity sources to trace, each of which can end with a <c>*</c> wildcard. The default is empty.</summary>
    /// <remarks>
    /// The source named after the application, the Foundation packages' sources, Npgsql, and ASP.NET Core and HttpClient
    /// requests are always traced.
    /// </remarks>
    public IReadOnlyList<string> ActivitySources { get; init; } = [];

    /// <summary>
    /// Gets the paths that are followed by a secret, such as <c>/api/calendar</c> for a private feed at
    /// <c>/api/calendar/{token}</c>. The default is empty.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Exported logs and traces show <c>[secret]</c> in place of the rest of such a path, in messages, values, scopes, and
    /// span tags. Case is ignored.
    /// </para>
    /// <para>
    /// The text of an exception is exported as it is, so do not put the path in one. Other log providers, such as the
    /// console, are not changed: ASP.NET Core logs each request's address at the <c>Information</c> level, so keep the
    /// <c>Microsoft.AspNetCore</c> category at <c>Warning</c> where their output is kept.
    /// </para>
    /// </remarks>
    public IReadOnlyList<string> SecretPaths { get; init; } = [];
}
