using Meadowlark.Foundation.Hosting;
using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

public sealed class JobLockTests
{
    private const string Sweeper = "market-sweeper";
    private const string Roller = "daily-rollup";
    private const string JobsConnection = "jobs-db";

    private readonly PostgresServer _server;

    public JobLockTests(PostgresServer server)
    {
        _server = server;
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AJobIsHeldByOneProcessAtATimeAndOtherJobsAreNot()
    {
        var database = new JobLockConnection(await _server.CreateDatabaseAsync(Token));
        var (first, second) = (new PostgresJobLock(database), new PostgresJobLock(database));

        await using var firstLease = await first.TryTakeAsync(Sweeper, Token);
        var refused = await second.TryTakeAsync(Sweeper, Token);
        await using var otherJob = await second.TryTakeAsync(Roller, Token);

        Assert.NotNull(firstLease);
        Assert.Null(refused);
        Assert.NotNull(otherJob);
        Assert.True(await firstLease.IsHeldAsync(Token));
    }

    [Fact]
    public async Task AJobLetGoCanBeTakenByAnotherProcess()
    {
        var database = new JobLockConnection(await _server.CreateDatabaseAsync(Token));
        var (first, second) = (new PostgresJobLock(database), new PostgresJobLock(database));
        var firstLease = await first.TryTakeAsync(Sweeper, Token);
        Assert.NotNull(firstLease);

        await firstLease.DisposeAsync();
        await using var secondLease = await second.TryTakeAsync(Sweeper, Token);

        Assert.NotNull(secondLease);
    }

    [Fact]
    public async Task ALeaseWhoseSessionEndsIsLostAndTheJobCanBeTakenAgain()
    {
        var connectionString = await _server.CreateDatabaseAsync(Token);
        var database = new JobLockConnection(connectionString);
        var (first, second) = (new PostgresJobLock(database), new PostgresJobLock(database));
        await using var firstLease = await first.TryTakeAsync(Sweeper, Token);
        Assert.NotNull(firstLease);

        await EndSessionsHoldingAdvisoryLocksAsync(connectionString);

        Assert.False(await firstLease.IsHeldAsync(Token));
        await using var secondLease = await second.TryTakeAsync(Sweeper, Token);
        Assert.NotNull(secondLease);
    }

    [Fact]
    public async Task TheRegistrationReplacesTheLockThatGrantsEveryJob()
    {
        var builder = TestHosts.Builder("Host=unused", new() { [$"ConnectionStrings:{JobsConnection}"] = "Host=unused" });

        builder.AddPostgresJobLock(JobsConnection);
        using var host = builder.Build();

        Assert.IsType<PostgresJobLock>(host.Services.GetRequiredService<IJobLock>());
    }

    [Fact]
    public void AMissingConnectionStringIsRefusedByName()
    {
        var builder = TestHosts.Builder("Host=unused");

        var error = Assert.Throws<InvalidOperationException>(() => builder.AddPostgresJobLock(JobsConnection));

        Assert.Equal($"No connection string named {JobsConnection} is set for the job lock; expected ConnectionStrings:{JobsConnection}.", error.Message);
    }

    // Stands in for a process that dies or is cut off: Postgres ends its session, and the session's locks go with it.
    private static async Task EndSessionsHoldingAdvisoryLocksAsync(string connectionString)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(Token);
        await using var command = new NpgsqlCommand(
            """
            SELECT pg_terminate_backend(pid) FROM pg_locks
            WHERE locktype = 'advisory' AND granted AND database = (SELECT oid FROM pg_database WHERE datname = current_database())
            """,
            connection);
        await command.ExecuteNonQueryAsync(Token);
    }
}
