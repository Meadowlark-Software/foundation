namespace Meadowlark.Foundation.AppHost.Azure;

/// <summary>Represents the retention and daily cap of an Azure Container Apps environment's Log Analytics workspace.</summary>
public sealed record LogAnalyticsLimits
{
    /// <summary>
    /// Gets the number of days, from 30 to 730, that the workspace keeps logs. The default is 30, the minimum for the
    /// pay-as-you-go tier.
    /// </summary>
    public int RetentionInDays { get; init; } = LogAnalyticsBuilderExtensions.MinRetentionInDays;

    /// <summary>
    /// Gets the maximum GB of logs ingested per UTC day, greater than 0, after which the rest of the day's logs are dropped.
    /// The default is <see langword="null"/>, which sets no cap.
    /// </summary>
    public double? DailyCapInGb { get; init; }
}
