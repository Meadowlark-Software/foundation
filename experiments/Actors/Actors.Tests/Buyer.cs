namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>Sends for items and keeps the receipts. One for "pair" has it send for another of the same.</summary>
internal sealed partial class Buyer : IActor<BuyerMessage>, IStateful<BuyerState>
{
    private readonly IActorNode _node;
    private readonly Action _receiving;

    /// <param name="node">Where it finds sellers.</param>
    /// <param name="receiving">Run by each receipt's handler, last.</param>
    public Buyer(IActorNode node, Action receiving)
    {
        _node = node;
        _receiving = receiving;
    }

    public BuyerState State { get; private set; } = new([]);

    private void Handle(Buy buy, IActorContext<BuyerMessage> context) =>
        context.Send(_node.Get(SellerMessage.Kind, buy.From), new Sell(buy.Item, buy.Way));

    private void HandleReply(Sell sell, string receipt, string from, IActorContext<BuyerMessage> context)
    {
        State = new BuyerState([.. State.Receipts, $"{sell.Item} from {from}: {receipt}"]);
        if (sell.Item == "pair")
        {
            context.Send(_node.Get(SellerMessage.Kind, from), sell with { Item = "second" });
        }

        _receiving();
    }

    private IReadOnlyList<string> Handle(GetReceipts request) => State.Receipts;
}
