namespace Meadowlark.Foundation.Actors.Tests;

internal sealed partial class Seller : IActor<SellerMessage>, IStateful<SellerState>
{
    private readonly IActorNode _node;

    public Seller(IActorNode node)
    {
        _node = node;
    }

    public SellerState State { get; private set; } = new(0);

    private void Handle(Sell sell, IReplyTo<string> replyTo, IActorContext<SellerMessage> context)
    {
        State = new SellerState(State.Sold + 1);
        var receipt = $"{sell.Item} #{State.Sold}";
        switch (sell.Way)
        {
            case SellerWay.Return:
                replyTo.Reply(receipt);
                break;
            case SellerWay.Run:
                context.Run(replyTo, _ => Task.FromResult(receipt));
                break;
            case SellerWay.Forward:
                _node.Get(SellerMessage.Kind, "other").ForwardSell(sell.Item, SellerWay.Return, replyTo);
                break;
        }
    }
}
