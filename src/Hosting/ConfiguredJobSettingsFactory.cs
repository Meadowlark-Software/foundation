using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Hosting;

/// <summary>
/// Creates <see cref="JobSettings"/> from the <see cref="JobSettings.SectionName"/> section, reading both
/// <c>Jobs:Off:&lt;i&gt;</c> and each <c>Jobs:&lt;name&gt;:Enabled</c>, then configures and validates them as the default
/// factory does.
/// </summary>
/// <remarks>
/// Read here rather than by the configuration binder, which cannot gather keys named after jobs into one property, and
/// which this package does not depend on. Other keys under a job's name are left to the service.
/// </remarks>
internal sealed class ConfiguredJobSettingsFactory : OptionsFactory<JobSettings>
{
    private const string EnabledKey = "Enabled";

    private readonly JobsConfiguration _jobs;

    public ConfiguredJobSettingsFactory(
        JobsConfiguration jobs,
        IEnumerable<IConfigureOptions<JobSettings>> setups,
        IEnumerable<IPostConfigureOptions<JobSettings>> postConfigures,
        IEnumerable<IValidateOptions<JobSettings>> validations)
        : base(setups, postConfigures, validations)
    {
        _jobs = jobs;
    }

    protected override JobSettings CreateInstance(string name)
    {
        var off = _jobs.Section.GetSection(nameof(JobSettings.Off)).GetChildren().Select(entry => entry.Value).OfType<string>().ToList();
        var enabled = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var job in _jobs.Section.GetChildren())
        {
            if (!string.Equals(job.Key, nameof(JobSettings.Off), StringComparison.Ordinal) && job[EnabledKey] is { } value)
            {
                enabled[job.Key] = value;
            }
        }

        return new JobSettings { Off = off, EnabledByJob = enabled };
    }
}
