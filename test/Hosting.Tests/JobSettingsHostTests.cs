using Meadowlark.Foundation.Hosting.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Hosting.Tests;

// A host built as a service's composition root builds one, registering a job and nothing else for its settings.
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

    private static IHost Build(Dictionary<string, string?> settings, Action<HostApplicationBuilder>? register = null)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Configuration.AddInMemoryCollection(settings);
        builder.Services.AddScheduledJob<TestJob>(TestJob.Schedule);
        register?.Invoke(builder);
        return builder.Build();
    }
}
