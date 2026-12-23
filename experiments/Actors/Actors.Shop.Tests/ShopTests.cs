using Meadowlark.Foundation.Actors.Testing;
using Microsoft.Extensions.Time.Testing;

namespace Meadowlark.Foundation.Actors.Shop.Tests;

public sealed class ShopTests : IAsyncDisposable
{
    private static readonly Sku Tea = new("tea");
    private static readonly Sku Cup = new("cup");

    private readonly FakeTimeProvider _time = new(DateTimeOffset.UnixEpoch.AddYears(60));
    private readonly ActorTest _test;
    private readonly PaymentsInMemory _payments = new();
    private readonly OrderId _order = new(Guid.NewGuid());

    public ShopTests()
    {
        _test = new ActorTest(_time);
        _test.Serve(OrderMessage.Kind, (node, id) => new Order(node, id, TimeSpan.FromHours(1)));
        _test.Serve(StockMessage.Kind, (_, _) => new Stock());
        _test.Serve(PaymentMessage.Kind, (_, id) => new Payment(id, _payments));
        _test.Serve(ItemSalesMessage.Kind, OrderEvent.Stream, (_, sku) => new ItemSales(sku));
        _test.Get(StockMessage.Kind, Tea).Restock(10);
        _test.Get(StockMessage.Kind, Cup).Restock(2);
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public ValueTask DisposeAsync() => _test.DisposeAsync();

    [Fact]
    public async Task AnOrderThatIsPaidShipsItsStock()
    {
        await PlaceAsync(_order, new OrderLine(Tea, 3), new OrderLine(Cup, 2));
        await _test.SettleAsync(Cancellation);

        Assert.Equal(Phase.Confirmed, (await OrderAsync(_order)).Phase);
        await HasStockAsync(Tea, free: 7, shipped: 3);
        await HasStockAsync(Cup, free: 0, shipped: 2);
        Assert.Equal(20m, _payments.Taken);
    }

    [Fact]
    public async Task AnOrderThatOneLineCannotFillTakesNothing()
    {
        await PlaceAsync(_order, new OrderLine(Tea, 3), new OrderLine(Cup, 3));
        await _test.SettleAsync(Cancellation);

        var order = await OrderAsync(_order);
        Assert.Equal((Phase.Cancelled, "There is not enough of 'cup'."), (order.Phase, order.Note));
        await HasStockAsync(Tea, free: 10, shipped: 0);
        await HasStockAsync(Cup, free: 2, shipped: 0);
        Assert.Equal(0, _payments.Calls);
    }

    [Fact]
    public async Task SalesCountEachOrderOnceHoweverManyLinesItHas()
    {
        await PlaceAsync(_order, new OrderLine(Tea, 3), new OrderLine(Tea, 1), new OrderLine(Cup, 2));
        await _test.SettleAsync(Cancellation);
        await PlaceAsync(new OrderId(Guid.NewGuid()), new OrderLine(Tea, 1), new OrderLine(Cup, 1));
        await _test.SettleAsync(Cancellation);

        Assert.Equal(new Sales(Sold: 4, Orders: 1, Cancelled: 1), (await _test.Get(ItemSalesMessage.Kind, Tea).GetSalesAsync(Cancellation)).Require());
        Assert.Equal(new Sales(Sold: 2, Orders: 1, Cancelled: 1), (await _test.Get(ItemSalesMessage.Kind, Cup).GetSalesAsync(Cancellation)).Require());
        Assert.Equal(2, _test.Published(OrderEvent.Stream).Count);
    }

    [Fact]
    public async Task ASupplierSendsOneMoreForEachOrderThatSoldAny()
    {
        _test.Serve(SupplierMessage.Kind, OrderEvent.Stream, (node, sku) => new Supplier(node, sku));

        await PlaceAsync(_order, new OrderLine(Tea, 3), new OrderLine(Tea, 1));
        await PlaceAsync(new OrderId(Guid.NewGuid()), new OrderLine(Cup, 3));
        await _test.SettleAsync(Cancellation);

        await HasStockAsync(Tea, free: 7, shipped: 4);
        await HasStockAsync(Cup, free: 2, shipped: 0);
    }

    [Fact]
    public async Task OneWhoWaitsForAnOrderIsToldOnceItIsDone()
    {
        var early = _test.Get(OrderMessage.Kind, _order).WhenDoneAsync(Cancellation).AsTask();
        await PlaceAsync(_order, new OrderLine(Tea, 3));

        Assert.Equal(Phase.Confirmed, (await early).Require().Phase);
        await _test.SettleAsync(Cancellation);
        Assert.Equal(Phase.Confirmed, (await _test.Get(OrderMessage.Kind, _order).WhenDoneAsync(Cancellation)).Require().Phase);
    }

    [Fact]
    public async Task AnOrderIsForgottenAWhileAfterItIsDone()
    {
        await PlaceAsync(_order, new OrderLine(Tea, 3));
        await _test.SettleAsync(Cancellation);

        _time.Advance(TimeSpan.FromMinutes(59));
        await _test.SettleAsync(Cancellation);
        Assert.Equal(Phase.Confirmed, (await OrderAsync(_order)).Phase);

        _time.Advance(TimeSpan.FromMinutes(1));
        await _test.SettleAsync(Cancellation);
        Assert.Equal(Phase.New, (await OrderAsync(_order)).Phase);
        await HasStockAsync(Tea, free: 7, shipped: 3);
    }

    [Fact]
    public async Task ADeclinedPaymentPutsTheStockBack()
    {
        _payments.Declines = true;

        await PlaceAsync(_order, new OrderLine(Tea, 3), new OrderLine(Cup, 2));
        await _test.SettleAsync(Cancellation);

        Assert.Equal(Phase.Cancelled, (await OrderAsync(_order)).Phase);
        await HasStockAsync(Tea, free: 10, shipped: 0);
        await HasStockAsync(Cup, free: 2, shipped: 0);
    }

    [Fact]
    public async Task AnOrderPlacedTwiceIsFilledOnce()
    {
        await PlaceAsync(_order, new OrderLine(Tea, 3));
        await PlaceAsync(_order, new OrderLine(Tea, 3));
        await _test.SettleAsync(Cancellation);

        await HasStockAsync(Tea, free: 7, shipped: 3);
    }

    [Fact]
    public async Task OneThingOnTwoLinesIsTakenTwice()
    {
        await PlaceAsync(_order, new OrderLine(Tea, 3), new OrderLine(Tea, 4));
        await _test.SettleAsync(Cancellation);

        Assert.Equal(Phase.Confirmed, (await OrderAsync(_order)).Phase);
        await HasStockAsync(Tea, free: 3, shipped: 7);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task AnOrderForNothingIsCancelled(int quantity)
    {
        await PlaceAsync(_order, new OrderLine(Tea, quantity));

        Assert.Equal(Phase.Cancelled, (await OrderAsync(_order)).Phase);
    }

    [Fact]
    public async Task APaymentServiceThatFailsIsAskedUntilItAnswers()
    {
        _payments.FailNext(6);

        await PlaceAsync(_order, new OrderLine(Tea, 3));
        await _test.SettleAsync(Cancellation);

        Assert.Equal(Phase.Confirmed, (await OrderAsync(_order)).Phase);
        await HasStockAsync(Tea, free: 7, shipped: 3);
        Assert.Equal(10m, _payments.Taken);
    }

    [Fact]
    public async Task OrdersThatWantTheSameStockNeverShareIt()
    {
        OrderId[] orders = [.. Enumerable.Range(0, 8).Select(_ => new OrderId(Guid.NewGuid()))];

        await Task.WhenAll(orders.Select(order => PlaceAsync(order, new OrderLine(Tea, 3), new OrderLine(Cup, 1))));
        await _test.SettleAsync(Cancellation);

        var done = await Task.WhenAll(orders.Select(OrderAsync));
        var confirmed = done.Count(order => order.Phase == Phase.Confirmed);
        Assert.All(done, order => Assert.True(order.Phase is Phase.Confirmed or Phase.Cancelled));
        await HasStockAsync(Tea, free: 10 - (3 * confirmed), shipped: 3 * confirmed);
        await HasStockAsync(Cup, free: 2 - confirmed, shipped: confirmed);
        Assert.Equal(20m * confirmed, _payments.Taken);
    }

    private async Task PlaceAsync(OrderId order, params OrderLine[] lines) =>
        (await _test.Get(OrderMessage.Kind, order).PlaceAsync(lines, lines.Length * 10m, Cancellation)).Require();

    private async Task<OrderSummary> OrderAsync(OrderId order) => (await _test.Get(OrderMessage.Kind, order).GetOrderAsync(Cancellation)).Require();

    private async Task HasStockAsync(Sku sku, int free, int shipped)
    {
        var stock = (await _test.Get(StockMessage.Kind, sku).GetStockAsync(Cancellation)).Require();
        Assert.Equal((free, shipped, 0), (stock.Free, stock.Shipped, stock.Reserved.Count));
    }
}
