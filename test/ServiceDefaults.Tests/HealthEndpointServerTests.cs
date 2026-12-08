using System.Net;
using Meadowlark.Foundation.ServiceDefaults.DependencyInjection;
using Meadowlark.Foundation.ServiceDefaults.Health;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.ServiceDefaults.Tests;

public sealed class HealthEndpointServerTests : IAsyncDisposable
{
    // The platform's probes carry the container's address, not the site's name.
    private const string ContainerAddress = "10.0.4.17:8081";

    // The name Aspire.Npgsql gives the check it registers, with no tag of ours.
    private const string IntegrationCheck = "PostgreSql";

    private readonly ServiceProvider _provider;
    private readonly HttpClient _client = new();
    private bool _connectionsHealthy = true;
    private bool _reportsHealthy = true;
    private bool _integrationHealthy = true;
    private HealthEndpointServer? _server;

    public HealthEndpointServerTests()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        // The service excludes the integration's check before the integration registers it.
        services.AddHealthChecks().ExcludeFromReadiness(IntegrationCheck);
        services.AddHealthChecks()
            .AddCheck("self", () => HealthCheckResult.Healthy(), [HealthEndpoints.LiveTag])
            .AddCheck("database", () => _connectionsHealthy ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy("postgres-host refused the connection"))
            .AddCheck("reports", () => _reportsHealthy ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy("reports-host refused the connection"), [HealthEndpoints.NotForReadinessTag]);
        services.AddHealthChecks()
            .AddCheck(IntegrationCheck, () => _integrationHealthy ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy("postgres-host refused the connection"));
        _provider = services.BuildServiceProvider();
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync()
    {
        if (_server is not null)
        {
            await _server.StopAsync(CancellationToken.None);
            await _server.DisposeAsync();
        }

        _client.Dispose();
        await _provider.DisposeAsync();
    }

    [Fact]
    public async Task ItIsAliveWhileItsConnectionsAreDown()
    {
        _connectionsHealthy = false;
        _reportsHealthy = false;
        _integrationHealthy = false;
        await StartAsync(port: 0);

        var (status, body) = await GetAsync(HealthEndpoints.LivePath);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("Healthy", body);
    }

    [Fact]
    public async Task ItIsReadyWhileACheckTaggedNotForReadinessFails()
    {
        _reportsHealthy = false;
        await StartAsync(port: 0);

        var (status, body) = await GetAsync(HealthEndpoints.ReadyPath);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("Healthy", body);
    }

    [Fact]
    public async Task ItIsReadyWhileACheckAnotherPackageRegisteredAndTheServiceExcludedFails()
    {
        _integrationHealthy = false;
        await StartAsync(port: 0);

        var (status, body) = await GetAsync(HealthEndpoints.ReadyPath);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("Healthy", body);
    }

    [Fact]
    public async Task ItIsReadyOnlyWhenEveryCheckThatCountsPasses()
    {
        await StartAsync(port: 0);
        Assert.Equal(HttpStatusCode.OK, (await GetAsync(HealthEndpoints.ReadyPath)).Status);

        _connectionsHealthy = false;
        var (status, body) = await GetAsync(HealthEndpoints.ReadyPath);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, status);
        // Only the word, never which check failed or why.
        Assert.Equal("Unhealthy", body);
    }

    [Fact]
    public async Task ItAnswersNothingElse()
    {
        await StartAsync(port: 0);

        Assert.Equal(HttpStatusCode.NotFound, (await GetAsync("/")).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await GetAsync("/api/profile")).Status);
    }

    [Fact]
    public async Task ItDoesNotListenWithoutAPort()
    {
        var server = await StartAsync(port: null);

        Assert.Null(server.ListeningPort);
    }

    private async Task<HealthEndpointServer> StartAsync(int? port)
    {
        _server = new HealthEndpointServer(
            Options.Create(new HealthEndpointSettings { Port = port }),
            _provider.GetRequiredService<HealthCheckService>(),
            _provider.GetRequiredService<ILoggerFactory>());
        await _server.StartAsync(Token);
        return _server;
    }

    private async Task<(HttpStatusCode Status, string Body)> GetAsync(string path)
    {
        var port = _server?.ListeningPort ?? throw new InvalidOperationException("The server is not listening.");
        using var request = new HttpRequestMessage(HttpMethod.Get, $"http://localhost:{port}{path}");
        request.Headers.Host = ContainerAddress;
        using var response = await _client.SendAsync(request, Token);
        return (response.StatusCode, await response.Content.ReadAsStringAsync(Token));
    }
}
