namespace Meadowlark.Foundation.Hosting;

/// <summary>
/// Jobs switched off by settings, on top of each job's own <see cref="JobSchedule.Enabled"/>, so a developer can leave
/// a job out on their own machine. Settings can switch a job off, never on.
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

    /// <summary>Whether these settings switch off the job named <paramref name="job"/>.</summary>
    internal bool SwitchesOff(string job) =>
        Off.Contains(job, StringComparer.Ordinal)
        || (EnabledByJob.TryGetValue(job, out var value) && bool.TryParse(value, out var enabled) && !enabled);
}
