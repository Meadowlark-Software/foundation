namespace Meadowlark.Foundation.Hosting;

/// <summary>This process's hold on a scheduled job, from <see cref="IJobLock.TryTakeAsync"/>; disposing it lets the job go.</summary>
public interface IJobLease : IAsyncDisposable
{
    /// <summary>Whether this process still holds the job, checked before each pass; false when the hold was lost.</summary>
    Task<bool> IsHeldAsync(CancellationToken cancellationToken);
}
