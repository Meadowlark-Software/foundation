namespace Meadowlark.Foundation.Hosting;

/// <summary>Grants every job to this process, for a service that runs as one process; it is its own lease, never lost.</summary>
internal sealed class UncontestedJobLock : IJobLock, IJobLease
{
    public Task<IJobLease?> TryTakeAsync(string jobName, CancellationToken cancellationToken) => Task.FromResult<IJobLease?>(this);

    public Task<bool> IsHeldAsync(CancellationToken cancellationToken) => Task.FromResult(true);

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
