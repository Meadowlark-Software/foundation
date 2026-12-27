namespace Meadowlark.Foundation.AppHost.Azure;

/// <summary>Represents the traffic at which a container app is stopped, and who is told.</summary>
public sealed record FloodShutOffOptions
{
    /// <summary>
    /// Gets the GB, of 1,000,000,000 bytes, that the app may send in six hours, greater than 0 and at most 1,000,000. Above
    /// it, the app is stopped.
    /// </summary>
    public required double MaxSentInGb { get; init; }

    /// <summary>Gets the number of requests, greater than 0, that the app may take in six hours. Above it, the app is stopped.</summary>
    public required int MaxRequests { get; init; }

    /// <summary>
    /// Gets the name of an existing Azure Monitor action group, in the app's resource group, that is told when the app is
    /// stopped and when a warning fires. The default is <see langword="null"/>, which tells no one.
    /// </summary>
    public string? ActionGroupName { get; init; }

    /// <summary>
    /// Gets the GB sent in one hour above which <see cref="ActionGroupName"/> is warned, greater than 0 and less than
    /// <see cref="MaxSentInGb"/>. The default is <see langword="null"/>, which gives no warning.
    /// </summary>
    public double? WarnAtSentInGb { get; init; }

    /// <summary>
    /// Gets the number of requests in one hour above which <see cref="ActionGroupName"/> is warned, greater than 0 and less
    /// than <see cref="MaxRequests"/>. The default is <see langword="null"/>, which gives no warning.
    /// </summary>
    public int? WarnAtRequests { get; init; }
}
