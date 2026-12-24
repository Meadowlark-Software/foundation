using System.Globalization;
using DotNet.Testcontainers.Builders;
using Npgsql;
using Testcontainers.PostgreSql;

namespace Meadowlark.Foundation.Persistence.Postgres.Testing;

/// <summary>Represents a Postgres server in a container that creates an empty database on request.</summary>
/// <remarks>
/// Start it once per test run, such as from an xUnit assembly fixture, and dispose it when the run ends. It requires
/// Docker, or Podman with its Docker socket.
/// </remarks>
public sealed class PostgresTestServer : IAsyncDisposable
{
    private static readonly TimeSpan CleanupLimit = TimeSpan.FromSeconds(30);

    // Testcontainers' own wait asks once a second, which is about as long as the server takes to start.
    private static readonly TimeSpan ReadinessInterval = TimeSpan.FromMilliseconds(100);

    private readonly string _image;
    private readonly TimeSpan _startLimit;
    private readonly PostgreSqlContainer _container;
    private int _databases;

    /// <summary>
    /// Initializes a new instance of the <see cref="PostgresTestServer"/> class that has <see cref="DefaultStartLimit"/>
    /// to start.
    /// </summary>
    /// <param name="image">The container image the server runs, of Postgres 15 or later, such as <c>postgres:18.7</c>.</param>
    public PostgresTestServer(string image)
        : this(image, DefaultStartLimit)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="PostgresTestServer"/> class.</summary>
    /// <param name="image">The container image the server runs, of Postgres 15 or later, such as <c>postgres:18.7</c>.</param>
    /// <param name="startLimit">
    /// The time <see cref="StartAsync(CancellationToken)"/> waits for the server, or <see cref="Timeout.InfiniteTimeSpan"/>
    /// to wait indefinitely.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="startLimit"/> is zero or negative, and not <see cref="Timeout.InfiniteTimeSpan"/>.
    /// </exception>
    public PostgresTestServer(string image, TimeSpan startLimit)
    {
        if (startLimit != Timeout.InfiniteTimeSpan)
        {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(startLimit, TimeSpan.Zero);
        }

        _image = image;
        _startLimit = startLimit;
        _container = new PostgreSqlBuilder(image)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilCommandIsCompleted(
                ["pg_isready", "--host", "localhost", "--username", PostgreSqlBuilder.DefaultUsername],
                wait => wait.WithInterval(ReadinessInterval)))
            .Build();
    }

    /// <summary>Gets the default start limit, which is five minutes.</summary>
    /// <remarks>
    /// The limit allows for a loaded machine and a first pull of the image, so usually only a server that cannot start
    /// reaches it, such as when Docker is not running.
    /// </remarks>
    public static TimeSpan DefaultStartLimit { get; } = TimeSpan.FromMinutes(5);

    /// <summary>Starts the container and waits until the server accepts connections.</summary>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <exception cref="TimeoutException">
    /// The server did not start within the start limit. The container is removed. The message names the image, says to
    /// check that Docker or Podman is running, and says how to wait longer, such as for a first pull of the image.
    /// </exception>
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var start = _container.StartAsync(stop.Token);
        try
        {
            // The token is not enough: when the container runtime is not running, the start can wait on a socket that
            // ignores cancellation.
            await start.WaitAsync(_startLimit, TimeProvider.System, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException e) when (!start.IsCompleted)
        {
            await stop.CancelAsync().ConfigureAwait(false);
            await RemoveAfterTimeoutAsync(start).ConfigureAwait(false);
            throw new TimeoutException(
                $"The Postgres container ({_image}) did not start within {Describe(_startLimit)}. Check that Docker or Podman is running, " +
                "or pass a longer start limit to the PostgresTestServer or PostgresServerFixture constructor if the image is still being pulled.",
                e);
        }
    }

    /// <summary>Creates an empty database.</summary>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task whose result is a connection string for the database, as the server's administrator, with pooling off.</returns>
    /// <remarks>
    /// Pooling is off because Npgsql keeps a pool for each connection string, so a run with a database per test could
    /// exceed the server's connection limit, 100 by default. Do not turn it back on.
    /// </remarks>
    public Task<string> CreateDatabaseAsync(CancellationToken cancellationToken) => CreateAsync("", cancellationToken);

    /// <summary>Creates a copy of a database on the server.</summary>
    /// <param name="template">The name of the database to copy, which nothing may be connected to.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task whose result is a connection string for the copy, as the server's administrator, with pooling off.</returns>
    internal Task<string> CreateDatabaseAsync(string template, CancellationToken cancellationToken) =>
        CreateAsync($" TEMPLATE {template}", cancellationToken);

    /// <summary>Stops and removes the container and every database in it.</summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public ValueTask DisposeAsync() => _container.DisposeAsync();

    private async Task<string> CreateAsync(string source, CancellationToken cancellationToken)
    {
        var name = $"test_{Interlocked.Increment(ref _databases)}";
        var connection = new NpgsqlConnection(_container.GetConnectionString());
        await using (connection.ConfigureAwait(false))
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            // By default the server also logs every block of the copy, which only a server that must survive a crash needs.
            var command = new NpgsqlCommand($"CREATE DATABASE {name}{source} STRATEGY FILE_COPY", connection);
            await using (command.ConfigureAwait(false))
            {
                await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            }
        }

        return new NpgsqlConnectionStringBuilder(_container.GetConnectionString()) { Database = name, Pooling = false }.ConnectionString;
    }

    // Removes whatever the canceled start created, because the resource reaper that would remove it may not be running,
    // as under Podman. Each wait is bounded, in case the container runtime does not respond.
    private async Task RemoveAfterTimeoutAsync(Task start)
    {
        try
        {
            await start.WaitAsync(CleanupLimit, TimeProvider.System, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // The start was canceled, so any outcome is expected. The caller reports the timeout.
        }

        try
        {
            await _container.DisposeAsync().AsTask().WaitAsync(CleanupLimit, TimeProvider.System, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // Removal is best effort. The caller reports the timeout.
        }
    }

    private static string Describe(TimeSpan limit) =>
        limit >= TimeSpan.FromMinutes(1) ? Describe(limit.TotalMinutes, "minute") : Describe(limit.TotalSeconds, "second");

    private static string Describe(double amount, string unit) =>
        string.Create(CultureInfo.InvariantCulture, $"{amount:0.###} {unit}{(amount == 1 ? "" : "s")}");
}
