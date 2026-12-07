using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Meadowlark.Foundation.Persistence.Postgres.Migrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

public sealed class MigrationJobTests
{
    private const string RoleName = "app_role";
    private const string FirstPassword = "first-secret";
    private const string SecondPassword = "second-secret";
    private const string InsufficientPrivilege = "42501";

    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(60);

    private readonly PostgresServer _server;

    public MigrationJobTests(PostgresServer server)
    {
        _server = server;
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task TheHostMigratesEveryContextIntoItsSchemaWithItsOwnHistoryAndStops()
    {
        var database = await _server.CreateDatabaseAsync(Token);

        await RunAsync(TestHosts.MigrationHost(database));

        Assert.Equal(
            ["orders.Items", "orders.__EFMigrationsHistory", "stock.Items", "stock.__EFMigrationsHistory"],
            await ScalarsAsync(database, "SELECT table_schema || '.' || table_name FROM information_schema.tables WHERE table_schema IN ('orders', 'stock') ORDER BY 1"));
    }

    [Fact]
    public async Task TheApplicationRoleMayChangeRowsButNotTables()
    {
        var database = await _server.CreateDatabaseAsync(Token);
        var role = $"{RoleName}_rows";

        await RunAsync(TestHosts.MigrationHost(database, Role(role, FirstPassword)));

        var asRole = As(database, role, FirstPassword);
        await ExecuteAsync(asRole, """INSERT INTO orders."Items" ("ItemName") VALUES ('widget')""");
        Assert.Equal(["widget"], await ScalarsAsync(asRole, """SELECT "ItemName" FROM orders."Items" """));
        await ExecuteAsync(asRole, """DELETE FROM stock."Items" """);
        var refused = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(asRole, "CREATE TABLE orders.extra (id int)"));
        Assert.Equal(InsufficientPrivilege, refused.SqlState);
    }

    [Fact]
    public async Task TheApplicationRoleMayReadTheMigrationHistoryButNotChangeIt()
    {
        var database = await _server.CreateDatabaseAsync(Token);
        var role = $"{RoleName}_history";

        await RunAsync(TestHosts.MigrationHost(database, Role(role, FirstPassword)));

        var asRole = As(database, role, FirstPassword);
        Assert.NotEmpty(await ScalarsAsync(asRole, """SELECT "MigrationId" FROM orders."__EFMigrationsHistory" """));
        var refused = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(asRole, """DELETE FROM orders."__EFMigrationsHistory" """));
        Assert.Equal(InsufficientPrivilege, refused.SqlState);
    }

    [Fact]
    public async Task RunningAgainSetsTheRolesPasswordAgain()
    {
        var database = await _server.CreateDatabaseAsync(Token);
        var role = $"{RoleName}_again";
        await RunAsync(TestHosts.MigrationHost(database, Role(role, FirstPassword)));

        await RunAsync(TestHosts.MigrationHost(database, Role(role, SecondPassword)));

        Assert.Equal(["1"], await ScalarsAsync(As(database, role, SecondPassword), "SELECT 1::text"));
    }

    // The job set a new password on any role it was named and kept the role's rights, so a name such as an
    // administrator's had the services run with every right while the log said they could only change rows.
    [Theory]
    [InlineData("SUPERUSER")]
    [InlineData("CREATEROLE")]
    [InlineData("CREATEDB")]
    [InlineData("BYPASSRLS")]
    [InlineData("REPLICATION")]
    public async Task ARoleWithARightBeyondTheGrantsIsRefusedAndKeepsItsPassword(string attribute)
    {
        var database = await _server.CreateDatabaseAsync(Token);
        var role = $"{RoleName}_{attribute.ToLowerInvariant()}";
        await ExecuteAsync(database, $"CREATE ROLE {role} LOGIN {attribute} PASSWORD '{FirstPassword}'");

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => RunAsync(TestHosts.MigrationHost(database, Role(role, SecondPassword))));

        Assert.StartsWith($"Persistence:ApplicationRole:Name names the role {role}, but ", error.Message, StringComparison.Ordinal);
        Assert.Contains($"it has {attribute};", error.Message, StringComparison.Ordinal);
        Assert.Equal(["1"], await ScalarsAsync(As(database, role, FirstPassword), "SELECT 1::text"));
    }

    [Fact]
    public async Task AMemberOfTheRoleTheJobConnectsAsIsRefused()
    {
        var database = await _server.CreateDatabaseAsync(Token);
        var role = $"{RoleName}_admin";
        await ExecuteAsync(database, $"CREATE ROLE {role} LOGIN PASSWORD '{FirstPassword}' IN ROLE {Administrator(database)}");

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => RunAsync(TestHosts.MigrationHost(database, Role(role, SecondPassword))));

        Assert.Contains($"it is, or is a member of, {Administrator(database)}, the role the migrations connect as", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheOwnerOfAMigratedSchemaIsRefused()
    {
        var database = await _server.CreateDatabaseAsync(Token);
        var role = $"{RoleName}_owner";
        await RunAsync(TestHosts.MigrationHost(database, Role(role, FirstPassword)));
        await ExecuteAsync(database, $"ALTER SCHEMA stock OWNER TO {role}");

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => RunAsync(TestHosts.MigrationHost(database, Role(role, SecondPassword))));

        Assert.Contains("it owns, or is a member of the owner of, schema stock", error.Message, StringComparison.Ordinal);
        Assert.Equal(["1"], await ScalarsAsync(As(database, role, FirstPassword), "SELECT 1::text"));
    }

    [Fact]
    public async Task WithNoPasswordNoRoleIsMade()
    {
        var database = await _server.CreateDatabaseAsync(Token);
        var role = $"{RoleName}_none";

        await RunAsync(TestHosts.MigrationHost(database, new() { ["Persistence:ApplicationRole:Name"] = role }));

        Assert.Empty(await ScalarsAsync(database, $"SELECT rolname FROM pg_roles WHERE rolname = '{role}'"));
    }

    [Fact]
    public async Task AHostWithNoContextToMigrateFailsInsteadOfStoppingQuietly()
    {
        var builder = TestHosts.Builder(await _server.CreateDatabaseAsync(Token));
        builder.AddPostgresMigrationJob();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => RunAsync(builder));

        Assert.StartsWith("No context is added to the migration job", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheRolesPasswordIsSentAsTheHashPostgresWouldMake()
    {
        var database = await _server.CreateDatabaseAsync(Token);
        await ExecuteAsync(database, $"CREATE ROLE {RoleName}_hash LOGIN PASSWORD '{FirstPassword}'");
        var postgres = Assert.Single(await ScalarsAsync(database, $"SELECT rolpassword FROM pg_authid WHERE rolname = '{RoleName}_hash'"));

        // SCRAM-SHA-256$<iterations>:<salt>$<stored key>:<server key>
        var salt = Convert.FromBase64String(postgres.Split('$')[1].Split(':')[1]);

        Assert.Equal(postgres, PostgresApplicationRole.ScramVerifier(FirstPassword, salt));
    }

    [Fact]
    public void APasswordOutsidePrintableAsciiIsRefused()
    {
        var builder = TestHosts.Builder(
            "Host=unused",
            new() { ["Persistence:ApplicationRole:Name"] = RoleName, ["Persistence:ApplicationRole:Password"] = "caf\u00e9-secret" });

        var error = Assert.Throws<InvalidOperationException>(builder.AddPostgresMigrationJob);

        Assert.Contains("not printable ASCII", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void APasswordWithoutARoleNameIsRefused()
    {
        var builder = TestHosts.Builder("Host=unused", new() { ["Persistence:ApplicationRole:Password"] = FirstPassword });

        var error = Assert.Throws<InvalidOperationException>(builder.AddPostgresMigrationJob);

        Assert.Contains("Persistence:ApplicationRole:Name is not", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AContextAddedTwiceIsRefused()
    {
        var services = new ServiceCollection().AddPostgresMigration<OrdersContext>();

        var error = Assert.Throws<InvalidOperationException>(services.AddPostgresMigration<OrdersContext>);

        Assert.Contains(nameof(OrdersContext), error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TheMigratedContextsAreListedInTheOrderTheyWereAdded()
    {
        var services = new ServiceCollection().AddPostgresMigration<StockContext>().AddPostgresMigration<OrdersContext>();

        Assert.Equal([typeof(StockContext), typeof(OrdersContext)], services.MigratedContexts());
    }

    [Fact]
    public void AContextRegisteredButNotAddedToTheMigrationJobIsNotListed()
    {
        var builder = TestHosts.Builder("Host=unused");
        builder.AddPostgresContext<OrdersContext>(TestHosts.Orders);

        Assert.Empty(builder.Services.MigratedContexts());
    }

    private static Dictionary<string, string?> Role(string name, string password) => new()
    {
        ["Persistence:ApplicationRole:Name"] = name,
        ["Persistence:ApplicationRole:Password"] = password,
    };

    private static string Administrator(string database) =>
        new NpgsqlConnectionStringBuilder(database).Username ?? throw new InvalidOperationException("The test database's connection string names no user.");

    private static string As(string database, string role, string password) =>
        new NpgsqlConnectionStringBuilder(database) { Username = role, Password = password }.ConnectionString;

    private static async Task RunAsync(HostApplicationBuilder builder)
    {
        using var host = builder.Build();
        await host.RunAsync(Token).WaitAsync(Patience, TimeProvider.System, Token);
    }

    private static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(Token);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(Token);
    }

    private static async Task<List<string>> ScalarsAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(Token);
        await using var command = new NpgsqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync(Token);
        var values = new List<string>();
        while (await reader.ReadAsync(Token))
        {
            values.Add(reader.GetString(0));
        }

        return values;
    }
}
