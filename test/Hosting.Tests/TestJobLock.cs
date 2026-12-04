namespace Meadowlark.Foundation.Hosting.Tests;

/// <summary>
/// A lock shared by the hosts of a test, standing in for the processes of a service: one holder per job, which a test
/// can take away, and attempts a test can wait for.
/// </summary>
internal sealed class TestJobLock : IJobLock
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, Lease?> _holders = new(StringComparer.Ordinal);
    private readonly List<(int Count, TaskCompletionSource Done)> _waiting = [];

    public bool Failing { get; set; }

    public int Attempts { get; private set; }

    public int Released { get; private set; }

    public Task<IJobLease?> TryTakeAsync(string jobName, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            Attempts++;
            foreach (var waiting in _waiting.Where(w => Attempts >= w.Count))
            {
                waiting.Done.TrySetResult();
            }

            if (Failing)
            {
                return Task.FromException<IJobLease?>(new InvalidOperationException("database down"));
            }

            if (_holders.ContainsKey(jobName))
            {
                return Task.FromResult<IJobLease?>(null);
            }

            var lease = new Lease(this, jobName);
            _holders[jobName] = lease;
            return Task.FromResult<IJobLease?>(lease);
        }
    }

    /// <summary>Takes the job from whoever holds it and gives it to a process outside the test, as a lost connection would.</summary>
    public void TakeAway(string jobName)
    {
        lock (_gate)
        {
            if (_holders.GetValueOrDefault(jobName) is { } lease)
            {
                lease.Lost = true;
            }

            _holders[jobName] = null;
        }
    }

    public Task Attempted(int count)
    {
        lock (_gate)
        {
            var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            if (Attempts >= count)
            {
                done.SetResult();
            }
            else
            {
                _waiting.Add((count, done));
            }

            return done.Task;
        }
    }

    private void Release(Lease lease)
    {
        lock (_gate)
        {
            Released++;
            if (_holders.GetValueOrDefault(lease.JobName) == lease)
            {
                _holders.Remove(lease.JobName);
            }
        }
    }

    private sealed class Lease : IJobLease
    {
        private readonly TestJobLock _owner;

        public Lease(TestJobLock owner, string jobName)
        {
            _owner = owner;
            JobName = jobName;
        }

        public string JobName { get; }

        public bool Lost { get; set; }

        public Task<bool> IsHeldAsync(CancellationToken cancellationToken) => Task.FromResult(!Lost);

        public ValueTask DisposeAsync()
        {
            _owner.Release(this);
            return ValueTask.CompletedTask;
        }
    }
}
