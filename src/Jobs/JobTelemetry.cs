using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Meadowlark.Foundation.Jobs;

/// <summary>
/// What the jobs did, on the meter and the activity source named <see cref="Name"/>, which <c>AddServiceDefaults</c>
/// exports: each scheduled pass and how long it took as metrics, and each run of any job as a span.
/// </summary>
internal sealed class JobTelemetry : IDisposable
{
    /// <summary>The name of the meter and of the activity source.</summary>
    public const string Name = "Meadowlark.Foundation.Jobs";

    private readonly Counter<long> _passes;
    private readonly Histogram<double> _duration;

    /// <param name="meters">The host's meters, which every generic host registers; without them, as in a bare container, a meter of its own.</param>
    public JobTelemetry(IMeterFactory? meters = null)
    {
        var meter = meters?.Create(Name) ?? new Meter(Name);
        _passes = meter.CreateCounter<long>("meadowlark.job.passes", "{pass}", "Passes of the scheduled jobs, by job and outcome: succeeded or failed.");
        _duration = meter.CreateHistogram<double>("meadowlark.job.pass.duration", "s", "How long each pass of a scheduled job took.");
    }

    public ActivitySource Source { get; } = new(Name);

    /// <summary>
    /// Starts the span of a run of <paramref name="job"/>, which ends when it is disposed, so what the job does, such as
    /// its database commands, shows under it rather than as traces of its own.
    /// </summary>
    public JobTrace Start(string job)
    {
        var activity = Source.StartActivity($"job {job}");
        activity?.SetTag("job", job);
        return new JobTrace(activity);
    }

    /// <summary>Records a pass of <paramref name="job"/> that took <paramref name="took"/>.</summary>
    public void Passed(string job, TimeSpan took, bool succeeded)
    {
        var tags = new TagList { { "job", job }, { "outcome", succeeded ? "succeeded" : "failed" } };
        _passes.Add(1, tags);
        _duration.Record(took.TotalSeconds, tags);
    }

    public void Dispose() => Source.Dispose();
}
