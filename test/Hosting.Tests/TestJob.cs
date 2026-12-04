using Meadowlark.Foundation.Hosting.Jobs;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Hosting.Tests;

/// <summary>A scheduled job that records what the host asked of it and lets a test wait for a number of passes.</summary>
internal sealed class TestJob : IScheduledJob
{
    public const string JobName = "test";

    private readonly Lock _gate = new();
    private readonly List<(int Count, TaskCompletionSource Done)> _waiting = [];

    public string Name => JobName;

    public string Description => "A job for the tests.";

    public bool Enabled { get; init; } = true;

    public TimeSpan StartDelay { get; init; } = TimeSpan.Zero;

    public TimeSpan RetryAfterFailure => TimeSpan.FromMinutes(7);

    public TimeSpan Hold { get; init; } = TimeSpan.Zero;

    public JobPass Next { get; init; } = JobPass.After(TimeSpan.FromHours(1));

    public Exception? Failure { get; set; }

    public Exception? StartFailure { get; init; }

    public int Passes { get; private set; }

    public int Starts { get; private set; }

    public int Stops { get; private set; }

    public List<string> Steps { get; } = [];

    public List<ScopeMarker> Scopes { get; } = [];

    public CancellationToken StopToken { get; private set; }

    public TimeSpan WaitBeforePass(DateTimeOffset now) => Hold;

    public Task Passed(int count)
    {
        lock (_gate)
        {
            var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            if (Passes >= count)
            {
                done.SetResult();
            }
            else
            {
                _waiting.Add((count, done));
            }

            return done.Task;
        }
    }

    public Task StartAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        Starts++;
        Steps.Add("start");
        return StartFailure is null ? Task.CompletedTask : Task.FromException(StartFailure);
    }

    public Task<JobPass> RunPassAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        Scopes.Add(services.GetRequiredService<ScopeMarker>());
        Steps.Add("pass");
        if (Failure is not null)
        {
            return Task.FromException<JobPass>(Failure);
        }

        lock (_gate)
        {
            Passes++;
            foreach (var waiting in _waiting.Where(w => Passes >= w.Count))
            {
                waiting.Done.TrySetResult();
            }
        }

        return Task.FromResult(Next);
    }

    public Task StopAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        StopToken = cancellationToken;
        Stops++;
        Steps.Add("stop");
        return Task.CompletedTask;
    }
}
