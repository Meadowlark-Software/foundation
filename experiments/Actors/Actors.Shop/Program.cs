using Meadowlark.Foundation.Actors;
using Meadowlark.Foundation.Actors.Nats;
using Meadowlark.Foundation.Actors.Shop;
using NATS.Client.Core;
using NATS.Client.KeyValueStore;

#pragma warning disable RS0030 // As in the other sample, an injected console would only hide what this shows.

// Run "shop-1" and "shop-2" in two processes, then "customers" in a third. The server's address may follow the name,
// and after that how many customers there are.
var name = args is [var given, ..] ? given : "customers";
var url = args is [_, var server, ..] ? server : "nats://localhost:4222";
var shoppers = args is [_, _, var count] ? int.Parse(count, System.Globalization.CultureInfo.InvariantCulture) : 8;
var cancellationToken = CancellationToken.None;
var stop = new TaskCompletionSource();

string[] shops = ["shop-1", "shop-2"];
var placement = new RendezvousPlacement(new Dictionary<string, IReadOnlyList<string>> { ["orders"] = shops, ["stock"] = shops, ["payments"] = shops });
await using var nats = new NatsConnection(new NatsOpts { Url = url });
var store = await NatsActorStore.OpenAsync(nats, new NatsKVConfig("shop"), cancellationToken);
var options = new ActorNodeOptions
{
    Name = name,
    ActorFailed = (actor, error) => Console.WriteLine($"{actor}: {error.Message}"),
    Replaced = () =>
    {
        Console.WriteLine($"Another process is {name} now.");
        stop.TrySetResult();
    },
};
await using var node = new ActorNode(options, placement, new NatsActorTransport(nats), TimeProvider.System, store);

if (name == "customers")
{
    await node.StartAsync(cancellationToken);
    await Customers.RunAsync(node, shoppers, TimeProvider.System, cancellationToken);
    return;
}

var payments = new SimulatedPayments(Random.Shared, TimeProvider.System);
node.Serve(OrderMessage.Kind, id => new Order(node, id));
node.Serve(StockMessage.Kind, _ => new Stock());
node.Serve(PaymentMessage.Kind, id => new Payment(id, payments), new SpawnOptions { IdleTimeout = TimeSpan.FromMinutes(1) });
await node.StartAsync(cancellationToken);

Console.WriteLine($"{name} is open. Press Ctrl+C to stop.");
Console.CancelKeyPress += (_, pressed) =>
{
    pressed.Cancel = true;
    stop.TrySetResult();
};
await stop.Task;
