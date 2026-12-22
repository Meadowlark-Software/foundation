namespace Meadowlark.Foundation.Actors.Shop;

/// <summary>
/// Charges one order. It waits for the service in its handler, as nobody else needs this actor meanwhile: if that fails,
/// the message was not handled, so it is delivered again.
/// </summary>
internal sealed partial class Payment : IActor<PaymentMessage>, IStateful<PaymentState>
{
    private readonly IActorNode _node;
    private readonly OrderId _order;
    private readonly IPaymentService _service;

    public Payment(IActorNode node, OrderId order, IPaymentService service)
    {
        _node = node;
        _order = order;
        _service = service;
    }

    public PaymentState State { get; private set; } = new(null);

    private async ValueTask Handle(Charge charge, IActorContext<PaymentMessage> context)
    {
        var result = await _service.ChargeAsync(_order, charge.Amount, context.Stopping);
        State = new PaymentState(result);
        context.Send(_node.Get(OrderMessage.Kind, _order), new PaymentAnswered(result));
    }
}
