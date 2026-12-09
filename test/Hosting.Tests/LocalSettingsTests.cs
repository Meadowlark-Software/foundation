using Meadowlark.Foundation.Hosting.DependencyInjection;
using Microsoft.Extensions.Configuration.CommandLine;
using Microsoft.Extensions.Configuration.EnvironmentVariables;
using Microsoft.Extensions.Configuration.Json;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.Hosting.Tests;

public sealed class LocalSettingsTests : IDisposable
{
    private const string Region = "Market:Region";
    private const string Interval = "Market:IntervalMinutes";
    private const string Pages = "Market:Pages";
    private const string BaseRegion = "the-forge";
    private const string LocalRegion = "domain";
    private const string CommandLineRegion = "heimatar";
    private const string BaseInterval = "30";
    private const string DevelopmentInterval = "60";
    private const string LocalInterval = "90";
    private const string BasePages = "5";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "foundation-tests", Guid.NewGuid().ToString("N"));

    public LocalSettingsTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void InDevelopmentTheLocalFileOverridesTheTrackedFiles()
    {
        WriteTrackedFiles(Environments.Development);
        WriteLocalFile();

        var builder = Builder(Environments.Development).AddLocalSettings();

        Assert.Equal(LocalRegion, builder.Configuration[Region]);
        Assert.Equal(LocalInterval, builder.Configuration[Interval]);
        Assert.Equal(BasePages, builder.Configuration[Pages]);
    }

    [Fact]
    public void TheLocalFileComesStraightAfterTheEnvironmentsFileAndBeforeEnvironmentVariablesAndTheCommandLine()
    {
        WriteTrackedFiles(Environments.Development);
        WriteLocalFile();

        var builder = Builder(Environments.Development, $"--{Region}={CommandLineRegion}").AddLocalSettings();

        var sources = builder.Configuration.Sources.ToList();
        var local = sources.FindIndex(source => source is JsonConfigurationSource { Path: SettingsHostApplicationBuilderExtensions.LocalSettingsFileName });
        var development = sources.FindIndex(source => source is JsonConfigurationSource { Path: "appsettings.Development.json" });
        var variables = sources.FindLastIndex(source => source is EnvironmentVariablesConfigurationSource);
        var commandLine = sources.FindLastIndex(source => source is CommandLineConfigurationSource);
        Assert.True(development >= 0, "the builder reads appsettings.Development.json");
        Assert.Equal(development + 1, local);
        Assert.True(local < variables, $"the local file, at {local}, comes before the environment variables, at {variables}");
        Assert.True(local < commandLine, $"the local file, at {local}, comes before the command line, at {commandLine}");
        Assert.Equal(CommandLineRegion, builder.Configuration[Region]);
        Assert.Equal(LocalInterval, builder.Configuration[Interval]);
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    [InlineData("Test")]
    public void ElsewhereTheLocalFileIsNotRead(string environment)
    {
        WriteTrackedFiles(environment);
        WriteLocalFile();

        var builder = Builder(environment).AddLocalSettings();

        Assert.DoesNotContain(builder.Configuration.Sources, source => source is JsonConfigurationSource { Path: SettingsHostApplicationBuilderExtensions.LocalSettingsFileName });
        Assert.Equal(BaseRegion, builder.Configuration[Region]);
        Assert.Equal(DevelopmentInterval, builder.Configuration[Interval]);
    }

    [Fact]
    public void AMissingLocalFileLeavesTheTrackedSettings()
    {
        WriteTrackedFiles(Environments.Development);

        var builder = Builder(Environments.Development).AddLocalSettings();

        Assert.Equal(BaseRegion, builder.Configuration[Region]);
        Assert.Equal(DevelopmentInterval, builder.Configuration[Interval]);
    }

    [Fact]
    public void CallingItTwiceAddsTheFileOnce()
    {
        WriteTrackedFiles(Environments.Development);
        WriteLocalFile();

        var builder = Builder(Environments.Development).AddLocalSettings().AddLocalSettings();

        Assert.Single(builder.Configuration.Sources, source => source is JsonConfigurationSource { Path: SettingsHostApplicationBuilderExtensions.LocalSettingsFileName });
    }

    [Fact]
    public void ABuilderThatReadsNoEnvironmentFileIsRefusedNamingTheFile()
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            DisableDefaults = true,
            EnvironmentName = Environments.Development,
            ContentRootPath = _root,
        });

        var refused = Assert.Throws<InvalidOperationException>(() => builder.AddLocalSettings());

        Assert.Contains("does not read appsettings.Development.json", refused.Message, StringComparison.Ordinal);
    }

    private HostApplicationBuilder Builder(string environment, params string[] args) =>
        Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = environment, ContentRootPath = _root, Args = args });

    private void WriteTrackedFiles(string environment)
    {
        File.WriteAllText(
            Path.Combine(_root, "appsettings.json"),
            $$"""{ "Market": { "Region": "{{BaseRegion}}", "IntervalMinutes": {{BaseInterval}}, "Pages": {{BasePages}} } }""");
        File.WriteAllText(Path.Combine(_root, $"appsettings.{environment}.json"), $$"""{ "Market": { "IntervalMinutes": {{DevelopmentInterval}} } }""");
    }

    private void WriteLocalFile() =>
        File.WriteAllText(
            Path.Combine(_root, SettingsHostApplicationBuilderExtensions.LocalSettingsFileName),
            $$"""{ "Market": { "Region": "{{LocalRegion}}", "IntervalMinutes": {{LocalInterval}} } }""");
}
