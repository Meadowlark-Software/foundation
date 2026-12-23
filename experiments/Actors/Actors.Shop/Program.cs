using Meadowlark.Foundation.Actors;
using Meadowlark.Foundation.Actors.Nats;
using Meadowlark.Foundation.Actors.Shop;
using NATS.Client.Core;
using NATS.Client.KeyValueStore;

#pragma warning disable RS0030 // As in the other sample, an injected console would only hide what this shows.

// Run "shop-1", "shop-2" and any others in a process each, then "customers" in one more, and "auditor" after that. The server's address may follow
// the name, and after that how many customers there are, or for how many seconds a shop keeps an order that is done.
var name = args is [var given, ..] ? given : "customers";
var url = args is [_, var server, ..] ? server : "nats://localhost:4222";
int? number = args is [_, _, var third] ? int.Parse(third, System.Globalization.CultureInfo.InvariantCulture) : null;
var cancellationToken = CancellationToken.None;
var stop = new TaskCompletionSource();

await using var nats = new NatsConnection(new NatsOpts { Url = url });
var store = await NatsActorStore.OpenAsync(nats, new NatsKVConfig("shop"), cancellationToken);
var options = new ActorNodeOptions
{
    Name = name,
    Events = new NatsEventLog(nats, "shop"),
    ActorFailed = (actor, error) => Console.WriteLine($"{actor} failed: {error.Message}"),
    Replaced = () =>
    {
        Console.WriteLine($"Another process is {name} now.");
        stop.TrySetResult();
    },
};
await using var node = new ActorNode(options, new NatsActorTransport(nats), TimeProvider.System, store);

if (name == "customers")
{
    await node.StartAsync(cancellationToken);
    await Customers.RunAsync(node, number ?? 8, TimeProvider.System, cancellationToken);
    return;
}

if (name == "auditor")
{
    await Auditor.RunAsync(node, number ?? 8, TimeProvider.System, cancellationToken);
    return;
}

var keptFor = TimeSpan.FromSeconds(number ?? 3600);
var payments = new SimulatedPayments(Random.Shared, TimeProvider.System);
node.Serve(OrderMessage.Kind, id => new Order(node, id, keptFor));
node.Serve(StockMessage.Kind, _ => new Stock());
node.Serve(PaymentMessage.Kind, id => new Payment(id, payments), new SpawnOptions { IdleTimeout = TimeSpan.FromMinutes(1) });
node.Serve(ItemSalesMessage.Kind, OrderEvent.Stream, sku => new ItemSales(sku));
node.Serve(SupplierMessage.Kind, OrderEvent.Stream, sku => new Supplier(node, sku));
await node.StartAsync(cancellationToken);

Console.WriteLine($"{name} is open. Press Ctrl+C to stop.");
Console.CancelKeyPress += (_, pressed) =>
{
    pressed.Cancel = true;
    stop.TrySetResult();
};
await stop.Task;
