using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Jobs;

/// <summary>
/// Represents an options factory that creates <see cref="JobSettings"/> from the host configuration's
/// <see cref="JobSettings.SectionName"/> section, and then configures and validates them as the default factory does.
/// </summary>
/// <remarks>
/// The configuration comes from the container, where the generic host always registers it, so the section takes effect
/// without a call that the composition root could forget. A container without configuration, such as in a test, gets empty
/// settings. The configuration binder is not used because it cannot gather keys named after jobs into one property, and
/// this package does not depend on it. Other keys under a job's name are ignored.
/// </remarks>
internal sealed class ConfiguredJobSettingsFactory : OptionsFactory<JobSettings>
{
    private const string EnabledKey = "Enabled";

    private readonly IConfiguration? _configuration;

    public ConfiguredJobSettingsFactory(
        IEnumerable<IConfigureOptions<JobSettings>> setups,
        IEnumerable<IPostConfigureOptions<JobSettings>> postConfigures,
        IEnumerable<IValidateOptions<JobSettings>> validations,
        IConfiguration? configuration = null)
        : base(setups, postConfigures, validations)
    {
        _configuration = configuration;
    }

    protected override JobSettings CreateInstance(string name)
    {
        if (_configuration is null)
        {
            return new JobSettings();
        }

        var section = _configuration.GetSection(JobSettings.SectionName);
        var off = section.GetSection(nameof(JobSettings.Off)).GetChildren().Select(entry => entry.Value).OfType<string>().ToList();
        var enabled = new Dictionary<string, string>(StringComparer.Ordinal);
        var timings = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal);
        foreach (var job in section.GetChildren().Where(job => !string.Equals(job.Key, nameof(JobSettings.Off), StringComparison.Ordinal)))
        {
            if (job[EnabledKey] is { } value)
            {
                enabled[job.Key] = value;
            }

            var set = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var timing in JobSettings.Timings)
            {
                if (job[timing] is { } written)
                {
                    set[timing] = written;
                }
            }

            if (set.Count > 0)
            {
                timings[job.Key] = set;
            }
        }

        return new JobSettings { Off = off, EnabledByJob = enabled, TimingsByJob = timings };
    }
}
