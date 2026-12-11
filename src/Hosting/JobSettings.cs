namespace Meadowlark.Foundation.Hosting;

/// <summary>
/// Jobs switched off by settings, on top of each job's own <see cref="JobSchedule.Enabled"/>, so a developer can leave
/// a job out on their own machine, and each job's timings changed from its schedule's. Settings can switch a job off,
/// never on.
/// </summary>
/// <remarks>
/// <see cref="DependencyInjection.HostingServiceCollectionExtensions.AddHostingServices"/>, which registering a scheduled
/// job calls, reads these from the host configuration's <see cref="SectionName"/> section in both its forms: a name in
/// <see cref="Off"/>, or a job's own <c>Jobs:&lt;name&gt;:Enabled=false</c>, which a later settings file adds to instead
/// of overwriting by position.
/// </remarks>
public sealed record JobSettings
{
    /// <summary>The configuration section these are read from.</summary>
    public const string SectionName = "Jobs";

    /// <summary>The names of the jobs to leave off, such as <c>Jobs:Off:0=market-sweeper</c>.</summary>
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
