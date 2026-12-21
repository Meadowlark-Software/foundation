using Meadowlark.Foundation.Persistence.Postgres.Testing;
using Npgsql;

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

public sealed class PostgresTestServerTests
{
    private const int MaxPolls = 50;
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(100);

    private readonly PostgresServer _server;

    public PostgresTestServerTests(PostgresServer server)
    {
        _server = server;
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task EachDatabaseIsEmptyAndItsOwn()
    {
        var first = await _server.CreateDatabaseAsync(Token);
        var second = await _server.CreateDatabaseAsync(Token);
        await ExecuteAsync(first, "CREATE TABLE marker (id int)");

        Assert.NotEqual(new NpgsqlConnectionStringBuilder(first).Database, new NpgsqlConnectionStringBuilder(second).Database);
        Assert.Equal(0L, await ExecuteAsync(second, "SELECT count(*) FROM information_schema.tables WHERE table_name = 'marker'"));
    }

    [Fact]
    public async Task AClosedConnectionLeavesNoIdleConnectionOnTheServer()
    {
        var used = await _server.CreateDatabaseAsync(Token);
        var observer = await _server.CreateDatabaseAsync(Token);
        await ExecuteAsync(used, "SELECT 1");

        var database = new NpgsqlConnectionStringBuilder(used).Database;
        var count = $"SELECT count(*) FROM pg_stat_activity WHERE datname = '{database}'";

        // A closed connection's backend exits a moment after the client goes, so wait for it; a pooled one never would.
        var connections = await ExecuteAsync(observer, count);
        for (var attempt = 0; attempt < MaxPolls && !Equals(connections, 0L); attempt++)
        {
            await Task.Delay(PollInterval, TimeProvider.System, Token);
            connections = await ExecuteAsync(observer, count);
        }

        Assert.Equal(0L, connections);
    }

    [Fact]
    public async Task AServerThatHasNotStartedWithinItsLimitSaysWhatToCheck()
    {
        await using var server = new PostgresTestServer(PostgresServer.Image, TimeSpan.FromMilliseconds(1));

        var failure = await Assert.ThrowsAsync<TimeoutException>(() => server.StartAsync(Token));

        Assert.Equal(
            $"The Postgres container ({PostgresServer.Image}) had not started after 0.001 seconds; check that Docker or Podman is running, " +
            "or pass a longer start limit to the PostgresTestServer or PostgresServerFixture constructor if the image is still being pulled.",
            failure.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void AStartLimitMustBePositive(int seconds)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PostgresTestServer(PostgresServer.Image, TimeSpan.FromSeconds(seconds)));
    }

    private static async Task<object?> ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(Token);
        await using var command = new NpgsqlCommand(sql, connection);
        return await command.ExecuteScalarAsync(Token);
    }
}
