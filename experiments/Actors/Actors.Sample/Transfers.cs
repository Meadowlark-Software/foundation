#pragma warning disable RS0030 // As in Program.cs, an injected console would only hide what the sample shows.

namespace Meadowlark.Foundation.Actors.Sample;

/// <summary>Moves money between accounts at random, then checks that none was made or lost. Kill the banks while it runs.</summary>
/// <remarks>Static: it holds nothing between runs.</remarks>
internal static class Transfers
{
    private const int Accounts = 20;
    private const decimal Each = 100m;

    public static async Task RunAsync(IActorNode node, TimeProvider time, CancellationToken cancellationToken)
    {
        // Numbered, so an account whose answer is lost is not funded twice.
        for (var index = 0; index < Accounts; index++)
        {
            while (await Account(node, index).DeliverAsync(new Deposit(Each), null, new CommandId("funding", 1), cancellationToken)
                   is not DeliveryOutcome.Handled)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(100), time, cancellationToken);
            }
        }

        Console.WriteLine("Funded.");
        var started = time.GetTimestamp();
        var counts = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => MoveAsync(node, () => time.GetElapsedTime(started), cancellationToken)));
        Console.WriteLine($"Transfers: {counts.Sum(count => count.Made)} made, {counts.Sum(count => count.Unknown)} not answered.");

        var expected = Accounts * Each;
        started = time.GetTimestamp();
        decimal total;
        do
        {
            await Task.Delay(TimeSpan.FromSeconds(1), time, cancellationToken);
            total = await TotalAsync(node, cancellationToken);
        }
        while (total != expected && time.GetElapsedTime(started) < TimeSpan.FromSeconds(45));

        Console.WriteLine($"Total: {total} of {expected}.");
    }

    private static IActorRef<AccountMessage> Account(IActorNode node, int index) => node.Get(AccountMessage.Kind, Id(index));

    private static AccountId Id(int index) => new($"transfers-{index}");

    private static async Task<(int Made, int Unknown)> MoveAsync(IActorNode node, Func<TimeSpan> elapsed, CancellationToken cancellationToken)
    {
        var made = 0;
        var unknown = 0;
        while (elapsed() < TimeSpan.FromSeconds(20))
        {
            var from = Random.Shared.Next(Accounts);
            var to = Id((from + Random.Shared.Next(1, Accounts)) % Accounts);
            var asked = await Account(node, from).TransferAsync(to, Random.Shared.Next(1, 30), cancellationToken, TimeSpan.FromSeconds(1));
            if (asked is AskOutcome<Withdrawal>.Replied { Value: Withdrawn })
            {
                made++;
            }
            else if (asked is not AskOutcome<Withdrawal>.Replied)
            {
                unknown++;
                await Task.Delay(TimeSpan.FromMilliseconds(50), TimeProvider.System, cancellationToken);
            }
        }

        return (made, unknown);
    }

    private static async Task<decimal> TotalAsync(IActorNode node, CancellationToken cancellationToken)
    {
        var total = 0m;
        for (var index = 0; index < Accounts; index++)
        {
            total += await Account(node, index).GetBalanceAsync(cancellationToken) is AskOutcome<Balance>.Replied { Value.Amount: var amount } ? amount : 0m;
        }

        return total;
    }
}
