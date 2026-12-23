#pragma warning disable RS0030 // As in Program.cs, an injected console would only hide what the sample shows.

namespace Meadowlark.Foundation.Actors.Shop;

/// <summary>Works the sales out again from the first event, beside those the shops keep, and compares the two.</summary>
/// <remarks>Static: it holds nothing between runs.</remarks>
internal static class Auditor
{
    /// <param name="node">A node that is not started, and serves nothing else.</param>
    /// <param name="shoppers">How many customers there were.</param>
    /// <param name="time">The clock.</param>
    /// <param name="cancellationToken">Stops the audit.</param>
    public static async Task RunAsync(ActorNode node, int shoppers, TimeProvider time, CancellationToken cancellationToken)
    {
        // A name of its own, so that it starts from nothing each time.
        var again = ItemSalesMessage.Kind.As($"item-sales-audit-{time.GetUtcNow().ToUnixTimeSeconds()}");
        node.Serve(again, OrderEvent.Stream, sku => new ItemSales(sku));
        await node.StartAsync(cancellationToken);

        var started = time.GetTimestamp();
        while (await node.CountUnreadAsync(again, OrderEvent.Stream, cancellationToken) > 0
               || await node.CountUnreadAsync(ItemSalesMessage.Kind, OrderEvent.Stream, cancellationToken) > 0)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(20), time, cancellationToken);
        }

        Console.WriteLine($"Worked out again in {time.GetElapsedTime(started).TotalSeconds:F1} seconds.");
        for (var thing = 0; thing < Customers.ThingsFor(shoppers); thing++)
        {
            var kept = (await node.Get(ItemSalesMessage.Kind, Customers.Thing(thing)).GetSalesAsync(cancellationToken)).Require();
            var anew = (await node.Get(again, Customers.Thing(thing)).GetSalesAsync(cancellationToken)).Require();
            Console.WriteLine($"{Customers.Thing(thing).Code}: {anew.Sold} sold in {anew.Orders} orders, {anew.Cancelled} cancelled: {(kept == anew ? "right" : $"WRONG, as the shops say {kept}")}.");
        }
    }
}
