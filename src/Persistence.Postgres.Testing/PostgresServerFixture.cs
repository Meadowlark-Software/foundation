using Xunit;

namespace Meadowlark.Foundation.Persistence.Postgres.Testing;

/// <summary>
/// Provides an xUnit v3 assembly fixture that holds one <see cref="PostgresTestServer"/> for the test assembly's
/// lifetime.
/// </summary>
/// <remarks>
/// Derive a sealed class that names the image, such as
/// <c>public sealed class PostgresServer() : PostgresServerFixture("postgres:18.7");</c>, and declare it with
/// <c>[assembly: AssemblyFixture(typeof(PostgresServer))]</c>. A test class, class fixture, or collection fixture then
/// takes it through its constructor. It needs Docker, or Podman with its Docker socket.
/// </remarks>
// Abstract because xUnit needs a parameterless constructor, and only the consumer's subclass can name the image.
public abstract class PostgresServerFixture : IAsyncLifetime
{
    private readonly PostgresTestServer _server;

    /// <summary>Initializes a new instance of the <see cref="PostgresServerFixture"/> class.</summary>
    /// <param name="image">The container image the server runs, such as <c>postgres:18.7</c>.</param>
    protected PostgresServerFixture(string image)
    {
        _server = new PostgresTestServer(image);
    }

    /// <summary>Starts the server and waits until it accepts connections.</summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <remarks>xUnit calls it before the assembly's first test.</remarks>
    public async ValueTask InitializeAsync() => await _server.StartAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);

    /// <inheritdoc cref="PostgresTestServer.CreateDatabaseAsync(CancellationToken)"/>
    public Task<string> CreateDatabaseAsync(CancellationToken cancellationToken) => _server.CreateDatabaseAsync(cancellationToken);

    /// <summary>Stops and removes the server and every database in it.</summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <remarks>xUnit calls it after the assembly's last test.</remarks>
    public async ValueTask DisposeAsync()
    {
        await _server.DisposeAsync().ConfigureAwait(false);
        GC.SuppressFinalize(this);
    }
}
