using System.Data.Common;
using Meadowlark.Foundation.Persistence.Postgres.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Npgsql;

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

public sealed class TestDatabaseTests
{
    private const string Marker = "marker";

    // More than the 20 internal service providers past which EF warns.
    private const int ManyDatabases = 25;

    // Made in field initializers, as a test that cannot take the server through its constructor makes them.
    private readonly TestDatabase<OrdersContext> _database = new();
    private readonly TestDatabase<OrdersContext> _other = new();
    private readonly TestDatabase<OrdersContext> _efNames = new() { SnakeCaseNames = false };

    private readonly PostgresServer _server;

    public TestDatabaseTests(PostgresServer server)
    {
        _server = server;
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task TheFirstContextFindsItsTablesCreated()
    {
        await using (var context = await _database.CreateContextAsync(Token))
        {
            context.Items.Add(new Item { ItemName = Marker });
            await context.SaveChangesAsync(Token);
        }

        await using var later = await _database.CreateContextAsync(Token);
        Assert.Equal([Marker], await later.Items.Select(item => item.ItemName).ToListAsync(Token));
    }

    [Fact]
    public async Task EachTestDatabaseIsItsOwn()
    {
        await using var context = await _database.CreateContextAsync(Token);
        await using var other = await _other.CreateContextAsync(Token);

        Assert.NotEqual(context.Database.GetDbConnection().Database, other.Database.GetDbConnection().Database);
    }

    [Fact]
    public async Task ContextsMadeTogetherShareOneDatabase()
    {
        var contexts = await Task.WhenAll(_database.CreateContextAsync(Token), _database.CreateContextAsync(Token));
        try
        {
            Assert.Equal(contexts[0].Database.GetDbConnection().Database, contexts[1].Database.GetDbConnection().Database);
        }
        finally
        {
            foreach (var context in contexts)
            {
                await context.DisposeAsync();
            }
        }
    }

    [Fact]
    public async Task NamesAreSnakeCaseUnlessTurnedOff()
    {
        await using var snake = await _database.CreateContextAsync(Token);
        await using var ef = await _efNames.CreateContextAsync(Token);

        Assert.Equal(["id", "item_name"], await ColumnsAsync(snake, "items"));
        Assert.Equal(["Id", "ItemName"], await ColumnsAsync(ef, "Items"));
    }

    [Fact]
    public async Task AContextWithAnInterceptorPassesItsWorkThroughIt()
    {
        var interceptor = new CommandCounter();
        await using var context = await _database.CreateContextAsync(interceptor, Token);

        await context.Items.CountAsync(Token);

        Assert.Equal(1, interceptor.Readers);
    }

    [Fact]
    public async Task ADatabaseGivenItsServerIsMadeThere()
    {
        var database = new TestDatabase<OrdersContext>(_server);

        await using var context = await database.CreateContextAsync(Token);

        Assert.Equal(0, await context.Items.CountAsync(Token));
    }

    [Fact]
    public async Task ManyTestDatabasesShareOneInternalServiceProvider()
    {
        // The model source is a singleton of the internal service provider, so one instance means one provider.
        var providers = new HashSet<object>(ReferenceEqualityComparer.Instance);
        for (var i = 0; i < ManyDatabases; i++)
        {
            await using var context = await new TestDatabase<OrdersContext>().CreateContextAsync(new CommandCounter(), Token);
            providers.Add(context.GetService<IModelSource>());
        }

        Assert.Single(providers);
    }

    [Fact]
    public async Task AFailedFirstAttemptIsTriedAgain()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _database.CreateContextAsync(cancelled.Token));

        await using var context = await _database.CreateContextAsync(Token);

        Assert.Equal(0, await context.Items.CountAsync(Token));
    }

    private static async Task<List<string>> ColumnsAsync(OrdersContext context, string table)
    {
        var connection = (NpgsqlConnection)context.Database.GetDbConnection();
        await connection.OpenAsync(Token);
        await using var command = new NpgsqlCommand(
            "SELECT column_name FROM information_schema.columns WHERE table_schema = @schema AND table_name = @table ORDER BY column_name",
            connection);
        command.Parameters.AddWithValue("schema", OrdersContext.Schema);
        command.Parameters.AddWithValue("table", table);
        var columns = new List<string>();
        await using var reader = await command.ExecuteReaderAsync(Token);
        while (await reader.ReadAsync(Token))
        {
            columns.Add(reader.GetString(0));
        }

        return columns;
    }

    private sealed class CommandCounter : DbCommandInterceptor
    {
        public int Readers { get; private set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Readers++;
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }
}
