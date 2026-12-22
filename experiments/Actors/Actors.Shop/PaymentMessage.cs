namespace Meadowlark.Foundation.Actors.Shop;

/// <summary>Charges the order this actor is for, which is told the result.</summary>
internal sealed record Charge(decimal Amount);

[WireProtocol<OrderId>("payments")]
internal union PaymentMessage(Charge);

internal sealed record Paid(string Receipt);

internal sealed record Declined(string Why);

internal union PaymentResult(Paid, Declined);

internal sealed record PaymentState(PaymentResult? Result);
