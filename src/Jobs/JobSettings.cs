namespace Meadowlark.Foundation.Jobs;

/// <summary>Represents the configuration settings that disable jobs or override their timings.</summary>
/// <remarks>
/// <c>Jobs:&lt;name&gt;:Enabled=false</c> disables a job. Settings never enable a job that its schedule disables.
/// <para>
/// <c>Jobs:&lt;name&gt;:StartDelay</c>, <c>StartJitter</c>, <c>RetryAfterFailure</c>, and <c>RetryWhileHeldElsewhere</c>
/// override the job's <see cref="JobSchedule"/>, such as <c>Jobs__market-sweeper__RetryAfterFailure=00:02:00</c>. They
/// apply to any job, including those that packages register. The host does not start with any other key.
/// </para>
/// </remarks>
public sealed record JobSettings
{
    /// <summary>The name of the configuration section the settings are read from.</summary>
    public const string SectionName = "Jobs";

    /// <summary>The setting under a job's name that disables it.</summary>
    internal const string Enabled = "Enabled";

    /// <summary>
    /// Gets the keys set under each name in the section, so the validator can refuse one that no job reads.
    /// </summary>
    internal IReadOnlyDictionary<string, IReadOnlyList<string>> KeysByJob { get; init; } =
        new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);

    /// <summary>Gets the names in the section that are set to a value themselves, such as <c>Jobs:&lt;name&gt;=false</c>.</summary>
    internal IReadOnlySet<string> SingleValues { get; init; } = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>
    /// Gets each <c>Jobs:&lt;name&gt;:Enabled</c> setting by job name. Values are unparsed, so the validator can name one
    /// that is neither true nor false.
    /// </summary>
    internal IReadOnlyDictionary<string, string> EnabledByJob { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>
    /// Gets each job's <c>Jobs:&lt;name&gt;:&lt;timing&gt;</c> settings by job name and then by <see cref="Timings"/> name.
    /// Values are unparsed, so the validator can name one that is not a time.
    /// </summary>
    internal IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> TimingsByJob { get; init; } =
        new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal);

    /// <summary>The settings under a job's name that override its schedule, each a time such as <c>00:05:00</c>.</summary>
    internal static readonly IReadOnlyList<string> Timings =
    [
        nameof(JobSchedule.StartDelay),
        nameof(JobSchedule.StartJitter),
        nameof(JobSchedule.RetryAfterFailure),
        nameof(JobSchedule.RetryWhileHeldElsewhere),
    ];

    /// <summary>Returns <paramref name="schedule"/> with any timings these settings override.</summary>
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

    /// <summary>Parses a timing in .NET's invariant <c>[d.]hh:mm[:ss]</c> format.</summary>
    /// <remarks>A number with no colon is refused, because .NET reads <c>30</c> as 30 days.</remarks>
    internal static bool TryParseTiming(string value, out TimeSpan timing)
    {
        timing = default;
        return value.Contains(':', StringComparison.Ordinal)
            && TimeSpan.TryParse(value, System.Globalization.CultureInfo.InvariantCulture, out timing);
    }

    /// <summary>Determines whether these settings disable the job named <paramref name="job"/>.</summary>
    internal bool SwitchesOff(string job) =>
        EnabledByJob.TryGetValue(job, out var value) && bool.TryParse(value, out var enabled) && !enabled;
}
