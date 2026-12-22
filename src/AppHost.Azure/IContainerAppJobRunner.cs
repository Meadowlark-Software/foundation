namespace Meadowlark.Foundation.AppHost.Azure;

/// <summary>Defines a method that runs a deployed Container Apps job once and waits for it to finish.</summary>
internal interface IContainerAppJobRunner
{
    /// <summary>Starts one execution of the job and waits for it to succeed.</summary>
    /// <param name="jobId">
    /// The job's Azure resource ID, such as <c>/subscriptions/…/resourceGroups/…/providers/Microsoft.App/jobs/orders-migrations</c>.
    /// </param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests. Canceling stops the wait, not the execution.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <exception cref="InvalidOperationException">Azure refused to start the job, or the execution did not succeed or did not finish in time.</exception>
    Task RunAsync(string jobId, CancellationToken cancellationToken);
}
