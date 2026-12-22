using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Net;
using Meadowlark.Foundation.ServiceDefaults.DependencyInjection;
using Meadowlark.Foundation.ServiceDefaults.Health;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using OpenTelemetry;
using OpenTelemetry.Exporter;
using OpenTelemetry.Metrics;

// The only client here sends one request to a health probe on this machine, so it has no connections to pool.
// ReSharper disable ShortLivedHttpClient

namespace Meadowlark.Foundation.ServiceDefaults.Tests;

public sealed class ServiceDefaultsTests
{
    private const string PortSetting = "Health:Port";
    private const string OtlpEndpoint = "http://localhost:4317";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AHostWithTheDefaultsAnswersProbesOnTheHealthPort()
    {
        using var host = Build(new() { [PortSetting] = "0" });

        await host.StartAsync(Token);
        var server = host.Services.GetServices<IHostedService>().OfType<HealthEndpointServer>().Single();
        using var client = new HttpClient();
        using var response = await client.GetAsync(new Uri($"http://localhost:{server.ListeningPort}{HealthEndpoints.LivePath}"), Token);
        await host.StopAsync(Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task AHostWithNoHealthPortStartsWithNoHealthServer()
    {
        using var host = Build([]);

        await host.StartAsync(Token);
        var server = host.Services.GetServices<IHostedService>().OfType<HealthEndpointServer>().Single();
        await host.StopAsync(Token);

        Assert.Null(server.ListeningPort);
    }

    [Fact]
    public void AHealthKeyNoSettingReadsIsRefusedAndNamed()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Build(new() { ["Health:Prot"] = "8081" }));

        Assert.Contains("Health:Prot is not a setting HealthEndpointSettings reads", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("70000")]
    [InlineData("-1")]
    public void AHealthPortThatIsNotOneIsRefusedAndNamed(string port)
    {
        var error = Assert.Throws<InvalidOperationException>(() => Build(new() { [PortSetting] = port }));

        Assert.Contains($"Health:Port must be a port from 0 to 65535, or none for no health server; it is {port}", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TelemetryIsExportedOverOtlpOnlyWhenAnEndpointIsSet()
    {
        using var without = Build([]);
        using var with = Build(new() { [ServiceDefaultsHostApplicationBuilderExtensions.OtlpEndpointVariable] = OtlpEndpoint });

        Assert.Equal(OtlpEndpoint, with.Services.GetRequiredService<IOptionsMonitor<OtlpExporterOptions>>().Get("OtlpLogging").Endpoint.ToString().TrimEnd('/'));
        Assert.DoesNotContain(without.Services.GetServices<IConfigureOptions<OtlpExporterOptions>>(), _ => true);
    }

    // A service that does not use Aspire's Npgsql integration gets its database spans and metrics only from AddServiceDefaults.
    [Fact]
    public async Task NpgsqlsCommandsAndMetricsAreRecorded()
    {
        // Metrics are collected only for a reader, which the OTLP exporter adds only when an endpoint is set.
        using var host = Build([], builder => builder.Services.ConfigureOpenTelemetryMeterProvider(
            metrics => metrics.AddReader(new BaseExportingMetricReader(new DiscardingExporter()))));
        await host.StartAsync(Token);
        using var source = new ActivitySource(ServiceDefaultsHostApplicationBuilderExtensions.Npgsql);
        using var meter = new Meter(ServiceDefaultsHostApplicationBuilderExtensions.Npgsql);
        var commands = meter.CreateCounter<long>("db.client.commands.executing");

        var traced = source.HasListeners();
        var measured = commands.Enabled;
        await host.StopAsync(Token);

        Assert.True(traced);
        Assert.True(measured);
    }

    // Activity sources are subscribed to separately from meters; without a subscription, a package's spans are lost.
    [Theory]
    [InlineData("Meadowlark.Foundation.Jobs")]
    [InlineData("Meadowlark.Foundation.Persistence.Postgres")]
    public async Task TheFoundationPackagesSpansAreRecorded(string name)
    {
        using var host = Build([]);
        await host.StartAsync(Token);
        using var source = new ActivitySource(name);

        var traced = source.HasListeners();
        await host.StopAsync(Token);

        Assert.True(traced);
    }

    [Fact]
    public async Task AServiceCanMoveTheHealthPortInCode()
    {
        using var host = Build([], defaults: settings => settings with { Health = new HealthEndpointSettings { Port = 0 } });

        await host.StartAsync(Token);
        var server = host.Services.GetServices<IHostedService>().OfType<HealthEndpointServer>().Single();
        await host.StopAsync(Token);

        Assert.NotNull(server.ListeningPort);
    }

    [Fact]
    public void AHealthPortSetOutOfRangeInCodeIsRefused()
    {
        var error = Assert.Throws<InvalidOperationException>(
            () => Build([], defaults: settings => settings with { Health = new HealthEndpointSettings { Port = -1 } }));

        Assert.Contains("Health:Port must be a port from 0 to 65535", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AServicesOwnMetersAndSourcesAreRecorded()
    {
        using var host = Build(
            [],
            builder => builder.Services.ConfigureOpenTelemetryMeterProvider(
                metrics => metrics.AddReader(new BaseExportingMetricReader(new DiscardingExporter()))),
            settings => settings with { Meters = ["Orders.*"], ActivitySources = ["Orders import"] });
        await host.StartAsync(Token);
        using var source = new ActivitySource("Orders import");
        using var meter = new Meter("Orders.Placing");
        var placed = meter.CreateCounter<long>("orders.placed");

        var traced = source.HasListeners();
        var measured = placed.Enabled;
        await host.StopAsync(Token);

        Assert.True(traced);
        Assert.True(measured);
    }

    private static IHost Build(
        Dictionary<string, string?> settings,
        Action<HostApplicationBuilder>? configure = null,
        Func<ServiceDefaultSettings, ServiceDefaultSettings>? defaults = null)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Configuration.AddInMemoryCollection(settings);
        builder.AddServiceDefaults(defaults ?? (given => given));
        configure?.Invoke(builder);
        return builder.Build();
    }

    private sealed class DiscardingExporter : BaseExporter<Metric>
    {
        public override ExportResult Export(in Batch<Metric> batch) => ExportResult.Success;
    }
}
