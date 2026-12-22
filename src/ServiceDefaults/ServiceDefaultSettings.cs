using Meadowlark.Foundation.ServiceDefaults.Health;

namespace Meadowlark.Foundation.ServiceDefaults;

/// <summary>Represents the settings <c>AddServiceDefaults</c> adds to its baseline telemetry and health checks.</summary>
public sealed record ServiceDefaultSettings
{
    /// <summary>Gets the health server settings, read from the <c>Health</c> section.</summary>
    /// <remarks>Replace them in code, such as to set the port for a host with no configuration of its own.</remarks>
    public HealthEndpointSettings Health { get; init; } = new();

    /// <summary>Gets the names of additional meters to export, each of which can end with a <c>*</c> wildcard.</summary>
    /// <remarks>The Foundation, ASP.NET Core, HttpClient, runtime, and Npgsql meters are always exported.</remarks>
    public IReadOnlyList<string> Meters { get; init; } = [];

    /// <summary>Gets the names of additional activity sources to trace, each of which can end with a <c>*</c> wildcard.</summary>
    /// <remarks>
    /// The source named after the application, the Foundation packages' sources, Npgsql, and ASP.NET Core and HttpClient
    /// requests are always traced.
    /// </remarks>
    public IReadOnlyList<string> ActivitySources { get; init; } = [];
}
