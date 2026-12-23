namespace Meadowlark.Foundation.Jobs;

/// <summary>Represents a job recorder that holds the statuses in memory, and ignores records for a job that is not registered.</summary>
internal sealed class InMemoryJobRecorder : IJobRecorder
{
    /// <summary>The maximum length of a recorded error, in characters. A longer message is truncated.</summary>
    public const int MaxErrorLength = 300;

    private readonly Lock _gate = new();
    private readonly Dictionary<string, JobStatus> _jobs = new(StringComparer.Ordinal);

    public void Register(JobSchedule schedule, bool enabled)
    {
        lock (_gate)
        {
            _jobs[schedule.Name] = new JobStatus { Name = schedule.Name, Description = schedule.Description, Enabled = enabled };
        }
    }

    public void StandsBy(string name, JobStandby standby) => Update(name, job => job with
    {
        HeldElsewhere = standby == JobStandby.HeldElsewhere,
        LockUnreachable = standby == JobStandby.LockUnreachable,
    });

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
