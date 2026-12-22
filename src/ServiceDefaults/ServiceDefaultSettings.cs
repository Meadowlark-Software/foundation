using Meadowlark.Foundation.ServiceDefaults.Health;

namespace Meadowlark.Foundation.ServiceDefaults;

/// <summary>Represents the settings of <c>AddServiceDefaults</c>: the health server, and additional meters and activity sources.</summary>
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
}
