using Meadowlark.Foundation.Persistence.Postgres.Testing;
using Npgsql;

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

public sealed class PostgresServerFixtureTests
{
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

    private static async Task<int> SelectOneAsync(string connectionString)
    {
        await using var connection = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(connectionString) { Pooling = false, Timeout = 2 }.ConnectionString);
        await connection.OpenAsync(Token);
        await using var command = new NpgsqlCommand("SELECT 1", connection);
        return (int)(await command.ExecuteScalarAsync(Token))!;
    }

    private sealed class OwnServer() : PostgresServerFixture(PostgresServer.Image);
}
