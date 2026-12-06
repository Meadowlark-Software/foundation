using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Hosting.Tests;

public sealed class ConfiguredJobSettingsFactoryTests
{
    private const string Misspelt = "tset";
    private const string Nonsense = "nonsense";

    private static readonly string Slow = JobHostPassTests.SlowJob.Schedule.Name;

    [Fact]
    public void AJobIsOffWhenItsEnabledIsFalseOrItsNameIsInOff()
    {
        var settings = Create(new()
        {
            ["Jobs:Off:0"] = Slow,
            [$"Jobs:{TestJob.JobName}:Enabled"] = "False",
        });

        Assert.Equal([Slow], settings.Off);
        Assert.True(settings.SwitchesOff(TestJob.JobName));
        Assert.True(settings.SwitchesOff(Slow));
    }

    [Fact]
    public void AJobWhoseEnabledIsTrueOrUnsetStaysOn()
    {
        var settings = Create(new()
        {
            [$"Jobs:{TestJob.JobName}:Enabled"] = "true",
            [$"Jobs:{Slow}:Interval"] = "00:05:00",
        });

        Assert.False(settings.SwitchesOff(TestJob.JobName));
        Assert.False(settings.SwitchesOff(Slow));
    }

    [Fact]
    public void NoJobsSectionSwitchesNothingOff()
    {
        var settings = Create([]);

        Assert.Empty(settings.Off);
        Assert.False(settings.SwitchesOff(TestJob.JobName));
    }

    [Fact]
    public void AnEnabledNamingNoRegisteredJobStopsTheStartAlongsideTheNamesThatExist()
    {
        var error = Assert.Throws<OptionsValidationException>(() => Create(new() { [$"Jobs:{Misspelt}:Enabled"] = "false" }));

        Assert.Equal($"Jobs:{Misspelt}:Enabled names {Misspelt}, which no registered job has; expected one of: slow, test.", error.Message);
    }

    [Fact]
    public void AnEnabledThatIsNeitherTrueNorFalseStopsTheStartNamingTheValue()
    {
        var error = Assert.Throws<OptionsValidationException>(() => Create(new() { [$"Jobs:{TestJob.JobName}:Enabled"] = Nonsense }));

        Assert.Equal($"Jobs:{TestJob.JobName}:Enabled is \"{Nonsense}\"; expected true or false.", error.Message);
    }

    [Fact]
    public void AnOffNamingNoRegisteredJobStillStopsTheStart()
    {
        var error = Assert.Throws<OptionsValidationException>(() => Create(new() { ["Jobs:Off:0"] = Misspelt }));

        Assert.Equal($"Jobs:Off names {Misspelt}, which no registered job has; expected one of: slow, test.", error.Message);
    }

    private static JobSettings Create(Dictionary<string, string?> values)
    {
        var jobs = new DictionaryConfiguration(values).GetSection(JobSettings.SectionName);
        var factory = new ConfiguredJobSettingsFactory(
            new JobsConfiguration(jobs),
            [],
            [],
            [new JobSettingsValidator([TestJob.Schedule, JobHostPassTests.SlowJob.Schedule])]);
        return factory.Create(Options.DefaultName);
    }
}
