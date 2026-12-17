namespace Meadowlark.Foundation.Jobs;

/// <summary>Represents this process's hold on a scheduled job, which it releases when disposed.</summary>
public interface IJobLease : IAsyncDisposable
{
    /// <summary>Determines whether this process still holds the job.</summary>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task whose result is <see langword="true"/> if the job is still held; otherwise, <see langword="false"/>.</returns>
    /// <remarks>The job host calls this method before each pass.</remarks>
    Task<bool> IsHeldAsync(CancellationToken cancellationToken);
}
