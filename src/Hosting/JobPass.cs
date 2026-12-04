using System.Diagnostics;

namespace Meadowlark.Foundation.Hosting;

/// <summary>What a pass did and when the next one comes, made by <see cref="After"/>, <see cref="Every"/> or <see cref="Again"/>.</summary>
public sealed record JobPass
{
    private JobPass(Cadence cadence, TimeSpan wait, string? summary)
    {
        Timing = cadence;
        Wait = wait;
        Summary = summary;
    }

    private enum Cadence
    {
        After,
        Every,
        Again,
    }

    /// <summary>A few words for a status page, such as "3 days rolled up"; null when there is nothing to say.</summary>
    public string? Summary { get; }

    private Cadence Timing { get; }

    private TimeSpan Wait { get; }

    /// <summary>The next pass after <paramref name="wait"/> from the end of this one.</summary>
    public static JobPass After(TimeSpan wait, string? summary = null) => new(Cadence.After, wait, summary);

    /// <summary>The next pass <paramref name="interval"/> from the start of this one: a fixed rate, whatever the pass took.</summary>
    public static JobPass Every(TimeSpan interval, string? summary = null) => new(Cadence.Every, interval, summary);

    /// <summary>The next pass at once, when this one stopped at a limit with more to do.</summary>
    public static JobPass Again(string? summary = null) => new(Cadence.Again, TimeSpan.Zero, summary);

    /// <summary>How long to wait before the next pass, given how long this one took.</summary>
    internal TimeSpan WaitAfter(TimeSpan took) => Timing switch
    {
        Cadence.After => Wait,
        Cadence.Every => Wait > took ? Wait - took : TimeSpan.Zero,
        Cadence.Again => TimeSpan.Zero,
        _ => throw new UnreachableException($"Cadence {Timing} has no wait."),
    };
}
