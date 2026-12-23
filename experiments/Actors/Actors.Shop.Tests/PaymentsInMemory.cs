using System.Collections.Concurrent;

namespace Meadowlark.Foundation.Actors.Shop.Tests;

/// <summary>A payment service that charges an order once, however often it is asked, and can be told to fail or decline.</summary>
internal sealed class PaymentsInMemory : IPaymentService
{
    private readonly ConcurrentDictionary<OrderId, decimal> _charged = [];
    private int _failuresLeft;

    public decimal Taken => _charged.Values.Sum();

    public int Calls { get; private set; }

    public bool Declines { get; set; }

    public void FailNext(int calls) => _failuresLeft = calls;

    public async Task<PaymentResult> ChargeAsync(OrderId order, decimal amount, CancellationToken cancellationToken)
    {
        await Task.Yield();
        Calls++;
        if (Interlocked.Decrement(ref _failuresLeft) >= 0)
        {
            throw new HttpRequestException("The payment service is not available.");
        }

        if (Declines)
        {
            return new Declined("The card was declined.");
        }

        _charged[order] = amount;
        return new Paid("receipt");
    }
}
