using Meadowlark.Foundation.Actors.Nats.Tests;
using Testcontainers.Nats;

[assembly: AssemblyFixture(typeof(NatsServer))]

namespace Meadowlark.Foundation.Actors.Nats.Tests;

/// <summary>A NATS server with JetStream, in a container, for the whole run.</summary>
public sealed class NatsServer : IAsyncLifetime
{
    private readonly NatsContainer _container = new NatsBuilder("nats:2.12.15-alpine").Build();

    public string Url => _container.GetConnectionString();

    public async ValueTask InitializeAsync() => await _container.StartAsync(TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() => _container.DisposeAsync();
}
