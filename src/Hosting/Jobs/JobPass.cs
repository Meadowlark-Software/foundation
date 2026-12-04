namespace Meadowlark.Foundation.Hosting.Jobs;

/// <summary>What a pass did and when the next one comes.</summary>
/// <param name="Cadence">How the next pass is timed.</param>
/// <param name="Wait">The wait or interval the cadence uses; zero for <see cref="JobCadence.Again"/>.</param>
/// <param name="Summary">A few words for a status page, such as "3 days rolled up"; null when there is nothing to say.</param>
public sealed record JobPass(JobCadence Cadence, TimeSpan Wait, string? Summary)
{
    /// <summary>The next pass after <paramref name="wait"/> from the end of this one.</summary>
    public static JobPass After(TimeSpan wait, string? summary = null) => new(JobCadence.After, wait, summary);

    /// <summary>The next pass <paramref name="interval"/> from the start of this one: a fixed rate, whatever the pass took.</summary>
    public static JobPass Every(TimeSpan interval, string? summary = null) => new(JobCadence.Every, interval, summary);

    /// <summary>The next pass at once, when this one stopped at a limit with more to do.</summary>
    public static JobPass Again(string? summary = null) => new(JobCadence.Again, TimeSpan.Zero, summary);

    /// <summary>How long to wait before the next pass, given how long this one took.</summary>
    public TimeSpan WaitAfter(TimeSpan took) => Cadence switch
    {
        JobCadence.After => Wait,
        JobCadence.Every => Wait > took ? Wait - took : TimeSpan.Zero,
        JobCadence.Again => TimeSpan.Zero,
        _ => throw new InvalidOperationException($"Unknown cadence {Cadence}; expected After, Every or Again."),
    };
}
