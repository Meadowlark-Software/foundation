namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>Sends for items and keeps the receipts. One for "pair" has it send for another of the same.</summary>
internal sealed partial class Buyer : ISavedActor<BuyerMessage, BuyerState>
{
    private readonly Action _receiving;

    /// <param name="receiving">Run by each receipt's handler, last.</param>
    public Buyer(Action receiving)
    {
        _receiving = receiving;
    }

    public BuyerState State { get; private set; } = new([]);

    private static void Handle(Buy buy, ISavedContext<BuyerMessage> context) =>
        context.To(SellerMessage.Kind, buy.From).Sell(buy.Item, buy.Way);

    private void HandleReply(Sell sell, string receipt, string from, ISavedContext<BuyerMessage> context)
    {
        State = new BuyerState([.. State.Receipts, $"{sell.Item} from {from}: {receipt}"]);
        if (sell.Item == "pair")
        {
            context.To(SellerMessage.Kind, from).Send(sell with { Item = "second" });
        }

        _receiving();
    }

    private IReadOnlyList<string> Handle(GetReceipts request) => State.Receipts;
}
