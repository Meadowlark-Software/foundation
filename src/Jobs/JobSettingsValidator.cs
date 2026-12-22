using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Jobs;

/// <summary>
/// Provides validation of <see cref="JobSettings"/>, which fails if a setting names a job that is not registered, <c>Jobs:Off</c> is set, an
/// <c>Enabled</c> value is neither true nor false, or a timing is not a valid time.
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
        var expected = $"Use one of: {string.Join(", ", known)}.";
        var failures = new List<string>();

        // Ignoring the list would silently run jobs that a deployment had turned off.
        foreach (var job in options.RetiredOff)
        {
            failures.Add($"{JobSettings.SectionName}:Off no longer disables a job. Set {JobSettings.SectionName}:{job}:Enabled to false instead.");
        }

        foreach (var (job, value) in options.EnabledByJob.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            if (!known.Contains(job, StringComparer.Ordinal))
            {
                failures.Add($"{JobSettings.SectionName}:{job}:Enabled names '{job}', which is not a registered job. {expected}");
            }
            else if (!bool.TryParse(value, out _))
            {
                failures.Add($"{JobSettings.SectionName}:{job}:Enabled is '{value}'; it must be true or false.");
            }
        }

        foreach (var (job, timings) in options.TimingsByJob.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            if (!known.Contains(job, StringComparer.Ordinal))
            {
                failures.Add($"{JobSettings.SectionName}:{job}:{timings.Keys.Order(StringComparer.Ordinal).First()} names '{job}', which is not a registered job. {expected}");
                continue;
            }

            foreach (var (timing, value) in timings.OrderBy(entry => entry.Key, StringComparer.Ordinal))
            {
                // A start delay can be zero, but a retry delay of zero would retry in a tight loop.
                var least = timing is nameof(JobSchedule.StartDelay) or nameof(JobSchedule.StartJitter) ? "zero or longer" : "longer than zero";
                var holds = JobSettings.TryParseTiming(value, out var parsed)
                    && (least == "zero or longer" ? parsed >= TimeSpan.Zero : parsed > TimeSpan.Zero);
                if (!holds)
                {
                    failures.Add($"{JobSettings.SectionName}:{job}:{timing} is '{value}'; it must be a time {least}, such as 00:05:00.");
                }
            }
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
