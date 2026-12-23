#pragma warning disable RS0030 // As in Program.cs, an injected console would only hide what the sample shows.

namespace Meadowlark.Foundation.Actors.Shop;

/// <summary>Places orders for 20 seconds, then checks that no stock was lost, sold twice or left set aside, and that each sale was counted and restocked once. Kill the shops while it runs.</summary>
/// <remarks>Static: it holds nothing between runs.</remarks>
internal static class Customers
{
    private const int Each = 300;

    public static async Task RunAsync(ActorNode node, int shoppers, TimeProvider time, CancellationToken cancellationToken)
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

        var sold = new Dictionary<Sku, Sales>();
        var cancelled = 0;
        foreach (var order in placed)
        {
            var state = await DoneAsync(node, order, cancellationToken);
            cancelled += state.Phase == Phase.Cancelled ? 1 : 0;
            foreach (var lines in state.Lines.GroupBy(line => line.Sku))
            {
                var before = sold.GetValueOrDefault(lines.Key) ?? new Sales(0, 0, 0);
                sold[lines.Key] = state.Phase == Phase.Confirmed
                    ? before with { Sold = before.Sold + lines.Sum(line => line.Quantity), Orders = before.Orders + 1 }
                    : before with { Cancelled = before.Cancelled + 1 };
            }
        }

        // Each order has replied that it is done, so once these are counted, all are, and asking once is enough. A shop that was
        // killed may be the one that counted, so this waits for the next.
        await Parallel.ForEachAsync(
            placed,
            cancellationToken,
            async (order, stopping) =>
            {
                while (await node.CatchUpAsync(ItemSalesMessage.Kind, OrderEvent.Stream, node.Get(OrderMessage.Kind, order), stopping) is not CatchUpOutcome.CaughtUp)
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(100), time, stopping);
                }
            });

        Console.WriteLine($"Orders: {placed.Count} placed, {cancelled} cancelled.");
        for (var thing = 0; thing < things; thing++)
        {
            // One more came for each order that sold any.
            var expected = sold.GetValueOrDefault(Thing(thing)) ?? new Sales(0, 0, 0);
            var free = Each - expected.Sold + expected.Orders;
            var stock = await UntilAsync(
                () => node.Get(StockMessage.Kind, Thing(thing)).GetStockAsync(cancellationToken),
                stock => stock.Shipped == expected.Sold && stock.Free == free && stock.Reserved.Count == 0,
                time,
                cancellationToken);
            var sales = await UntilAsync(() => node.Get(ItemSalesMessage.Kind, Thing(thing)).GetSalesAsync(cancellationToken), _ => true, time, cancellationToken);
            var isRight = stock.Shipped == expected.Sold && stock.Free == free && stock.Reserved.Count == 0 && sales == expected;
            Console.WriteLine($"{Thing(thing).Code}: {stock.Free} left, {stock.Shipped} shipped, {stock.Reserved.Count} set aside, {sales.Sold} counted as sold: "
                + $"{(isRight ? "right" : $"WRONG, as it should be {free} left and {expected}, not {sales}")}.");
        }
    }

    // As many as keep the shelves from being empty at once.
    public static int ThingsFor(int shoppers) => Math.Max(6, shoppers / 2);

    public static Sku Thing(int index) => new($"thing-{index}");

    private static async Task<List<OrderId>> ShopAsync(ActorNode node, int things, Func<TimeSpan> elapsed, CancellationToken cancellationToken)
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
    private static async Task<OrderSummary> DoneAsync(ActorNode node, OrderId order, CancellationToken cancellationToken)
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

    /// <summary>Asks until the answer is right, for up to 45 seconds, and gives the last.</summary>
    private static async Task<T> UntilAsync<T>(Func<ValueTask<AskOutcome<T>>> ask, Func<T, bool> isRight, TimeProvider time, CancellationToken cancellationToken)
    {
        var started = time.GetTimestamp();
        while (true)
        {
            if (await ask() is AskOutcome<T>.Replied { Value: var answer } && (isRight(answer) || time.GetElapsedTime(started) > TimeSpan.FromSeconds(45)))
            {
                return answer;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(100), time, cancellationToken);
        }
    }
}
