using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Hosting;

/// <summary>Refuses a name in <see cref="JobSettings.Off"/> that no registered job has, so a misspelt name does not leave a job on.</summary>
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
        var unknown = options.Off.Where(off => !known.Contains(off, StringComparer.Ordinal)).ToList();
        return unknown.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(
                $"{JobSettings.SectionName}:{nameof(JobSettings.Off)} names {string.Join(", ", unknown)}, which no registered job has; expected one of: {string.Join(", ", known)}.");
    }
}
