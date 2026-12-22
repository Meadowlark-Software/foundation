namespace Meadowlark.Foundation.Actors.Shop;

/// <summary>A payment service that takes a while, fails one call in five, and declines the orders whose ID says so.</summary>
internal sealed class SimulatedPayments : IPaymentService
{
    private readonly Random _random;
    private readonly TimeProvider _time;

    public SimulatedPayments(Random random, TimeProvider time)
    {
        _random = random;
        _time = time;
    }

    public async Task<PaymentResult> ChargeAsync(OrderId order, decimal amount, CancellationToken cancellationToken)
    {
        await Task.Delay(TimeSpan.FromMilliseconds(_random.Next(10, 200)), _time, cancellationToken);
        if (_random.Next(5) == 0)
        {
            throw new HttpRequestException("The payment service is not available.");
        }

        // The same for one order each time, as a service that knows a repeat would answer.
        return order.Value.ToByteArray()[0] % 5 == 0 ? new Declined("The card was declined.") : new Paid($"receipt-{order.Value:N}");
    }
}
