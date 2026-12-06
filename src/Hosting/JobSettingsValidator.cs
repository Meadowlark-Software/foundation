using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Hosting;

/// <summary>
/// Refuses a name in <see cref="JobSettings.Off"/>, or a <c>Jobs:&lt;name&gt;:Enabled</c>, that no registered job has, so
/// a misspelt name does not leave a job on; and an <c>Enabled</c> that is neither true nor false.
/// </summary>
internal sealed class JobSettingsValidator : IValidateOptions<JobSettings>
{
    private readonly IReadOnlyList<JobSchedule> _schedules;

    public JobSettingsValidator(IEnumerable<JobSchedule> schedules)
    {
        _schedules = [.. schedules];
    }

    public ValidateOptionsResult Validate(string? name, JobSettings options)
    {
        var known = _schedules.Select(schedule => schedule.Name).Order(StringComparer.Ordinal).ToList();
        var expected = $"expected one of: {string.Join(", ", known)}.";
        var failures = new List<string>();
        var unknown = options.Off.Where(off => !known.Contains(off, StringComparer.Ordinal)).ToList();
        if (unknown.Count > 0)
        {
            failures.Add($"{JobSettings.SectionName}:{nameof(JobSettings.Off)} names {string.Join(", ", unknown)}, which no registered job has; {expected}");
        }

        foreach (var (job, value) in options.EnabledByJob.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            if (!known.Contains(job, StringComparer.Ordinal))
            {
                failures.Add($"{JobSettings.SectionName}:{job}:Enabled names {job}, which no registered job has; {expected}");
            }
            else if (!bool.TryParse(value, out _))
            {
                failures.Add($"{JobSettings.SectionName}:{job}:Enabled is \"{value}\"; expected true or false.");
            }
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
