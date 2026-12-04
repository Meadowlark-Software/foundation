using Npgsql;

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

public sealed class PostgresTestServerTests
{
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

    private static async Task<object?> ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(Token);
        await using var command = new NpgsqlCommand(sql, connection);
        return await command.ExecuteScalarAsync(Token);
    }
}
