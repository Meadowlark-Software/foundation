namespace Meadowlark.Foundation.Actors.Shop;

/// <summary>Charges the order this actor is for.</summary>
internal sealed record Charge(decimal Amount) : IRequest<PaymentResult>;

[WireProtocol<OrderId>("payments")]
internal union PaymentMessage(Charge);

internal sealed record Paid(string Receipt);

internal sealed record Declined(string Why);

internal union PaymentResult(Paid, Declined);
