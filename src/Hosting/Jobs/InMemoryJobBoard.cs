namespace Meadowlark.Foundation.Hosting.Jobs;

/// <summary>Holds the board in a dictionary behind a lock; records for a job not registered are ignored.</summary>
internal sealed class InMemoryJobBoard : IJobBoard
{
    /// <summary>The longest error kept; a longer message is cut.</summary>
    public const int MaxErrorLength = 300;

    private readonly Lock _gate = new();
    private readonly Dictionary<string, JobStatus> _jobs = new(StringComparer.Ordinal);

    public void Register(string name, string description, bool enabled)
    {
        lock (_gate)
        {
            _jobs[name] = new JobStatus(name, description, enabled, false, null, null, null, null, null, null, 0, 0);
        }
    }

    public void Began(string name, DateTimeOffset at) => Update(name, job => job with { Running = true, LastStarted = at });

    public void Passed(string name, DateTimeOffset started, TimeSpan took, string? summary) => Update(name, job => job with
    {
        Running = false,
        LastStarted = started,
        LastTook = took,
        LastSucceeded = true,
        LastSummary = summary,
        Passes = job.Passes + 1,
    });

    public void Failed(string name, DateTimeOffset started, TimeSpan took, string message) => Update(name, job => job with
    {
        Running = false,
        LastStarted = started,
        LastTook = took,
        LastSucceeded = false,
        LastFailed = started,
        LastError = message.Length > MaxErrorLength ? message[..MaxErrorLength] : message,
        Failures = job.Failures + 1,
    });

    public IReadOnlyList<JobStatus> Snapshot()
    {
        lock (_gate)
        {
            return [.. _jobs.Values.OrderBy(job => job.Name, StringComparer.Ordinal)];
        }
    }

    private void Update(string name, Func<JobStatus, JobStatus> change)
    {
        lock (_gate)
        {
            if (_jobs.TryGetValue(name, out var job))
            {
                _jobs[name] = change(job);
            }
        }
    }
}
