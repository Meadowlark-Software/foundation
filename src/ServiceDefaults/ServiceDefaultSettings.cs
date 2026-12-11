using Meadowlark.Foundation.ServiceDefaults.Health;

namespace Meadowlark.Foundation.ServiceDefaults;

/// <summary>
/// What <c>AddServiceDefaults</c> adds beyond its baseline, read from configuration where a setting has a section, and
/// changed in code with its configure.
/// </summary>
public sealed record ServiceDefaultSettings
{
    /// <summary>The health server, read from the <c>Health</c> section.</summary>
    public HealthEndpointSettings Health { get; init; } = new();

    /// <summary>
    /// More meters to export, by name or with a trailing <c>*</c>, such as a service's own; the Foundation packages',
    /// ASP.NET Core's, HttpClient's, the runtime's and Npgsql's are always exported.
    /// </summary>
    public IReadOnlyList<string> Meters { get; init; } = [];

    /// <summary>
    /// More activity sources to trace, by name or with a trailing <c>*</c>, such as one a job starts its spans on; the
    /// one named after the application, Npgsql's, and ASP.NET Core's and HttpClient's requests are always traced.
    /// </summary>
    public IReadOnlyList<string> ActivitySources { get; init; } = [];
}
