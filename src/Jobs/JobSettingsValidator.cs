using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Jobs;

/// <summary>
/// Provides validation of <see cref="JobSettings"/>, which fails if a setting names a job that is not registered, or a
/// setting that jobs do not have, an <c>Enabled</c> value is neither true nor false, or a timing is not a valid time.
/// </summary>
internal sealed class JobSettingsValidator : IValidateOptions<JobSettings>
{
    private static readonly IReadOnlyList<string> Settings = [JobSettings.Enabled, .. JobSettings.Timings];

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

        // Ignoring a misspelled key would silently run a job that a deployment had turned off, or keep its own timing.
        foreach (var (job, keys) in options.KeysByJob.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            var sorted = keys.Order(StringComparer.Ordinal).ToList();
            if (!known.Contains(job, StringComparer.Ordinal))
            {
                failures.Add($"{string.Join(':', [JobSettings.SectionName, job, .. sorted.Take(1)])} names '{job}', which is not a registered job. {expected}");
                continue;
            }

            if (options.SingleValues.Contains(job))
            {
                failures.Add($"{JobSettings.SectionName}:{job} is a single value. Set one of its settings, such as {JobSettings.SectionName}:{job}:{JobSettings.Enabled}.");
            }

            failures.AddRange(sorted.Where(key => !Settings.Contains(key, StringComparer.OrdinalIgnoreCase)).Select(key =>
                $"{JobSettings.SectionName}:{job}:{key} is not a setting of a job. Use one of: {string.Join(", ", Settings)}."));
        }

        foreach (var (job, value) in options.EnabledByJob.Where(entry => known.Contains(entry.Key)).OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            if (!bool.TryParse(value, out _))
            {
                failures.Add($"{JobSettings.SectionName}:{job}:Enabled is '{value}'; it must be true or false.");
            }
        }

        foreach (var (job, timings) in options.TimingsByJob.Where(entry => known.Contains(entry.Key)).OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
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
