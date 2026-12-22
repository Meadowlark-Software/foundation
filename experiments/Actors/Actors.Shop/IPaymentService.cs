namespace Meadowlark.Foundation.Actors.Shop;

/// <summary>Another company's service: slow, sometimes failing, and safe to ask twice for one order.</summary>
internal interface IPaymentService
{
    Task<PaymentResult> ChargeAsync(OrderId order, decimal amount, CancellationToken cancellationToken);
}
