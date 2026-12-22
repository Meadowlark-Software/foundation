using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Meadowlark.Foundation.Jobs;

/// <summary>
/// Provides the meter and the activity source named <see cref="Name"/>, which record each scheduled pass as metrics and
/// each run of any job as a span. <c>AddServiceDefaults</c> exports both.
/// </summary>
internal sealed class JobTelemetry : IDisposable
{
    /// <summary>The name of the meter and of the activity source.</summary>
    public const string Name = "Meadowlark.Foundation.Jobs";

    private readonly Counter<long> _passes;
    private readonly Histogram<double> _duration;

    /// <param name="meters">The host's meter factory, or <see langword="null"/>, as in a bare container, to create a meter without one.</param>
    public JobTelemetry(IMeterFactory? meters = null)
    {
        var meter = meters?.Create(Name) ?? new Meter(Name);
        _passes = meter.CreateCounter<long>("meadowlark.job.passes", "{pass}", "Number of scheduled job passes, by job and outcome (succeeded or failed).");
        _duration = meter.CreateHistogram<double>("meadowlark.job.pass.duration", "s", "Duration of scheduled job passes.");
    }

    public ActivitySource Source { get; } = new(Name);

    /// <summary>
    /// Starts the span of a run of <paramref name="job"/>, which ends when the result is disposed. Spans the job starts,
    /// such as for its database commands, are its children.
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
