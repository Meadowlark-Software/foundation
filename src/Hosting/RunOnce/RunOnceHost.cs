using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.Hosting.RunOnce;

/// <summary>Runs one <see cref="IRunOnceJob"/> in a scope of its own, then stops the host.</summary>
internal sealed class RunOnceHost<TJob> : BackgroundService
    where TJob : IRunOnceJob
{
    private readonly IServiceScopeFactory _scopes;
    private readonly IHostApplicationLifetime _lifetime;

    public RunOnceHost(IServiceScopeFactory scopes, IHostApplicationLifetime lifetime)
    {
        _scopes = scopes;
        _lifetime = lifetime;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using (var scope = _scopes.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<TJob>().RunAsync(stoppingToken);
        }

        // Only after the work succeeded: a failure propagates instead, which the host logs before it stops and rethrows.
        _lifetime.StopApplication();
    }
}
