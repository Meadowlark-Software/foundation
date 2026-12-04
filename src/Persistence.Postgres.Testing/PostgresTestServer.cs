using Npgsql;
using Testcontainers.PostgreSql;

namespace Meadowlark.Foundation.Persistence.Postgres.Testing;

/// <summary>
/// One Postgres server in a container, with a fresh database for each test that asks, so tests run against the
/// production engine without sharing data. Start it once per test run, such as from an xUnit assembly fixture.
/// </summary>
public sealed class PostgresTestServer : IAsyncDisposable
{
    private readonly PostgreSqlContainer _container;
    private int _databases;

    /// <summary>Creates the server, which runs <paramref name="image"/>, such as <c>postgres:18.6</c>, once started.</summary>
    public PostgresTestServer(string image)
    {
        _container = new PostgreSqlBuilder(image).Build();
    }

    /// <summary>Starts the container and waits until the server accepts connections.</summary>
    public Task StartAsync(CancellationToken cancellationToken) => _container.StartAsync(cancellationToken);

    /// <summary>Creates an empty database and returns a connection string for it, as the server's administrator.</summary>
    public async Task<string> CreateDatabaseAsync(CancellationToken cancellationToken)
    {
        var name = $"test_{Interlocked.Increment(ref _databases)}";
        var connection = new NpgsqlConnection(_container.GetConnectionString());
        await using (connection.ConfigureAwait(false))
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            var command = new NpgsqlCommand($"CREATE DATABASE {name}", connection);
            await using (command.ConfigureAwait(false))
            {
                await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            }
        }

        return new NpgsqlConnectionStringBuilder(_container.GetConnectionString()) { Database = name }.ConnectionString;
    }

    /// <summary>Stops and removes the container, and every database in it.</summary>
    public ValueTask DisposeAsync() => _container.DisposeAsync();
}
