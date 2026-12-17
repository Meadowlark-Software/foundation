using System.Diagnostics;

namespace Meadowlark.Foundation.Jobs;

/// <summary>Represents the result of a job pass: what it did and when the next pass runs.</summary>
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

    /// <summary>Gets a short summary of the pass for a status page, such as <c>3 days rolled up</c>.</summary>
    public string? Summary { get; }

    private Cadence Timing { get; }

    private TimeSpan Wait { get; }

    /// <summary>Creates a result that runs the next pass a fixed delay after this one ends.</summary>
    /// <param name="wait">The delay after this pass ends.</param>
    /// <param name="summary">A short summary of the pass, or <see langword="null"/>.</param>
    /// <returns>The result.</returns>
    public static JobPass After(TimeSpan wait, string? summary = null) => new(Cadence.After, wait, summary);

    /// <summary>Creates a result that runs the next pass a fixed interval after this one started.</summary>
    /// <param name="interval">The interval between pass starts.</param>
    /// <param name="summary">A short summary of the pass, or <see langword="null"/>.</param>
    /// <returns>The result.</returns>
    public static JobPass Every(TimeSpan interval, string? summary = null) => new(Cadence.Every, interval, summary);

    /// <summary>Creates a result that runs the next pass immediately, such as when this pass stopped at a limit with work left.</summary>
    /// <param name="summary">A short summary of the pass, or <see langword="null"/>.</param>
    /// <returns>The result.</returns>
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
