using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Jobs.Tests;

public sealed class ConfiguredJobSettingsFactoryTests
{
    private const string Misspelt = "tset";
    private const string Nonsense = "nonsense";

    private static readonly string Slow = JobHostPassTests.SlowJob.Schedule.Name;

    [Fact]
    public void AJobIsOffWhenItsEnabledIsFalse()
    {
        var settings = Create(new() { [$"Jobs:{TestJob.JobName}:Enabled"] = "False" });

        Assert.True(settings.SwitchesOff(TestJob.JobName));
        Assert.False(settings.SwitchesOff(Slow));
    }

    [Fact]
    public void AJobWhoseEnabledIsTrueOrUnsetStaysOn()
    {
        var settings = Create(new()
        {
            [$"Jobs:{TestJob.JobName}:Enabled"] = "true",
            [$"Jobs:{Slow}:StartDelay"] = "00:05:00",
        });

        Assert.False(settings.SwitchesOff(TestJob.JobName));
        Assert.False(settings.SwitchesOff(Slow));
    }

    [Fact]
    public void NoJobsSectionSwitchesNothingOff()
    {
        var settings = Create([]);

        Assert.False(settings.SwitchesOff(TestJob.JobName));
    }

    [Fact]
    public void NoConfigurationSwitchesNothingOff()
    {
        var settings = Factory(null).Create(Options.DefaultName);

        Assert.Empty(settings.EnabledByJob);
    }

    [Fact]
    public void AnEnabledNamingNoRegisteredJobStopsTheStartAlongsideTheNamesThatExist()
    {
        var error = Assert.Throws<OptionsValidationException>(() => Create(new() { [$"Jobs:{Misspelt}:Enabled"] = "false" }));

        Assert.Equal($"Jobs:{Misspelt}:Enabled names '{Misspelt}', which is not a registered job. Use one of: slow, test.", error.Message);
    }

    [Fact]
    public void AnEnabledThatIsNeitherTrueNorFalseStopsTheStartNamingTheValue()
    {
        var error = Assert.Throws<OptionsValidationException>(() => Create(new() { [$"Jobs:{TestJob.JobName}:Enabled"] = Nonsense }));

        Assert.Equal($"Jobs:{TestJob.JobName}:Enabled is '{Nonsense}'; it must be true or false.", error.Message);
    }

    [Fact]
    public void AJobSetToAValueItselfStopsTheStart()
    {
        var error = Assert.Throws<OptionsValidationException>(() => Create(new() { [$"Jobs:{TestJob.JobName}"] = "false" }));

        Assert.Equal($"Jobs:{TestJob.JobName} is a single value. Set one of its settings, such as Jobs:{TestJob.JobName}:Enabled.", error.Message);
    }

    // A misspelled timing was ignored, so the job kept its own.
    [Fact]
    public void AMisspelledSettingOfAJobStopsTheStartNamingTheSettingsThatExist()
    {
        var error = Assert.Throws<OptionsValidationException>(() => Create(new()
        {
            [$"Jobs:{TestJob.JobName}:RetryAfterFailur"] = "00:05:00",
            [$"Jobs:{TestJob.JobName}:enabled"] = "true",
        }));

        Assert.Equal(
            $"Jobs:{TestJob.JobName}:RetryAfterFailur is not a setting of a job. "
            + "Use one of: Enabled, StartDelay, StartJitter, RetryAfterFailure, RetryWhileHeldElsewhere.",
            error.Message);
    }

    [Fact]
    public void AnySettingOfAJobThatIsNotRegisteredStopsTheStart()
    {
        var error = Assert.Throws<OptionsValidationException>(() => Create(new() { ["Jobs:Off:0"] = Slow }));

        Assert.Equal("Jobs:Off:0 names 'Off', which is not a registered job. Use one of: slow, test.", error.Message);
    }

    private static JobSettings Create(Dictionary<string, string?> values) =>
        Factory(new ConfigurationBuilder().AddInMemoryCollection(values).Build()).Create(Options.DefaultName);

    private static ConfiguredJobSettingsFactory Factory(IConfiguration? configuration) => new(
        [],
        [],
        [new JobSettingsValidator([TestJob.Schedule, JobHostPassTests.SlowJob.Schedule])],
        configuration);
}
