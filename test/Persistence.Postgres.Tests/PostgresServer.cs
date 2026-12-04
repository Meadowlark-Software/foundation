using Meadowlark.Foundation.Persistence.Postgres.Testing;

[assembly: AssemblyFixture(typeof(Meadowlark.Foundation.Persistence.Postgres.Tests.PostgresServer))]

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

/// <summary>One Postgres server for the test run, with a fresh database for each test that asks.</summary>
public sealed class PostgresServer : IAsyncLifetime
{
    private const string Image = "postgres:18.6";

    private readonly PostgresTestServer _server = new(Image);

    public async ValueTask InitializeAsync() => await _server.StartAsync(TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() => _server.DisposeAsync();

    public Task<string> CreateDatabaseAsync(CancellationToken cancellationToken) => _server.CreateDatabaseAsync(cancellationToken);
}
