using Meadowlark.Foundation.Persistence.Postgres.Testing;
using Npgsql;

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

public sealed class PostgresServerFixtureTests
{
    private readonly PostgresServer _server;

    public PostgresServerFixtureTests(PostgresServer server)
    {
        _server = server;
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AFixtureServesDatabasesFromInitializeUntilDispose()
    {
        var fixture = new OwnServer();
        await fixture.InitializeAsync();
        string connectionString;
        try
        {
            connectionString = await fixture.CreateDatabaseAsync(Token);
            Assert.Equal(1, await SelectOneAsync(connectionString));
        }
        finally
        {
            await fixture.DisposeAsync();
        }

        await Assert.ThrowsAnyAsync<NpgsqlException>(() => SelectOneAsync(connectionString));
    }

    [Fact]
    public void TheCurrentFixtureIsTheAssemblys()
    {
        Assert.Same(_server, PostgresServerFixture.Current);
    }

    [Fact]
    public async Task AFixtureATestStartsDoesNotReplaceTheCurrentOne()
    {
        var fixture = new OwnServer();
        await fixture.InitializeAsync();
        try
        {
            Assert.Same(_server, PostgresServerFixture.Current);
        }
        finally
        {
            await fixture.DisposeAsync();
        }

        Assert.Same(_server, PostgresServerFixture.Current);
    }

    private static async Task<int> SelectOneAsync(string connectionString)
    {
        await using var connection = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(connectionString) { Pooling = false, Timeout = 2 }.ConnectionString);
        await connection.OpenAsync(Token);
        await using var command = new NpgsqlCommand("SELECT 1", connection);
        return (int)(await command.ExecuteScalarAsync(Token))!;
    }

    private sealed class OwnServer() : PostgresServerFixture(PostgresServer.Image);
}
