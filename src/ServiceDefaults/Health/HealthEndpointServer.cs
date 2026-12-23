using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.ServiceDefaults.Health;

/// <summary>
/// Represents a server that answers health probes on a separate port, outside the service's own pipeline.
/// </summary>
/// <remarks>
/// The server is separate because probes send the container's address as the Host, which the service's host filtering
/// would refuse, and because a worker that serves no HTTP needs probes too. Readiness checks open connections that the
/// internet must not be able to trigger, so never expose the port to the ingress.
/// </remarks>
internal sealed class HealthEndpointServer : IHostedService, IAsyncDisposable
{
    private readonly HealthEndpointSettings _settings;
    private readonly HealthCheckService _checks;
    private readonly ILoggerFactory _loggerFactory;
    private WebApplication? _server;

    public HealthEndpointServer(HealthEndpointSettings settings, HealthCheckService checks, ILoggerFactory loggerFactory)
    {
        _settings = settings;
        _checks = checks;
        _loggerFactory = loggerFactory;
    }

    /// <summary>Gets the port the server listens on, or <see langword="null"/> if it has not started. If the setting is 0, this is the assigned port.</summary>
    public int? ListeningPort { get; private set; }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (_settings.Port is not { } port)
        {
            return;
        }

        // An empty builder reads no configuration and adds nothing of its own, such as host filtering or other
        // addresses, so the server answers only the probes. It shares the process's checks and logging.
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        builder.WebHost.UseKestrelCore().ConfigureKestrel(kestrel =>
        {
            kestrel.AddServerHeader = false;
            kestrel.ListenAnyIP(port);
        });
        builder.Services.AddSingleton(_loggerFactory);
        builder.Services.AddLogging();
        builder.Services.AddSingleton(_checks);

        var server = builder.Build();
        server.UseHealthChecks(HealthEndpoints.LivePath, new HealthCheckOptions { Predicate = check => check.Tags.Contains(HealthEndpoints.LiveTag) });
        server.UseHealthChecks(HealthEndpoints.ReadyPath, new HealthCheckOptions { Predicate = check => !check.Tags.Contains(HealthEndpoints.NotForReadinessTag) });

        await server.StartAsync(cancellationToken);
        _server = server;
        ListeningPort = port != 0 ? port : server.Urls.Select(url => new Uri(url).Port).First();
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_server is not null)
        {
            await _server.StopAsync(cancellationToken);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_server is not null)
        {
            await _server.DisposeAsync();
            _server = null;
        }
    }
}
