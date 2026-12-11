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
    public async Task AHealthKeyNoSettingReadsStopsTheHostFromStartingAndIsNamed()
    {
        using var host = Build(new() { ["Health:Prot"] = "8081" });

        var error = await Assert.ThrowsAsync<OptionsValidationException>(() => host.StartAsync(Token));

        Assert.Contains("Health:Prot is not a setting HealthEndpointSettings reads", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("70000")]
    [InlineData("-1")]
    public async Task AHealthPortThatIsNotOneStopsTheHostFromStartingAndIsNamed(string port)
    {
        using var host = Build(new() { [PortSetting] = port });

        var error = await Assert.ThrowsAsync<OptionsValidationException>(() => host.StartAsync(Token));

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

    // Aspire's Npgsql integration subscribed to them, so services that moved off it lost their database spans and metrics.
    [Fact]
    public async Task NpgsqlsCommandsAndMetricsAreRecorded()
    {
        // Metrics are only collected for a reader, which the OTLP exporter adds when an endpoint is set.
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

    private static IHost Build(Dictionary<string, string?> settings, Action<HostApplicationBuilder>? configure = null)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Configuration.AddInMemoryCollection(settings);
        builder.AddServiceDefaults();
        configure?.Invoke(builder);
        return builder.Build();
    }

    private sealed class DiscardingExporter : BaseExporter<Metric>
    {
        public override ExportResult Export(in Batch<Metric> batch) => ExportResult.Success;
    }
}
