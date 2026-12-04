using Npgsql;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(Meadowlark.Foundation.Persistence.Postgres.Tests.PostgresServer))]

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

/// <summary>One Postgres server for the test run, in a container, with a fresh database for each test that asks.</summary>
public sealed class PostgresServer : IAsyncLifetime
{
    private const string Image = "postgres:18.6";

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder(Image).Build();
    private int _databases;

    public async ValueTask InitializeAsync() => await _container.StartAsync();

    public async ValueTask DisposeAsync() => await _container.DisposeAsync();

    /// <summary>Creates an empty database and returns a connection string for it, as the server's administrator.</summary>
    public async Task<string> CreateDatabaseAsync(CancellationToken cancellationToken)
    {
        var name = $"test_{Interlocked.Increment(ref _databases)}";
        await using (var connection = new NpgsqlConnection(_container.GetConnectionString()))
        {
            await connection.OpenAsync(cancellationToken);
            await using var command = new NpgsqlCommand($"CREATE DATABASE {name}", connection);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        return new NpgsqlConnectionStringBuilder(_container.GetConnectionString()) { Database = name }.ConnectionString;
    }
}
