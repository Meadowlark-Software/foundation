using Xunit;

namespace Meadowlark.Foundation.Persistence.Postgres.Testing;

/// <summary>
/// An xUnit v3 assembly fixture holding one <see cref="PostgresTestServer"/>, started before the assembly's first test and
/// removed after its last, with a fresh database for each test that asks.
/// </summary>
/// <remarks>
/// xUnit creates an assembly fixture through a parameterless constructor, so a test assembly derives a sealed class that
/// names its image, such as <c>public sealed class PostgresServer() : PostgresServerFixture("postgres:18.6");</c>, and
/// declares it with <c>[assembly: AssemblyFixture(typeof(PostgresServer))]</c>. A test class, class fixture or collection
/// fixture then takes that class through its constructor.
/// </remarks>
// Abstract because xUnit needs a parameterless constructor, and only the consumer's subclass can name the image.
public abstract class PostgresServerFixture : IAsyncLifetime
{
    private readonly PostgresTestServer _server;

    /// <summary>Creates the fixture, whose server runs <paramref name="image"/>, such as <c>postgres:18.6</c>.</summary>
    protected PostgresServerFixture(string image)
    {
        _server = new PostgresTestServer(image);
    }

    /// <summary>Starts the server and waits until it accepts connections; xUnit calls it before the assembly's first test.</summary>
    public async ValueTask InitializeAsync() => await _server.StartAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);

    /// <inheritdoc cref="PostgresTestServer.CreateDatabaseAsync(CancellationToken)"/>
    public Task<string> CreateDatabaseAsync(CancellationToken cancellationToken) => _server.CreateDatabaseAsync(cancellationToken);

    /// <summary>Stops and removes the server, and every database in it; xUnit calls it after the assembly's last test.</summary>
    public async ValueTask DisposeAsync()
    {
        await _server.DisposeAsync().ConfigureAwait(false);
        GC.SuppressFinalize(this);
    }
}
