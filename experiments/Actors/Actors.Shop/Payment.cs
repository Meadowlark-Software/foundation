namespace Meadowlark.Foundation.Actors.Shop;

/// <summary>
/// Charges one order. It waits for the service in its handler, as nobody else needs this actor meanwhile: if that fails,
/// the message was not handled, so it is delivered again.
/// </summary>
internal sealed partial class Payment : IActor<PaymentMessage>
{
    private readonly OrderId _order;
    private readonly IPaymentService _service;

    public Payment(OrderId order, IPaymentService service)
    {
        _order = order;
        _service = service;
    }

    private async ValueTask<PaymentResult> Handle(Charge charge, IActorContext<PaymentMessage> context) =>
        await _service.ChargeAsync(_order, charge.Amount, context.Stopping);
}
