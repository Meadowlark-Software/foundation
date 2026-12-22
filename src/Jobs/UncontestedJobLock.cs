namespace Meadowlark.Foundation.Jobs;

/// <summary>Represents a lock that grants every job, for a service that runs as one process. It is also the lease, which is never lost.</summary>
internal sealed class UncontestedJobLock : IJobLock, IJobLease
{
    public Task<IJobLease?> TryTakeAsync(string jobName, CancellationToken cancellationToken) => Task.FromResult<IJobLease?>(this);

    public Task<bool> IsHeldAsync(CancellationToken cancellationToken) => Task.FromResult(true);

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
