using Npgsql;
using Testcontainers.PostgreSql;

namespace Meadowlark.Foundation.Persistence.Postgres.Testing;

/// <summary>Represents a Postgres server in a container that creates a fresh database for each test that asks.</summary>
/// <remarks>
/// Start it once per test run, such as from an xUnit assembly fixture, and dispose it when the run ends. It needs
/// Docker, or Podman with its Docker socket.
/// </remarks>
public sealed class PostgresTestServer : IAsyncDisposable
{
    private readonly PostgreSqlContainer _container;
    private int _databases;

    /// <summary>Initializes a new instance of the <see cref="PostgresTestServer"/> class.</summary>
    /// <param name="image">The container image the server runs, such as <c>postgres:18.7</c>.</param>
    public PostgresTestServer(string image)
    {
        _container = new PostgreSqlBuilder(image).Build();
    }

    /// <summary>Starts the container and waits until the server accepts connections.</summary>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public Task StartAsync(CancellationToken cancellationToken) => _container.StartAsync(cancellationToken);

    /// <summary>Creates an empty database.</summary>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task whose result is a connection string for the database, as the server's administrator, with pooling off.</returns>
    /// <remarks>
    /// Pooling is off because Npgsql keeps a pool for each connection string, so a run with a database per test could
    /// exceed the server's connection limit, 100 by default. Do not turn it back on.
    /// </remarks>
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

        return new NpgsqlConnectionStringBuilder(_container.GetConnectionString()) { Database = name, Pooling = false }.ConnectionString;
    }

    /// <summary>Stops and removes the container and every database in it.</summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public ValueTask DisposeAsync() => _container.DisposeAsync();
}
