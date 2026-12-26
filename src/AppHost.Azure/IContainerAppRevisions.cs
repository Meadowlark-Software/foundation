namespace Meadowlark.Foundation.AppHost.Azure;

/// <summary>Defines a method that waits for deployed container apps to run their newest revisions.</summary>
internal interface IContainerAppRevisions
{
    /// <summary>Waits until every app's newest revision is ready to serve.</summary>
    /// <param name="appIds">
    /// The apps' Azure resource IDs, such as <c>/subscriptions/…/resourceGroups/…/providers/Microsoft.App/containerApps/orders-api</c>.
    /// </param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <exception cref="InvalidOperationException">A revision failed to start or was not ready in time, or Azure refused to describe one.</exception>
    Task WaitUntilReadyAsync(IReadOnlyList<string> appIds, CancellationToken cancellationToken);
}
