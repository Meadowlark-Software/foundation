namespace Meadowlark.Foundation.AppHost.Azure;

/// <summary>How much the Log Analytics workspace of an Azure Container Apps environment keeps and takes in.</summary>
public sealed record LogAnalyticsLimits
{
    /// <summary>
    /// Days the workspace keeps logs, from 30 to 730; 30 unless set, the fewest Log Analytics' pay-as-you-go tier keeps.
    /// </summary>
    public int RetentionInDays { get; init; } = LogAnalyticsBuilderExtensions.MinRetentionInDays;

    /// <summary>
    /// The most GB of logs taken in a day, in UTC, after which the rest of the day's logs are dropped; more than 0, or
    /// null, as unless set, for no cap.
    /// </summary>
    public double? DailyCapInGb { get; init; }
}
