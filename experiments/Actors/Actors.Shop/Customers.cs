#pragma warning disable RS0030 // As in Program.cs, an injected console would only hide what the sample shows.

namespace Meadowlark.Foundation.Actors.Shop;

/// <summary>Places orders for 20 seconds, then checks that no stock was lost, sold twice or left set aside. Kill the shops while it runs.</summary>
/// <remarks>Static: it holds nothing between runs.</remarks>
internal static class Customers
{
    private const int Each = 400;

    public static async Task RunAsync(IActorNode node, int shoppers, TimeProvider time, CancellationToken cancellationToken)
    {
        var things = ThingsFor(shoppers);

        // Numbered, so one whose answer is lost does not stock the shelves twice.
        for (var thing = 0; thing < things; thing++)
        {
            while (await node.Get(StockMessage.Kind, Thing(thing)).DeliverAsync(new Restock(Each), null, new CommandId("supplier", 1), cancellationToken)
                   is not DeliveryOutcome.Handled)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(100), time, cancellationToken);
            }
        }

        Console.WriteLine("Open.");
        var started = time.GetTimestamp();
        var placed = (await Task.WhenAll(Enumerable.Range(0, shoppers).Select(_ => ShopAsync(node, things, () => time.GetElapsedTime(started), cancellationToken))))
            .SelectMany(orders => orders)
            .ToList();

        var sold = new Dictionary<Sku, int>();
        var cancelled = 0;
        foreach (var order in placed)
        {
            var state = await DoneAsync(node, order, cancellationToken);
            cancelled += state.Phase == Phase.Cancelled ? 1 : 0;
            foreach (var line in state.Phase == Phase.Confirmed ? state.Lines : [])
            {
                sold[line.Sku] = sold.GetValueOrDefault(line.Sku) + line.Quantity;
            }
        }

        Console.WriteLine($"Orders: {placed.Count} placed, {cancelled} cancelled.");
        for (var thing = 0; thing < things; thing++)
        {
            var shipped = sold.GetValueOrDefault(Thing(thing));
            var stock = await StockAsync(node, Thing(thing), shipped, time, cancellationToken);
            var isRight = stock.Shipped == shipped && stock.Free == Each - shipped && stock.Reserved.Count == 0;
            Console.WriteLine($"{Thing(thing).Code}: {stock.Free} left, {stock.Shipped} shipped, {stock.Reserved.Count} set aside: {(isRight ? "right" : $"WRONG, as {shipped} were sold")}.");
        }
    }

    // As many as keep the shelves from being empty at once.
    private static int ThingsFor(int shoppers) => Math.Max(6, shoppers / 2);

    private static Sku Thing(int index) => new($"thing-{index}");

    private static async Task<List<OrderId>> ShopAsync(IActorNode node, int things, Func<TimeSpan> elapsed, CancellationToken cancellationToken)
    {
        var placed = new List<OrderId>();
        while (elapsed() < TimeSpan.FromSeconds(20))
        {
            var order = new OrderId(Guid.NewGuid());
            OrderLine[] lines = [.. Enumerable.Range(0, Random.Shared.Next(1, 4)).Select(_ => new OrderLine(Thing(Random.Shared.Next(things)), Random.Shared.Next(1, 5)))];

            // Safe to repeat, as an order is placed once.
            while (await node.Get(OrderMessage.Kind, order).PlaceAsync(lines, lines.Length * 10m, cancellationToken, TimeSpan.FromSeconds(1))
                   is not AskOutcome<OrderSummary>.Replied)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(100), TimeProvider.System, cancellationToken);
            }

            placed.Add(order);
            await Task.Delay(TimeSpan.FromMilliseconds(Random.Shared.Next(100, 300)), TimeProvider.System, cancellationToken);
        }

        return placed;
    }

    /// <summary>Waits for an order to be done. It asks again only if the ask itself was lost, or took too long.</summary>
    private static async Task<OrderSummary> DoneAsync(IActorNode node, OrderId order, CancellationToken cancellationToken)
    {
        while (true)
        {
            if (await node.Get(OrderMessage.Kind, order).WhenDoneAsync(cancellationToken, TimeSpan.FromSeconds(10)) is AskOutcome<OrderSummary>.Replied { Value: var done })
            {
                return done;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(100), TimeProvider.System, cancellationToken);
        }
    }

    /// <summary>Waits up to 45 seconds for what was shipped or released to arrive, and gives what there is then.</summary>
    private static async Task<StockState> StockAsync(IActorNode node, Sku sku, int shipped, TimeProvider time, CancellationToken cancellationToken)
    {
        var started = time.GetTimestamp();
        while (true)
        {
            if (await node.Get(StockMessage.Kind, sku).GetStockAsync(cancellationToken) is AskOutcome<StockState>.Replied { Value: var stock }
                && ((stock.Shipped == shipped && stock.Reserved.Count == 0) || time.GetElapsedTime(started) > TimeSpan.FromSeconds(45)))
            {
                return stock;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(100), time, cancellationToken);
        }
    }
}
