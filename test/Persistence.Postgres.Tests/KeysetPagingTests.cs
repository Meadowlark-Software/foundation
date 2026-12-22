using Meadowlark.Foundation.Persistence.Postgres.Paging;
using Meadowlark.Foundation.Platform;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

public sealed class KeysetPagingTests : ContextHostTests<LedgerContext>
{
    private static readonly DateTimeOffset Monday = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);
    private static readonly PostgresContext Ledger = new() { ConnectionStringName = TestHosts.OrdersConnection };
    private static readonly KeysetOrder<Order, DateTimeOffset, long> Oldest = new(order => order.PlacedAt, order => order.Id);
    private static readonly KeysetOrder<Order, DateTimeOffset, long> Newest = new(order => order.PlacedAt, order => order.Id, Descending: true);
    private static readonly KeysetOrder<Order, string, long> ByCustomer = new(order => order.Customer, order => order.Id);

    private static readonly KeysetOrder<Order, DateTime, long> ByPayment = new(order => order.PaidAt, order => order.Id);
    private static readonly KeysetOrder<Order, DateTime, long> ByDueDate = new(order => order.DueAt, order => order.Id);

    public KeysetPagingTests(PostgresServer server)
        : base(server, Ledger)
    {
    }

    [Fact]
    public async Task PagesTogetherHoldEveryRowOnceInOrderAndTheLastHasNoNext()
    {
        var pages = await AllPagesAsync(Oldest, size: 3);

        Assert.Equal([3, 3, 3, 1], pages.Select(page => page.Items.Count));
        Assert.Null(pages[^1].Next);
        Assert.Equal(await InOrderAsync(Oldest), pages.SelectMany(page => page.Items).Select(order => order.Id));
    }

    [Fact]
    public async Task PagesRunTheOtherWayWhenDescending()
    {
        var pages = await AllPagesAsync(Newest, size: 4);

        var ids = pages.SelectMany(page => page.Items).Select(order => order.Id).ToList();
        Assert.Equal((await InOrderAsync(Oldest)).AsEnumerable().Reverse(), ids);
    }

    [Fact]
    public async Task TextIsPagedInTheDatabasesOrderWithTiesBrokenByTheKey()
    {
        var pages = await AllPagesAsync(ByCustomer, size: 3);

        Assert.Equal(await InOrderAsync(ByCustomer), pages.SelectMany(page => page.Items).Select(order => order.Id));
    }

    [Fact]
    public async Task RowsAddedOrRemovedBetweenPagesNeitherRepeatNorSkipTheRest()
    {
        var first = await PageAsync(Oldest, new PageRequest(Size: 4)) ?? throw new InvalidOperationException("No first page.");
        var expected = (await InOrderAsync(Oldest)).Skip(4).ToList();
        await InLedger(async context =>
        {
            context.Orders.Add(new Order { PlacedAt = Monday.AddMinutes(-5), Customer = "early" });
            context.Orders.Remove(await context.Orders.SingleAsync(order => order.Id == first.Items[0].Id, Token));
            await context.SaveChangesAsync(Token);
            return true;
        });

        var rest = await AllPagesAsync(Oldest, size: 4, after: first.Next);

        Assert.Equal(expected, rest.SelectMany(page => page.Items).Select(order => order.Id));
    }

    [Fact]
    public async Task ACursorFromAnotherOrderOrNoneAtAllIsNotRead()
    {
        var first = await PageAsync(Oldest, new PageRequest(Size: 2)) ?? throw new InvalidOperationException("No first page.");

        Assert.Null(await PageAsync(Newest, new PageRequest(first.Next, 2)));
        Assert.Null(await PageAsync(Oldest, new PageRequest("not a cursor", 2)));
        Assert.Null(await PageAsync(Oldest, new PageRequest("e30", 2)));
    }

    // Postgres rejects a null character in text, so an unchecked cursor would fail the request instead of being refused.
    [Fact]
    public async Task ACursorChangedToTextPostgresCannotHoldIsNotRead()
    {
        var changed = new KeysetCursor<string, long>(ByCustomer.Name, "customer\0", 1).Write();

        Assert.Null(await PageAsync(ByCustomer, new PageRequest(changed, 2)));
    }

    // Npgsql rejects a DateTime whose Kind does not match its column, and only the column determines the Kind.
    [Fact]
    public async Task ACursorWhoseDateTimeDoesNotFitItsColumnIsNotRead()
    {
        var utc = Monday.UtcDateTime;
        var unspecified = DateTime.SpecifyKind(utc, DateTimeKind.Unspecified);

        Assert.Null(await PageAsync(ByPayment, new PageRequest(new KeysetCursor<DateTime, long>(ByPayment.Name, unspecified, 1).Write(), 2)));
        Assert.Null(await PageAsync(ByDueDate, new PageRequest(new KeysetCursor<DateTime, long>(ByDueDate.Name, utc, 1).Write(), 2)));
        Assert.Equal(await InOrderAsync(ByPayment), (await AllPagesAsync(ByPayment, size: 3)).SelectMany(page => page.Items).Select(order => order.Id));
        Assert.Equal(await InOrderAsync(ByDueDate), (await AllPagesAsync(ByDueDate, size: 3)).SelectMany(page => page.Items).Select(order => order.Id));
    }

    [Fact]
    public async Task ACursorChangedToAnotherOffsetStartsAtTheSameMoment()
    {
        var moment = Monday.AddHours(4);
        var utc = new KeysetCursor<DateTimeOffset, long>(Oldest.Name, moment, 4).Write();
        var changed = new KeysetCursor<DateTimeOffset, long>(Oldest.Name, moment.ToOffset(TimeSpan.FromHours(2)), 4).Write();

        var expected = await PageAsync(Oldest, new PageRequest(utc, 3));
        var page = await PageAsync(Oldest, new PageRequest(changed, 3));

        Assert.NotEqual(utc, changed);
        Assert.Equal(3, page?.Items.Count);
        Assert.Equal(expected?.Items.Select(order => order.Id), page?.Items.Select(order => order.Id));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-5, 1)]
    [InlineData(1000, 10)]
    public async Task ASizeOutsideTheLimitsIsBroughtWithinThem(int size, int rows)
    {
        var page = await PageAsync(Oldest, new PageRequest(Size: size));

        Assert.Equal(rows, page?.Items.Count);
        Assert.Equal(PageRequest.MaxSize, new PageRequest(Size: 1000).Rows);
    }

    [Fact]
    public async Task APageCanBeTurnedIntoTheApisOwnShape()
    {
        var page = await PageAsync(Oldest, new PageRequest(Size: 2)) ?? throw new InvalidOperationException("No first page.");

        var shaped = page.Select(order => order.Customer);

        Assert.Equal(page.Items.Select(order => order.Customer), shaped.Items);
        Assert.Equal(page.Next, shaped.Next);
    }

    private async Task<List<Page<Order>>> AllPagesAsync<TSort, TKey>(KeysetOrder<Order, TSort, TKey> order, int size, string? after = null)
    {
        var pages = new List<Page<Order>>();
        do
        {
            var page = await PageAsync(order, new PageRequest(after, size)) ?? throw new InvalidOperationException("A cursor was refused.");
            pages.Add(page);
            after = page.Next;
        }
        while (after is not null && pages.Count < 20);

        return pages;
    }

    private Task<Page<Order>?> PageAsync<TSort, TKey>(KeysetOrder<Order, TSort, TKey> order, PageRequest request) =>
        InLedger(context => context.Orders.AsNoTracking().ToPageAsync(order, request, Token));

    private Task<List<long>> InOrderAsync<TSort, TKey>(KeysetOrder<Order, TSort, TKey> order) =>
        InLedger(context => (order.Descending
                ? context.Orders.OrderByDescending(order.SortKey).ThenByDescending(order.UniqueKey)
                : context.Orders.OrderBy(order.SortKey).ThenBy(order.UniqueKey))
            .Select(row => row.Id)
            .ToListAsync(Token));

    protected override async Task PrepareAsync(LedgerContext context, CancellationToken cancellationToken)
    {
        await context.Database.EnsureCreatedAsync(cancellationToken);

        // Every third order shares its time with the one before, so ties must be broken by ID.
        context.Orders.AddRange(Enumerable.Range(1, 10).Select(number => new Order
        {
            PlacedAt = Monday.AddHours(number - (number % 3 == 0 ? 1 : 0)),
            Customer = $"customer {(char)('a' + (number % 4))}",
            PaidAt = Monday.AddDays(number).UtcDateTime,
            DueAt = DateTime.SpecifyKind(Monday.AddDays(number).UtcDateTime, DateTimeKind.Unspecified),
        }));
        await context.SaveChangesAsync(cancellationToken);
    }

    private Task<TResult> InLedger<TResult>(Func<LedgerContext, Task<TResult>> body) =>
        InScope((services, _) => body(services.GetRequiredService<LedgerContext>()));
}
