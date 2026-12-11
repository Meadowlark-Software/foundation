using Meadowlark.Foundation.Hosting;

namespace Meadowlark.Foundation.ServiceDefaults.Health;

/// <summary>
/// The port the health server listens on, read from the <c>Health</c> section and changed, if at all, by
/// <c>AddServiceDefaults</c>' configure.
/// </summary>
public sealed record HealthEndpointSettings : ICheckedSettings
{
    /// <summary>The configuration section this is bound from.</summary>
    public const string SectionName = "Health";

    private const int MaxPort = 65535;

    /// <summary>
    /// The port, such as <c>Health__Port=8081</c>; 0 for any free port. With none set there is no health server, as in
    /// tests and a process started on its own.
    /// </summary>
    public int? Port { get; init; }

    /// <inheritdoc/>
    public void Check(SettingsCheck check) =>
        check.Require(Port is null or (>= 0 and <= MaxPort), nameof(Port), $"a port from 0 to {MaxPort}, or none for no health server; it is {Port}");
}
