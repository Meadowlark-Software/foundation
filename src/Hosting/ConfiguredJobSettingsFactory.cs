using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Hosting;

/// <summary>
/// Creates <see cref="JobSettings"/> from the host configuration's <see cref="JobSettings.SectionName"/> section, reading
/// both <c>Jobs:Off:&lt;i&gt;</c> and each <c>Jobs:&lt;name&gt;:Enabled</c>, then configures and validates them as the
/// default factory does.
/// </summary>
/// <remarks>
/// The configuration comes from the container, where the generic host always registers it, so the section takes effect
/// with nothing more than a job's registration: a call the composition root had to remember would leave jobs running,
/// silently, when it forgot. A container without configuration, as in a test, gets empty settings. Read here rather
/// than by the configuration binder, which cannot gather keys named after jobs into one property, and which this
/// package does not depend on. Other keys under a job's name are left to the service.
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
