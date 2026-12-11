using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Azure;
using Aspire.Hosting.Azure.AppContainers;
using Azure.Provisioning.OperationalInsights;

namespace Meadowlark.Foundation.AppHost.Azure;

/// <summary>How much the Log Analytics workspace of an Azure Container Apps environment keeps and takes in.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class LogAnalyticsBuilderExtensions
{
    /// <summary>The fewest days a workspace on Log Analytics' pay-as-you-go tier keeps its logs.</summary>
    internal const int MinRetentionInDays = 30;

    /// <summary>The most days a workspace keeps its logs where they can be queried.</summary>
    internal const int MaxRetentionInDays = 730;

    /// <summary>The daily quota with which a workspace takes in logs without a cap.</summary>
    private const double NoDailyCap = -1;

    /// <summary>
    /// Published, has the environment's Log Analytics workspace keep its logs for <paramref name="retentionInDays"/>
    /// days, and stop taking in logs for the rest of the day, in UTC, once it has taken
    /// <paramref name="dailyCapInGb"/> GB that day. Run here, it changes nothing.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Both figures are the app's, not the package's: the retention is what a privacy policy states, and the cap is a
    /// bound on the bill, past which a chatty fault loses the day's later logs rather than running it up. Log Analytics'
    /// first 5 GB a month are free, so a cap of about 0.15 GB a day keeps an idle app inside them.
    /// </para>
    /// <para>
    /// It changes the workspace Aspire makes for the environment. An environment given a workspace of its own with
    /// <c>WithAzureLogAnalyticsWorkspace</c> has none, so publishing it fails, and the limits are set on that workspace
    /// instead. Called again, the last call's figures apply.
    /// </para>
    /// </remarks>
    /// <param name="environment">The Container Apps environment.</param>
    /// <param name="retentionInDays">Days the workspace keeps logs, from 30 to 730.</param>
    /// <param name="dailyCapInGb">The most GB of logs taken in a day; more than 0.</param>
    /// <returns><paramref name="environment"/>, for chaining.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="retentionInDays"/> is not from 30 to 730, or <paramref name="dailyCapInGb"/> is not more than 0.
    /// </exception>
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
    /// Published, has the environment's Log Analytics workspace keep its logs and cap what it takes in a day as
    /// <paramref name="limits"/> says, such as <c>new LogAnalyticsLimits { RetentionInDays = 90 }</c> to keep them longer
    /// with no cap. Run here, it changes nothing.
    /// </summary>
    /// <remarks>
    /// The figures are the app's, as for <see cref="WithLogAnalyticsLimits(IResourceBuilder{AzureContainerAppEnvironmentResource}, int, double)"/>,
    /// and the workspace is the one Aspire makes for the environment. Called again, the last call's figures apply.
    /// </remarks>
    /// <param name="environment">The Container Apps environment.</param>
    /// <param name="limits">How long the workspace keeps logs, and the most it takes in a day, if any.</param>
    /// <returns><paramref name="environment"/>, for chaining.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <see cref="LogAnalyticsLimits.RetentionInDays"/> is not from 30 to 730, or <see cref="LogAnalyticsLimits.DailyCapInGb"/>
    /// is set and not more than 0.
    /// </exception>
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
