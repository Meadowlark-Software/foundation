using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.Jobs;

/// <summary>Runs one <see cref="IRunOnceJob"/> in a scope of its own, then stops the host.</summary>
internal sealed class RunOnceHost<TJob> : BackgroundService where TJob : IRunOnceJob
{
    private readonly IServiceScopeFactory _scopes;
    private readonly IHostApplicationLifetime _lifetime;
    private readonly JobTelemetry _telemetry;

    public RunOnceHost(IServiceScopeFactory scopes, IHostApplicationLifetime lifetime, JobTelemetry telemetry)
    {
        _scopes = scopes;
        _lifetime = lifetime;
        _telemetry = telemetry;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await RunAsync(stoppingToken);

        // Only after the work succeeded: a failure propagates instead, which the host logs before it stops and rethrows.
        _lifetime.StopApplication();
    }

    private async Task RunAsync(CancellationToken stoppingToken)
    {
        using var trace = _telemetry.Start(typeof(TJob).Name);
        try
        {
            await using var scope = _scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<TJob>().RunAsync(stoppingToken);
            trace.Succeeded();
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
        {
            trace.Failed(exception);
            throw;
        }
    }
}
