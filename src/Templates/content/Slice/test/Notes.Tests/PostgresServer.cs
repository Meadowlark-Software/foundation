using Meadowlark.Foundation.Persistence.Postgres.Testing;

[assembly: AssemblyFixture(typeof(Meadowlark.Starling.Notes.Tests.PostgresServer))]

namespace Meadowlark.Starling.Notes.Tests;

/// <summary>One Postgres for the whole run, with an empty database for each test that asks.</summary>
public sealed class PostgresServer : IAsyncLifetime
{
    private readonly PostgresTestServer _server = new("postgres:18.6");

    public async ValueTask InitializeAsync() => await _server.StartAsync(TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() => _server.DisposeAsync();

    public Task<string> CreateDatabaseAsync(CancellationToken cancellationToken) => _server.CreateDatabaseAsync(cancellationToken);
}
