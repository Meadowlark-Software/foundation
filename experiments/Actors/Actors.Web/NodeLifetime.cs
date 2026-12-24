using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.Actors.Web;

/// <summary>Runs the app's node from before anything else in the app starts until after all of it has stopped.</summary>
internal sealed class NodeLifetime : IHostedLifecycleService
{
    private readonly ActorNode _node;
    private readonly IEnumerable<ServedActors> _served;
    private readonly IServiceProvider _services;

    public NodeLifetime(ActorNode node, IEnumerable<ServedActors> served, IServiceProvider services)
    {
        _node = node;
        _served = served;
        _services = services;
    }

    public async Task StartingAsync(CancellationToken cancellationToken)
    {
        // Not as the node is made, as what an actor is given may itself need the node.
        foreach (var each in _served)
        {
            each.Serve(_node, _services);
        }

        await _node.StartAsync(cancellationToken).ConfigureAwait(false);
    }

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StartedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public async Task StoppedAsync(CancellationToken cancellationToken) => await _node.DisposeAsync().ConfigureAwait(false);
}
