namespace Meadowlark.Foundation.Jobs;

/// <summary>Represents the configuration settings that disable jobs or override their timings.</summary>
/// <remarks>
/// Settings can disable a job but never enable one. A job is disabled by <c>Jobs:&lt;name&gt;:Enabled=false</c> or by
/// its name in <see cref="Off"/>. Prefer the first: .NET merges lists by position, so a later settings file replaces
/// <c>Jobs:Off:0</c> instead of adding to it.
/// <para>
/// <c>Jobs:&lt;name&gt;:StartDelay</c>, <c>StartJitter</c>, <c>RetryAfterFailure</c> and <c>RetryWhileHeldElsewhere</c>
/// override the job's <see cref="JobSchedule"/>, such as <c>Jobs__market-sweeper__RetryAfterFailure=00:02:00</c>, for
/// any job, the packages' own included. The board shows the timings in effect. Other keys under a job's name are ignored.
/// </para>
/// </remarks>
public sealed record JobSettings
{
    /// <summary>The name of the configuration section the settings are read from.</summary>
    public const string SectionName = "Jobs";

    /// <summary>Gets the names of the jobs to disable, such as <c>Jobs:Off:0=market-sweeper</c>.</summary>
    public IReadOnlyList<string> Off { get; init; } = [];

    /// <summary>
    /// Each <c>Jobs:&lt;name&gt;:Enabled</c> setting, by job name, as written; kept unparsed so the validator can refuse a
    /// value that is neither true nor false, naming it.
    /// </summary>
    internal IReadOnlyDictionary<string, string> EnabledByJob { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>
    /// Each job's <c>Jobs:&lt;name&gt;:&lt;timing&gt;</c> settings that change its schedule, by job name and then by
    /// <see cref="Timings"/> name, as written, so the validator can refuse a value that is not a time, naming it.
    /// </summary>
    internal IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> TimingsByJob { get; init; } =
        new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal);

    /// <summary>The settings under a job's name that change its schedule, each a time such as <c>00:05:00</c>.</summary>
    internal static readonly IReadOnlyList<string> Timings =
    [
        nameof(JobSchedule.StartDelay),
        nameof(JobSchedule.StartJitter),
        nameof(JobSchedule.RetryAfterFailure),
        nameof(JobSchedule.RetryWhileHeldElsewhere),
    ];

    /// <summary><paramref name="schedule"/> with the timings these settings give its job in place of its own.</summary>
    internal JobSchedule ScheduleOf(JobSchedule schedule)
    {
        if (!TimingsByJob.TryGetValue(schedule.Name, out var timings))
        {
            return schedule;
        }

        TimeSpan Timing(string name, TimeSpan own) => timings.TryGetValue(name, out var value) && TryParseTiming(value, out var set) ? set : own;
        return schedule with
        {
            StartDelay = Timing(nameof(JobSchedule.StartDelay), schedule.StartDelay),
            StartJitter = Timing(nameof(JobSchedule.StartJitter), schedule.StartJitter),
            RetryAfterFailure = Timing(nameof(JobSchedule.RetryAfterFailure), schedule.RetryAfterFailure),
            RetryWhileHeldElsewhere = Timing(nameof(JobSchedule.RetryWhileHeldElsewhere), schedule.RetryWhileHeldElsewhere),
        };
    }

    /// <summary>Reads a timing written as .NET's invariant <c>[d.]hh:mm:ss</c>.</summary>
    internal static bool TryParseTiming(string value, out TimeSpan timing) =>
        TimeSpan.TryParse(value, System.Globalization.CultureInfo.InvariantCulture, out timing);

    /// <summary>Whether these settings switch off the job named <paramref name="job"/>.</summary>
    internal bool SwitchesOff(string job) =>
        Off.Contains(job, StringComparer.Ordinal)
        || (EnabledByJob.TryGetValue(job, out var value) && bool.TryParse(value, out var enabled) && !enabled);
}
