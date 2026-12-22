using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.Jobs;

/// <summary>Represents the hosted service that runs an <see cref="IRunOnceJob"/> in its own scope, and then stops the host.</summary>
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

        // Reached only if the job succeeds. If it fails, the exception propagates, and the host logs it, stops, and rethrows it.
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
