using Meadowlark.Foundation.Jobs.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Jobs.Tests;

// Each test builds a host as a service's composition root would, registering a job and nothing else for its settings.
public sealed class JobSettingsHostTests
{
    private const string Misspelt = "tset";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public void AJobsEnabledSettingTakesEffectWithOnlyTheJobsRegistration()
    {
        using var host = Build(new() { [$"Jobs:{TestJob.JobName}:Enabled"] = "false" });

        Assert.True(host.Services.GetRequiredService<IOptions<JobSettings>>().Value.SwitchesOff(TestJob.JobName));
    }

    [Fact]
    public void AJobsOffSettingTakesEffectWithOnlyTheJobsRegistration()
    {
        using var host = Build(new() { ["Jobs:Off:0"] = TestJob.JobName });

        Assert.True(host.Services.GetRequiredService<IOptions<JobSettings>>().Value.SwitchesOff(TestJob.JobName));
    }

    [Fact]
    public void AHostsOwnBindingOfTheSectionStillWorks()
    {
        using var host = Build(
            new() { ["Jobs:Off:0"] = TestJob.JobName },
            builder => builder.Services.Configure<JobSettings>(builder.Configuration.GetSection(JobSettings.SectionName)));

        var settings = host.Services.GetRequiredService<IOptions<JobSettings>>().Value;

        Assert.All(settings.Off, name => Assert.Equal(TestJob.JobName, name));
        Assert.True(settings.SwitchesOff(TestJob.JobName));
    }

    [Theory]
    [InlineData("Jobs:Off:0", Misspelt)]
    [InlineData("Jobs:" + Misspelt + ":Enabled", "false")]
    [InlineData("Jobs:" + TestJob.JobName + ":Enabled", "nonsense")]
    public async Task ASettingNamingNoRegisteredJobOrNeitherTrueNorFalseStopsTheHostAtStartup(string key, string value)
    {
        using var host = Build(new() { [key] = value });

        await Assert.ThrowsAsync<OptionsValidationException>(() => host.StartAsync(Token));
    }

    [Fact]
    public void AJobsTimingSettingsChangeItsScheduleForTheHostTheRunnerAndTheBoard()
    {
        using var host = Build(new()
        {
            [$"Jobs:{TestJob.JobName}:StartDelay"] = "00:00:10",
            [$"Jobs:{TestJob.JobName}:StartJitter"] = "00:00:30",
            [$"Jobs:{TestJob.JobName}:RetryAfterFailure"] = "00:02:00",
            [$"Jobs:{TestJob.JobName}:RetryWhileHeldElsewhere"] = "00:01:00",
        });

        var schedule = host.Services.GetRequiredService<JobRegistration<TestJob>>().Schedule;

        Assert.Equal(
            TestJob.Schedule with
            {
                StartDelay = TimeSpan.FromSeconds(10),
                StartJitter = TimeSpan.FromSeconds(30),
                RetryAfterFailure = TimeSpan.FromMinutes(2),
                RetryWhileHeldElsewhere = TimeSpan.FromMinutes(1),
            },
            schedule);
    }

    [Fact]
    public void AJobWithNoTimingSettingsKeepsItsOwnSchedule()
    {
        using var host = Build(new() { [$"Jobs:{TestJob.JobName}:Enabled"] = "true" });

        Assert.Equal(TestJob.Schedule, host.Services.GetRequiredService<JobRegistration<TestJob>>().Schedule);
    }

    [Theory]
    [InlineData("Jobs:" + Misspelt + ":StartDelay", "00:00:10", "names 'tset', which is not a registered job")]
    [InlineData("Jobs:" + TestJob.JobName + ":RetryAfterFailure", "soon", "Jobs:test:RetryAfterFailure is 'soon'; it must be a time longer than zero")]
    [InlineData("Jobs:" + TestJob.JobName + ":RetryWhileHeldElsewhere", "00:00:00", "must be a time longer than zero")]
    [InlineData("Jobs:" + TestJob.JobName + ":StartDelay", "-00:00:01", "must be a time zero or longer")]
    public async Task ATimingThatIsNotOneOrNamesNoRegisteredJobStopsTheHostAtStartupNamingIt(string key, string value, string named)
    {
        using var host = Build(new() { [key] = value });

        var error = await Assert.ThrowsAsync<OptionsValidationException>(() => host.StartAsync(Token));

        Assert.Contains(named, error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(0.5, 25)]
    [InlineData(1, 40)]
    public void TheWaitBeforeAJobStartsIsItsDelayAndSomeOfItsJitter(double sample, int seconds)
    {
        var schedule = TestJob.Schedule with { StartDelay = TimeSpan.FromSeconds(10), StartJitter = TimeSpan.FromSeconds(30) };

        Assert.Equal(TimeSpan.FromSeconds(seconds), JobHost<TestJob>.StartWait(schedule, sample));
    }

    private static IHost Build(Dictionary<string, string?> settings, Action<HostApplicationBuilder>? register = null)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Configuration.AddInMemoryCollection(settings);
        builder.Services.AddScheduledJob<TestJob>(TestJob.Schedule);
        register?.Invoke(builder);
        return builder.Build();
    }
}
