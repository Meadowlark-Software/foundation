namespace Meadowlark.Foundation.Jobs;

/// <summary>Defines work that a host runs once before it stops, such as applying migrations.</summary>
/// <remarks>
/// The job is resolved from its own scope. If it throws, the host's <c>Run</c> rethrows, so the process exits with a
/// nonzero code.
/// </remarks>
public interface IRunOnceJob
{
    /// <summary>Runs the job.</summary>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    Task RunAsync(CancellationToken cancellationToken);
}
