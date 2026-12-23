using System.Collections.Concurrent;

namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>A node that serves purses, and can be started again on the same store.</summary>
internal sealed class Purses : IAsyncDisposable
{
    public const string Path = "/purses/p";
    private const string Name = "purses";

    private readonly InMemoryNetwork _network = new();
    private ActorNode? _node;

    public InMemoryStore Store { get; } = new();

    public ConcurrentQueue<Exception> Failed { get; } = [];

    /// <summary>Starts the node, in place of the one before.</summary>
    /// <returns>Its one purse.</returns>
    public async Task<IActorRef<PurseMessage>> StartAsync(SpawnOptions? options = null)
    {
        await DisposeAsync();
        _node = new ActorNode(
            new ActorNodeOptions { Name = Name, ActorFailed = (_, error) => Failed.Enqueue(error) },
            new RendezvousPlacement(new Dictionary<string, IReadOnlyList<string>> { ["purses"] = [Name] }),
            _network,
            TimeProvider.System,
            Store);
        _node.Serve(PurseMessage.Kind, _ => new Purse(), options);
        await _node.StartAsync(TestContext.Current.CancellationToken);
        return _node.Get(PurseMessage.Kind, "p");
    }

    public async ValueTask DisposeAsync()
    {
        if (_node is not null)
        {
            await _node.DisposeAsync();
        }
    }
}
