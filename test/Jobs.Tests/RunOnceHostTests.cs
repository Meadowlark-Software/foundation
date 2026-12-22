using Microsoft.Extensions.Hosting;
using NSubstitute;

namespace Meadowlark.Foundation.Jobs.Tests;

public sealed class RunOnceHostTests
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private readonly IHostApplicationLifetime _lifetime = Substitute.For<IHostApplicationLifetime>();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task TheJobRunsOnceInAScopeAndThenStopsTheHost()
    {
        var job = new Job();
        var scopes = new TestScopes(job);

        await Run(new RunOnceHost<Job>(scopes, _lifetime, new JobTelemetry()));

        Assert.Equal(1, job.Runs);
        Assert.Equal((1, 1), (scopes.Created, scopes.Disposed));
        _lifetime.Received(1).StopApplication();
    }

    [Fact]
    public async Task AFailureIsLeftToTheHostSoTheProcessExitsWithAnError()
    {
        var job = new Job { Failure = new InvalidOperationException("migration failed") };
        var host = new RunOnceHost<Job>(new TestScopes(job), _lifetime, new JobTelemetry());

        await Assert.ThrowsAsync<InvalidOperationException>(() => Run(host));

        _lifetime.DidNotReceive().StopApplication();
    }

    private static async Task Run(RunOnceHost<Job> host)
    {
        await host.StartAsync(Token);
        // StartAsync has started ExecuteAsync, so its task is set.
        await host.ExecuteTask!.WaitAsync(Patience, TimeProvider.System, Token);
    }

    internal sealed class OtherJob : IRunOnceJob
    {
        public Task RunAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    internal sealed class Job : IRunOnceJob
    {
        public int Runs { get; private set; }

        public Exception? Failure { get; init; }

        public Task RunAsync(CancellationToken cancellationToken)
        {
            Runs++;
            return Failure is null ? Task.CompletedTask : Task.FromException(Failure);
        }
    }
}
