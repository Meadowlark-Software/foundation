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
    private const string ApplicationName = "Starling.Api";
    private const string ApplicationRegion = "lonetrek";
    private const string ApplicationPages = "8";
    private const string NoReload = "--hostBuilder:reloadConfigOnChange=false";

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
    public void TheLocalFileComesAfterEveryTrackedFileAndBeforeEnvironmentVariablesAndTheCommandLine()
    {
        WriteTrackedFiles(Environments.Development);
        WriteApplicationFiles();
        WriteLocalFile();

        var builder = Builder(Environments.Development, $"--{Region}={CommandLineRegion}").AddLocalSettings();

        var sources = builder.Configuration.Sources.ToList();
        var local = sources.FindIndex(source => source is JsonConfigurationSource { Path: SettingsHostApplicationBuilderExtensions.LocalSettingsFileName });
        var development = sources.FindIndex(source => source is JsonConfigurationSource { Path: "appsettings.Development.json" });
        var application = sources.FindIndex(source => source is JsonConfigurationSource { Path: $"{ApplicationName}.settings.Development.json" });
        var variables = sources.FindLastIndex(source => source is EnvironmentVariablesConfigurationSource);
        var commandLine = sources.FindLastIndex(source => source is CommandLineConfigurationSource);
        Assert.True(development >= 0, "The builder does not read appsettings.Development.json.");
        Assert.True(application > development, $"The builder does not read {ApplicationName}.settings.Development.json after appsettings.Development.json.");
        Assert.Equal(application + 1, local);
        Assert.True(local < variables, $"The local file, at {local}, does not come before the environment variables, at {variables}.");
        Assert.True(local < commandLine, $"The local file, at {local}, does not come before the command line, at {commandLine}.");
        Assert.Equal(CommandLineRegion, builder.Configuration[Region]);
        Assert.Equal(LocalInterval, builder.Configuration[Interval]);
    }

    [Fact]
    public void TheLocalFileOverridesTheApplicationsOwnSettingsFiles()
    {
        WriteTrackedFiles(Environments.Development);
        WriteApplicationFiles();
        WriteLocalFile();

        var builder = Builder(Environments.Development).AddLocalSettings();

        Assert.Equal(LocalRegion, builder.Configuration[Region]);
        Assert.Equal(ApplicationPages, builder.Configuration[Pages]);
    }

    [Fact]
    public void TheLocalFileIsReloadedAsTheTrackedFilesAreUnlessTheHostSaysNot()
    {
        WriteTrackedFiles(Environments.Development);

        var reloaded = Builder(Environments.Development).AddLocalSettings();
        var kept = Builder(Environments.Development, NoReload).AddLocalSettings();

        Assert.True(LocalSource(reloaded).ReloadOnChange);
        Assert.False(LocalSource(kept).ReloadOnChange);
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
    public void ABuilderWithItsDefaultsOffReadsTheLocalFileLast()
    {
        WriteLocalFile();
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            DisableDefaults = true,
            EnvironmentName = Environments.Development,
            ContentRootPath = _root,
        });

        builder.AddLocalSettings();

        Assert.IsType<JsonConfigurationSource>(builder.Configuration.Sources[^1]);
        Assert.Equal(LocalRegion, builder.Configuration[Region]);
    }

    private HostApplicationBuilder Builder(string environment, params string[] args) =>
        Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            EnvironmentName = environment,
            ApplicationName = ApplicationName,
            ContentRootPath = _root,
            Args = args,
        });

    private static JsonConfigurationSource LocalSource(IHostApplicationBuilder builder) =>
        Assert.Single(builder.Configuration.Sources.OfType<JsonConfigurationSource>(), source => source.Path == SettingsHostApplicationBuilderExtensions.LocalSettingsFileName);

    private void WriteApplicationFiles()
    {
        File.WriteAllText(Path.Combine(_root, $"{ApplicationName}.settings.json"), $$"""{ "Market": { "Region": "{{ApplicationRegion}}", "Pages": {{ApplicationPages}} } }""");
        File.WriteAllText(Path.Combine(_root, $"{ApplicationName}.settings.Development.json"), $$"""{ "Market": { "Region": "{{ApplicationRegion}}" } }""");
    }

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
