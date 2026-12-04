namespace Meadowlark.Foundation.ServiceDefaults.Health;

/// <summary>The port the health server listens on, bound from the <c>Health</c> section.</summary>
internal sealed record HealthEndpointSettings
{
    /// <summary>The configuration section this is bound from.</summary>
    public const string SectionName = "Health";

    /// <summary>
    /// The port, such as <c>Health__Port=8081</c>; 0 for any free port. With none set there is no health server, as in
    /// tests and a process started on its own.
    /// </summary>
    public int? Port { get; init; }
}
