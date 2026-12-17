using Meadowlark.Foundation.Hosting;

namespace Meadowlark.Foundation.ServiceDefaults.Health;

/// <summary>Represents the health server settings, read from the <c>Health</c> section.</summary>
public sealed record HealthEndpointSettings : ICheckedSettings
{
    /// <summary>The name of the configuration section the settings are bound from.</summary>
    public const string SectionName = "Health";

    private const int MaxPort = 65535;

    /// <summary>
    /// Gets the port the health server listens on, such as <c>Health__Port=8081</c>, or 0 for any free port. The default is
    /// <see langword="null"/>, which starts no health server.
    /// </summary>
    /// <remarks>Never expose the port to the ingress.</remarks>
    public int? Port { get; init; }

    /// <inheritdoc/>
    public void Check(SettingsCheck check) =>
        check.Require(Port is null or (>= 0 and <= MaxPort), nameof(Port), $"a port from 0 to {MaxPort}, or none for no health server; it is {Port}");
}
