namespace Meadowlark.Foundation.AppHost.Azure;

/// <summary>Runs a deployed Container Apps job once, and waits for it to end.</summary>
internal interface IContainerAppJobRunner
{
    /// <summary>
    /// Starts one execution of the job and returns once it has succeeded.
    /// </summary>
    /// <param name="jobId">The job's Azure resource ID, such as <c>/subscriptions/…/resourceGroups/…/providers/Microsoft.App/jobs/orders-migrations</c>.</param>
    /// <param name="cancellationToken">Stops the wait; the execution goes on in Azure.</param>
    /// <exception cref="InvalidOperationException">Azure refused to start the job, or the execution ended other than succeeded, or did not end in time.</exception>
    Task RunAsync(string jobId, CancellationToken cancellationToken);
}
