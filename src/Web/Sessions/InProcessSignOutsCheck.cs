using Meadowlark.Foundation.Hosting;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.Web.Sessions;

/// <summary>
/// Logs a warning at startup, outside Development, when sign-outs are kept in the in-process cache, so a sign-out reaches
/// only this instance and is forgotten when it restarts.
/// </summary>
/// <remarks>
/// A warning rather than a failure, since a service run as one instance with short sessions needs no shared cache, and the
/// package cannot tell how many instances run.
/// </remarks>
internal sealed class InProcessSignOutsCheck : IHostedService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly IDistributedCache _cache;
    private readonly IHostEnvironment _environment;
    private readonly ILogger<InProcessSignOutsCheck> _logger;

    public InProcessSignOutsCheck(IServiceScopeFactory scopes, IDistributedCache cache, IHostEnvironment environment, ILogger<InProcessSignOutsCheck> logger)
    {
        _scopes = scopes;
        _cache = cache;
        _environment = environment;
        _logger = logger;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        using var scope = _scopes.CreateScope();
        if (_cache is MemoryDistributedCache
            && !_environment.IsDevelopment()
            && scope.ServiceProvider.GetRequiredService<IPersonSignOuts>() is DistributedCacheSignOuts)
        {
            WebLog.SignOutsInProcess(_logger);
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
