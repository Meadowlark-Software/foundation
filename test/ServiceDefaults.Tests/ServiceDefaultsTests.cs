using System.Net;
using Meadowlark.Foundation.ServiceDefaults.DependencyInjection;
using Meadowlark.Foundation.ServiceDefaults.Health;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using OpenTelemetry.Exporter;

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

    [Theory]
    [InlineData("70000")]
    [InlineData("-1")]
    public async Task AHealthPortThatIsNotOneStopsTheHostFromStartingAndIsNamed(string port)
    {
        using var host = Build(new() { [PortSetting] = port });

        var error = await Assert.ThrowsAsync<OptionsValidationException>(() => host.StartAsync(Token));

        Assert.Contains($"Health:Port is {port}; expected a port from 0 to 65535", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TelemetryIsExportedOverOtlpOnlyWhenAnEndpointIsSet()
    {
        using var without = Build([]);
        using var with = Build(new() { [ServiceDefaultsHostApplicationBuilderExtensions.OtlpEndpointVariable] = OtlpEndpoint });

        Assert.Equal(OtlpEndpoint, with.Services.GetRequiredService<IOptionsMonitor<OtlpExporterOptions>>().Get("OtlpLogging").Endpoint.ToString().TrimEnd('/'));
        Assert.DoesNotContain(without.Services.GetServices<IConfigureOptions<OtlpExporterOptions>>(), _ => true);
    }

    private static IHost Build(Dictionary<string, string?> settings)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Configuration.AddInMemoryCollection(settings);
        builder.AddServiceDefaults();
        return builder.Build();
    }
}
