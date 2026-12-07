using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Meadowlark.Foundation.Hosting;

/// <summary>
/// What the scheduled jobs did, as metrics on the <see cref="MeterName"/> meter, which <c>AddServiceDefaults</c> exports:
/// each pass, by job and outcome, and how long it took.
/// </summary>
internal sealed class HostingMetrics
{
    /// <summary>The meter's name.</summary>
    public const string MeterName = "Meadowlark.Foundation.Hosting";

    private readonly Counter<long> _passes;
    private readonly Histogram<double> _duration;

    /// <param name="meters">The host's meters, which every generic host registers; without them, as in a bare container, a meter of its own.</param>
    public HostingMetrics(IMeterFactory? meters = null)
    {
        var meter = meters?.Create(MeterName) ?? new Meter(MeterName);
        _passes = meter.CreateCounter<long>("meadowlark.job.passes", "{pass}", "Passes of the scheduled jobs, by job and outcome: succeeded or failed.");
        _duration = meter.CreateHistogram<double>("meadowlark.job.pass.duration", "s", "How long each pass of a scheduled job took.");
    }

    /// <summary>Records a pass of <paramref name="job"/> that took <paramref name="took"/>.</summary>
    public void Passed(string job, TimeSpan took, bool succeeded)
    {
        var tags = new TagList { { "job", job }, { "outcome", succeeded ? "succeeded" : "failed" } };
        _passes.Add(1, tags);
        _duration.Record(took.TotalSeconds, tags);
    }
}
