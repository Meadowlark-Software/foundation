using Xunit;

namespace Meadowlark.Foundation.Persistence.Postgres.Testing;

/// <summary>
/// Provides an xUnit v3 assembly fixture that holds one <see cref="PostgresTestServer"/> for the test assembly's
/// lifetime.
/// </summary>
/// <remarks>
/// Derive a sealed class that names the image, such as
/// <c>public sealed class PostgresServer() : PostgresServerFixture("postgres:18.7");</c>, and declare it with
/// <c>[assembly: AssemblyFixture(typeof(PostgresServer))]</c>. A test class, class fixture, or collection fixture takes
/// it through its constructor. Code that cannot, such as a field initializer, reads <see cref="Current"/>. The server
/// requires Docker, or Podman with its Docker socket.
/// </remarks>
// Abstract because xUnit needs a parameterless constructor, and only the consumer's subclass can name the image.
public abstract class PostgresServerFixture : IAsyncLifetime
{
    // Static and mutable because a field initializer has no other way to reach the assembly's fixture. Only
    // InitializeAsync and DisposeAsync write it.
    private static PostgresServerFixture? _current;

    private readonly PostgresTestServer _server;

    /// <summary>
    /// Initializes a new instance of the <see cref="PostgresServerFixture"/> class whose server has
    /// <see cref="PostgresTestServer.DefaultStartLimit"/> to start.
    /// </summary>
    /// <param name="image">The container image the server runs, of Postgres 15 or later, such as <c>postgres:18.7</c>.</param>
    protected PostgresServerFixture(string image)
        : this(image, PostgresTestServer.DefaultStartLimit)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="PostgresServerFixture"/> class.</summary>
    /// <param name="image">The container image the server runs, of Postgres 15 or later, such as <c>postgres:18.7</c>.</param>
    /// <param name="startLimit">
    /// The time <see cref="InitializeAsync"/> waits for the server, or <see cref="Timeout.InfiniteTimeSpan"/> to wait
    /// indefinitely.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="startLimit"/> is zero or negative, and not <see cref="Timeout.InfiniteTimeSpan"/>.
    /// </exception>
    protected PostgresServerFixture(string image, TimeSpan startLimit)
    {
        _server = new PostgresTestServer(image, startLimit);
    }

    /// <summary>Gets the first fixture started in this process that has not been disposed.</summary>
    /// <exception cref="InvalidOperationException">No fixture is running.</exception>
    /// <remarks>
    /// Use it where a constructor cannot take the fixture, such as for a <see cref="TestDatabase{TContext}"/> created in a
    /// field initializer. An assembly fixture starts before the assembly's first test, so a fixture that a test starts
    /// does not replace it.
    /// </remarks>
    public static PostgresServerFixture Current => Volatile.Read(ref _current) ?? throw new InvalidOperationException(
        "No Postgres server is running. Declare [assembly: AssemblyFixture(typeof(PostgresServer))] with a class derived from PostgresServerFixture.");

    /// <summary>Starts the server and waits until it accepts connections.</summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <exception cref="TimeoutException">
    /// The server did not start within its start limit. The message names the image and says to check that Docker or
    /// Podman is running.
    /// </exception>
    /// <remarks>xUnit calls it before the assembly's first test.</remarks>
    public async ValueTask InitializeAsync()
    {
        await _server.StartAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        Interlocked.CompareExchange(ref _current, this, null);
    }

    /// <inheritdoc cref="PostgresTestServer.CreateDatabaseAsync(CancellationToken)"/>
    public Task<string> CreateDatabaseAsync(CancellationToken cancellationToken) => _server.CreateDatabaseAsync(cancellationToken);

    /// <inheritdoc cref="PostgresTestServer.CreateDatabaseAsync(string, CancellationToken)"/>
    internal Task<string> CreateDatabaseAsync(string template, CancellationToken cancellationToken) =>
        _server.CreateDatabaseAsync(template, cancellationToken);

    /// <summary>Stops and removes the server and every database in it.</summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <remarks>xUnit calls it after the assembly's last test.</remarks>
    public async ValueTask DisposeAsync()
    {
        Interlocked.CompareExchange(ref _current, null, this);
        await _server.DisposeAsync().ConfigureAwait(false);
        GC.SuppressFinalize(this);
    }
}
