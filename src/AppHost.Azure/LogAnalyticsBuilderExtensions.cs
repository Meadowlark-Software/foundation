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
        // Checked in either mode, so a mistake shows on the first run, not on the first deploy.
        ArgumentOutOfRangeException.ThrowIfLessThan(retentionInDays, MinRetentionInDays);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(retentionInDays, MaxRetentionInDays);
        if (!(dailyCapInGb > 0))
        {
            throw new ArgumentOutOfRangeException(nameof(dailyCapInGb), dailyCapInGb, "The daily cap is in GB; expected more than 0.");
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
                workspace.WorkspaceCapping = new OperationalInsightsWorkspaceCapping { DailyQuotaInGB = dailyCapInGb };
            }
        });
    }
}
