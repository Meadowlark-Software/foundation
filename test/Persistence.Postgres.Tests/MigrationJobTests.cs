using Meadowlark.Foundation.DataProtection;
using System.Globalization;
using System.Security.Claims;
using Meadowlark.Foundation.Hosting;
using Meadowlark.Foundation.Persistence.Postgres.DataProtection;
using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Meadowlark.Foundation.Persistence.Postgres.Migrations;
using Meadowlark.Foundation.Persistence.Postgres.Sessions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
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
    private const string Ada = "ada";
    private const string Keys = $"{KeyringContext.Schema}.{DataProtectionModelBuilderExtensions.TableName}";

    private static readonly PostgresContext Keyring = new() { ConnectionStringName = TestHosts.OrdersConnection };

    private const TableRights InsertOnly = TableRights.Select | TableRights.Insert | TableRights.Delete;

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

    // The role could change any row of every granted table, so whoever could write as the application could add a key
    // they knew, which ASP.NET accepts even when it encrypts its own keys, and forge sessions with it.
    [Fact]
    public async Task TheApplicationRoleMayOnlyReadTheDataProtectionKeys()
    {
        var database = await _server.CreateDatabaseAsync(Token);
        var role = $"{RoleName}_keys";

        await RunAsync(KeyringMigrationHost(database, role));

        var asRole = As(database, role, FirstPassword);
        Assert.NotEmpty(await ScalarsAsync(asRole, $"SELECT xml FROM {Keys}"));
        foreach (var change in new[]
        {
            $"INSERT INTO {Keys} (xml) VALUES ('<key />')",
            $"UPDATE {Keys} SET xml = '<planted />'",
            $"DELETE FROM {Keys}",
            $"TRUNCATE {Keys}",
        })
        {
            var refused = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(asRole, change));
            Assert.Equal(InsufficientPrivilege, refused.SqlState);
        }
    }

    [Fact]
    public async Task AsTheApplicationRoleTheJobsKeysProtectAndSessionsAreKeptRenewedAndEnded()
    {
        var database = await _server.CreateDatabaseAsync(Token);
        var role = $"{RoleName}_keyring";
        await RunAsync(KeyringMigrationHost(database, role));
        var builder = TestHosts.Builder(As(database, role, FirstPassword));
        builder.AddPostgresContext<KeyringContext>(Keyring);
        builder.AddPostgresDataProtection<KeyringContext>(new SharedDataProtection());
        builder.AddPostgresSessions<KeyringContext>();
        using var host = builder.Build();

        var protector = host.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector(nameof(MigrationJobTests));
        Assert.Equal(Ada, protector.Unprotect(protector.Protect(Ada)));

        var store = host.Services.GetRequiredService<ContextTicketStore<KeyringContext>>();
        var key = await store.StoreAsync(Ticket(), Token);
        await store.RenewAsync(key, Ticket(), Token);
        Assert.NotNull(await store.RetrieveAsync(key, Token));
        await store.RemoveAsync(key, Token);
        Assert.Null(await store.RetrieveAsync(key, Token));
        var other = await store.StoreAsync(Ticket(), Token);
        await host.Services.GetRequiredService<IPersonSignOuts>().SignOutEverywhereAsync(Ada, Token);

        Assert.Null(await store.RetrieveAsync(other, Token));
    }

    // The job never signed in as the role, so a role the services could not sign in as passed the deploy and failed
    // only once the services started.
    [Fact]
    public async Task ARoleThatCannotSignInFailsTheJobNamingTheDatabase()
    {
        var database = await _server.CreateDatabaseAsync(Token);
        var name = new NpgsqlConnectionStringBuilder(database).Database;
        await ExecuteAsync(database, $"REVOKE CONNECT ON DATABASE \"{name}\" FROM PUBLIC");

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => RunAsync(TestHosts.MigrationHost(database, Role($"{RoleName}_no_connect", FirstPassword))));

        Assert.StartsWith($"The application role '{RoleName}_no_connect', named by Persistence:ApplicationRole:Name, cannot sign in to the database '{name}'", error.Message, StringComparison.Ordinal);
        Assert.Equal(InsufficientPrivilege, Assert.IsType<PostgresException>(error.InnerException).SqlState);
    }

    [Fact]
    public async Task AContextsRightsNarrowWhatTheRoleMayDoToItsTablesAndNoOthers()
    {
        var database = await _server.CreateDatabaseAsync(Token);
        var role = $"{RoleName}_narrowed";

        await RunAsync(MigrationHost(database, role, new PostgresMigration { ApplicationRoleRights = InsertOnly }));

        var asRole = As(database, role, FirstPassword);
        await ExecuteAsync(asRole, """INSERT INTO orders."Items" ("ItemName") VALUES ('widget')""");
        Assert.Equal(["widget"], await ScalarsAsync(asRole, """SELECT "ItemName" FROM orders."Items" """));
        var refused = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(asRole, """UPDATE orders."Items" SET "ItemName" = 'gadget'"""));
        Assert.Equal(InsufficientPrivilege, refused.SqlState);
        await ExecuteAsync(asRole, """DELETE FROM orders."Items" """);
        await ExecuteAsync(asRole, """UPDATE stock."Items" SET "ItemName" = 'gadget'""");
    }

    [Fact]
    public async Task AnEntityTypesRightsNarrowWhatTheRoleMayDoToItsTable()
    {
        var database = await _server.CreateDatabaseAsync(Token);
        var role = $"{RoleName}_entity";
        var migration = new PostgresMigration { ApplicationRoleRightsByEntity = new Dictionary<Type, TableRights> { [typeof(Item)] = TableRights.Select } };

        await RunAsync(MigrationHost(database, role, migration));

        var asRole = As(database, role, FirstPassword);
        Assert.Empty(await ScalarsAsync(asRole, """SELECT "ItemName" FROM orders."Items" """));
        var refused = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(asRole, """INSERT INTO orders."Items" ("ItemName") VALUES ('widget')"""));
        Assert.Equal(InsufficientPrivilege, refused.SqlState);
    }

    [Fact]
    public async Task RightsWidenedAgainAreGrantedOnTheNextRun()
    {
        var database = await _server.CreateDatabaseAsync(Token);
        var role = $"{RoleName}_widened";
        await RunAsync(MigrationHost(database, role, new PostgresMigration { ApplicationRoleRights = InsertOnly }));

        await RunAsync(MigrationHost(database, role, new PostgresMigration()));

        await ExecuteAsync(As(database, role, FirstPassword), """UPDATE orders."Items" SET "ItemName" = 'gadget'""");
    }

    [Fact]
    public async Task AsTheApplicationRoleThePackagesOwnTablesKeepTheirRightsWhenTheContextsAreNarrowed()
    {
        var database = await _server.CreateDatabaseAsync(Token);
        var role = $"{RoleName}_own_tables";
        await RunAsync(KeyringMigrationHost(database, role, new PostgresMigration { ApplicationRoleRights = TableRights.Select }));
        var builder = TestHosts.Builder(As(database, role, FirstPassword));
        builder.AddPostgresContext<KeyringContext>(Keyring);
        builder.AddPostgresDataProtection<KeyringContext>(new SharedDataProtection());
        builder.AddPostgresSessions<KeyringContext>();
        using var host = builder.Build();

        var protector = host.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector(nameof(MigrationJobTests));
        Assert.Equal(Ada, protector.Unprotect(protector.Protect(Ada)));
        var store = host.Services.GetRequiredService<ContextTicketStore<KeyringContext>>();
        var key = await store.StoreAsync(Ticket(), Token);
        await store.RenewAsync(key, Ticket(), Token);
        await store.RemoveAsync(key, Token);
        Assert.Null(await store.RetrieveAsync(key, Token));
    }

    [Fact]
    public async Task AnEntityTypeTheModelDoesNotHaveFailsTheJobBeforeItMigrates()
    {
        var database = await _server.CreateDatabaseAsync(Token);
        var migration = new PostgresMigration { ApplicationRoleRightsByEntity = new Dictionary<Type, TableRights> { [typeof(Recount)] = TableRights.Select } };

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => RunAsync(MigrationHost(database, $"{RoleName}_stray", migration)));

        Assert.StartsWith("PostgresMigration.ApplicationRoleRightsByEntity for OrdersContext names Recount, which is not an entity type of its model", error.Message, StringComparison.Ordinal);
        Assert.Empty(await ScalarsAsync(database, "SELECT table_name::text FROM information_schema.tables WHERE table_schema IN ('orders', 'stock')"));
    }

    [Fact]
    public void RightsOutsideTheNamedOnesAreRefused()
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>(
            () => new ServiceCollection().AddPostgresMigration<OrdersContext>(new PostgresMigration { ApplicationRoleRights = (TableRights)16 }));

        Assert.Contains("PostgresMigration.ApplicationRoleRights is 16, which is not None or a combination of Select, Insert, Update, and Delete.", error.Message, StringComparison.Ordinal);
    }

    // An owned or derived type maps to its owner's or base type's table, so taking the context's rights would widen the
    // table's again.
    [Fact]
    public void OwnedAndDerivedTypesTakeTheRightsOfTheTypeTheyBelongTo()
    {
        using var context = new MeterContext(new DbContextOptionsBuilder<MeterContext>().UseNpgsql().Options);
        var migration = new ContextMigration<MeterContext>(
            context,
            new(new PostgresMigration { ApplicationRoleRightsByEntity = new Dictionary<Type, TableRights> { [typeof(Reading)] = InsertOnly } }));

        Assert.Equal([new NarrowedTable(MeterContext.Schema, "readings", InsertOnly)], migration.NarrowedTables());
    }

    // The job set a new password on any role it was given and kept the role's rights. With an administrator's name, the
    // services ran with every right while the log said they could only change rows.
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

        Assert.StartsWith($"Persistence:ApplicationRole:Name names the role '{role}', but ", error.Message, StringComparison.Ordinal);
        Assert.Matches($"it has {attribute}[;.]", error.Message);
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

    // Membership of a predefined role was not checked, so a role that could read or write every table, or the server's
    // files, was given a password and the services ran with those rights.
    [Theory]
    [InlineData("pg_read_all_data")]
    [InlineData("pg_write_all_data")]
    [InlineData("pg_read_server_files")]
    [InlineData("pg_write_server_files")]
    [InlineData("pg_execute_server_program")]
    [InlineData("pg_signal_backend")]
    [InlineData("pg_monitor")]
    [InlineData("pg_checkpoint")]
    [InlineData("pg_create_subscription")]
    public async Task AMemberOfAPredefinedRoleIsRefusedAndKeepsItsPassword(string predefined)
    {
        var database = await _server.CreateDatabaseAsync(Token);
        var role = $"{RoleName}_{predefined}";
        await ExecuteAsync(database, $"CREATE ROLE {role} LOGIN PASSWORD '{FirstPassword}' IN ROLE {predefined}");

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => RunAsync(TestHosts.MigrationHost(database, Role(role, SecondPassword))));

        Assert.Contains($"it is a member of {predefined}", error.Message, StringComparison.Ordinal);
        Assert.Equal(["1"], await ScalarsAsync(As(database, role, FirstPassword), "SELECT 1::text"));
    }

    // Ownership of the objects in a migrated schema was not checked, so an owner kept the right to alter, drop, or grant
    // them while the log said it could only change rows.
    [Theory]
    [InlineData("table", """ALTER TABLE stock."Items" OWNER TO {0}""", "table, view or sequence stock.\"Items\"")]
    [InlineData("sequence", "CREATE SEQUENCE stock.tickets; ALTER SEQUENCE stock.tickets OWNER TO {0}", "table, view or sequence stock.tickets")]
    [InlineData("view", "CREATE VIEW stock.names AS SELECT 1 AS one; ALTER VIEW stock.names OWNER TO {0}", "table, view or sequence stock.names")]
    [InlineData("function", "CREATE FUNCTION stock.one() RETURNS int LANGUAGE sql AS 'SELECT 1'; ALTER FUNCTION stock.one() OWNER TO {0}", "function stock.one")]
    public async Task TheOwnerOfAnObjectInAMigratedSchemaIsRefused(string kind, string makeOwner, string owned)
    {
        var database = await _server.CreateDatabaseAsync(Token);
        var role = $"{RoleName}_owns_{kind}";
        await RunAsync(TestHosts.MigrationHost(database, Role(role, FirstPassword)));
        await ExecuteAsync(database, string.Format(CultureInfo.InvariantCulture, makeOwner, role));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => RunAsync(TestHosts.MigrationHost(database, Role(role, SecondPassword))));

        Assert.Contains($"it owns, or is a member of the owner of, {owned}", error.Message, StringComparison.Ordinal);
        Assert.Equal(["1"], await ScalarsAsync(As(database, role, FirstPassword), "SELECT 1::text"));
    }

    // Alone, because every database on the server shares its roles, and other tests make some.
    [Fact(DisableParallelization = true)]
    public async Task WithNeitherARoleNameNorAPasswordTheJobMigratesAndMakesNoRole()
    {
        var database = await _server.CreateDatabaseAsync(Token);
        var roles = await ScalarsAsync(database, "SELECT rolname::text FROM pg_roles ORDER BY 1");

        await RunAsync(TestHosts.MigrationHost(database));

        Assert.Equal(roles, await ScalarsAsync(database, "SELECT rolname::text FROM pg_roles ORDER BY 1"));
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

        Assert.Contains("Persistence:ApplicationRole:Name must be set when Persistence:ApplicationRole:Password is", error.Message, StringComparison.Ordinal);
    }

    // A role name without its password, such as when the password's secret did not reach the job, only logged a warning,
    // so the job succeeded without granting the role the tables the latest migrations added.
    [Fact]
    public void ARoleNameWithoutAPasswordIsRefused()
    {
        var builder = TestHosts.Builder("Host=unused", new() { ["Persistence:ApplicationRole:Name"] = RoleName });

        var error = Assert.Throws<InvalidOperationException>(builder.AddPostgresMigrationJob);

        Assert.Contains("Persistence:ApplicationRole:Password must be set when Persistence:ApplicationRole:Name is", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AContextAddedTwiceIsRefused()
    {
        var services = new ServiceCollection().AddPostgresMigration<OrdersContext>();

        var error = Assert.Throws<InvalidOperationException>(services.AddPostgresMigration<OrdersContext>);

        Assert.Contains(nameof(OrdersContext), error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AContextAddedOnTheBuilderIsMigratedAndTheBuilderReturned()
    {
        var builder = TestHosts.Builder("Host=unused");

        var returned = builder.AddPostgresMigration<StockContext>().AddPostgresMigration<OrdersContext>();

        Assert.Same(builder, returned);
        Assert.Equal([typeof(StockContext), typeof(OrdersContext)], builder.Services.MigratedContexts());
        Assert.Throws<InvalidOperationException>(builder.AddPostgresMigration<OrdersContext>);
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

    private static HostApplicationBuilder MigrationHost(string database, string role, PostgresMigration orders)
    {
        var builder = TestHosts.Builder(database, Role(role, FirstPassword));
        builder.AddPostgresContext<OrdersContext>(TestHosts.Orders);
        builder.AddPostgresContext<StockContext>(TestHosts.Stock);
        builder.AddPostgresMigration<OrdersContext>(orders);
        builder.AddPostgresMigration<StockContext>();
        builder.AddPostgresMigrationJob();
        return builder;
    }

    private static HostApplicationBuilder KeyringMigrationHost(string database, string role, PostgresMigration? migration = null)
    {
        var builder = TestHosts.Builder(database, Role(role, FirstPassword));
        builder.AddPostgresContext<KeyringContext>(Keyring);
        builder.Services.AddPostgresMigration<KeyringContext>(migration ?? new PostgresMigration());
        builder.AddPostgresDataProtectionKeys<KeyringContext>(new SharedDataProtection());
        builder.AddPostgresMigrationJob();
        return builder;
    }

    private static AuthenticationTicket Ticket() =>
        new(
            new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, Ada)], "test")),
            new AuthenticationProperties { ExpiresUtc = TimeProvider.System.GetUtcNow().AddHours(1) },
            "test");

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
