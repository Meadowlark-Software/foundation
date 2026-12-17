using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Azure.AppContainers;
using Azure.Provisioning.OperationalInsights;

namespace Meadowlark.Foundation.AppHost.Azure;

// Static because extension methods must be.

/// <summary>Provides extension methods that set the retention and daily cap of a Container Apps environment's Log Analytics workspace.</summary>
public static class LogAnalyticsBuilderExtensions
{
    /// <summary>The minimum number of days a workspace on the pay-as-you-go tier keeps its logs.</summary>
    internal const int MinRetentionInDays = 30;

    /// <summary>The maximum number of days a workspace keeps its logs available for queries.</summary>
    internal const int MaxRetentionInDays = 730;

    /// <summary>The daily quota that sets no cap.</summary>
    private const double NoDailyCap = -1;

    /// <summary>
    /// Sets the retention and daily cap of the environment's Log Analytics workspace when the app host publishes. When the
    /// app host runs, does nothing.
    /// </summary>
    /// <param name="environment">The Container Apps environment.</param>
    /// <param name="retentionInDays">The number of days, from 30 to 730, that the workspace keeps logs.</param>
    /// <param name="dailyCapInGb">
    /// The maximum GB of logs ingested per UTC day, greater than 0, after which the rest of the day's logs are dropped.
    /// </param>
    /// <returns>The resource builder, for chaining.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="retentionInDays"/> is not from 30 to 730, or <paramref name="dailyCapInGb"/> is not greater than 0.
    /// </exception>
    /// <remarks>
    /// <para>
    /// Choose the retention your privacy policy states, and a cap that bounds the bill. Log Analytics' first 5 GB a month
    /// are free, so a cap of about 0.15 GB a day keeps an idle app within them.
    /// </para>
    /// <para>
    /// This method changes the workspace Aspire creates for the environment. Publishing fails for an environment given its
    /// own workspace with <c>WithAzureLogAnalyticsWorkspace</c>; set the limits on that workspace instead. If called more
    /// than once, the last call's values apply, so a call with no cap removes an earlier call's.
    /// </para>
    /// </remarks>
    public static IResourceBuilder<AzureContainerAppEnvironmentResource> WithLogAnalyticsLimits(
        this IResourceBuilder<AzureContainerAppEnvironmentResource> environment, int retentionInDays, double dailyCapInGb)
    {
        if (!(dailyCapInGb > 0))
        {
            throw new ArgumentOutOfRangeException(nameof(dailyCapInGb), dailyCapInGb, "The daily cap is in GB; expected more than 0.");
        }

        return environment.WithLogAnalyticsLimits(new LogAnalyticsLimits { RetentionInDays = retentionInDays, DailyCapInGb = dailyCapInGb });
    }

    /// <summary>
    /// Sets the retention and daily cap of the environment's Log Analytics workspace when the app host publishes. When the
    /// app host runs, does nothing.
    /// </summary>
    /// <param name="environment">The Container Apps environment.</param>
    /// <param name="limits">
    /// The retention and optional daily cap, such as <c>new LogAnalyticsLimits { RetentionInDays = 90 }</c> to keep logs
    /// longer with no cap.
    /// </param>
    /// <returns>The resource builder, for chaining.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <see cref="LogAnalyticsLimits.RetentionInDays"/> is not from 30 to 730, or <see cref="LogAnalyticsLimits.DailyCapInGb"/>
    /// is set and not greater than 0.
    /// </exception>
    /// <remarks>
    /// See <see cref="WithLogAnalyticsLimits(IResourceBuilder{AzureContainerAppEnvironmentResource}, int, double)"/>. The
    /// limits are checked whether the app host runs or publishes.
    /// </remarks>
    public static IResourceBuilder<AzureContainerAppEnvironmentResource> WithLogAnalyticsLimits(
        this IResourceBuilder<AzureContainerAppEnvironmentResource> environment, LogAnalyticsLimits limits)
    {
        // Checked in either mode, so a mistake shows on the first run, not on the first deploy.
        var retentionInDays = limits.RetentionInDays;
        var dailyCapInGb = limits.DailyCapInGb;
        if (retentionInDays is < MinRetentionInDays or > MaxRetentionInDays)
        {
            throw new ArgumentOutOfRangeException(
                nameof(limits),
                retentionInDays,
                $"LogAnalyticsLimits.RetentionInDays is in days; expected from {MinRetentionInDays} to {MaxRetentionInDays}.");
        }

        if (dailyCapInGb is { } cap && !(cap > 0))
        {
            throw new ArgumentOutOfRangeException(nameof(limits), cap, "LogAnalyticsLimits.DailyCapInGb is in GB; expected more than 0, or none for no cap.");
        }

        return environment.ConfigureInfrastructure(infrastructure =>
        {
            var workspaces = infrastructure.GetProvisionableResources()
                .OfType<OperationalInsightsWorkspace>()
                .Where(workspace => !workspace.IsExistingResource)
                .ToList();
            if (workspaces.Count == 0)
            {
                throw new InvalidOperationException(
                    $"The environment '{environment.Resource.Name}' makes no Log Analytics workspace of its own, as it was given one; "
                    + "expected the limits to be set on that workspace instead.");
            }

            foreach (var workspace in workspaces)
            {
                workspace.RetentionInDays = retentionInDays;
                // Set either way, so a later call with no cap takes away an earlier call's: -1 is Log Analytics' "no cap".
                workspace.WorkspaceCapping = new OperationalInsightsWorkspaceCapping { DailyQuotaInGB = dailyCapInGb ?? NoDailyCap };
            }
        });
    }
}
