using Meadowlark.Foundation.Hosting;
using Meadowlark.Foundation.Jobs;
using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Meadowlark.Foundation.Persistence.Postgres.Outbox;
using Meadowlark.Foundation.Persistence.Postgres.Sessions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

public sealed class SettingsRecordTests
{
    private const string OrdersDatabase = "orders-db";
    private const string OrdersMigrations = "Orders.Migrations";
    private const string RolePassword = "role-secret";

    [Fact]
    public void AContextReadsItsConnectionStringNameAndMigrationsAssemblyFromThePersistenceSection()
    {
        var configuration = Configuration(new()
        {
            ["Persistence:ConnectionStringName"] = OrdersDatabase,
            ["Persistence:MigrationsAssembly"] = OrdersMigrations,
        });

        var context = PostgresContext.FromConfiguration(configuration);

        Assert.Equal(new PostgresContext { ConnectionStringName = OrdersDatabase, MigrationsAssembly = OrdersMigrations }, context);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void AContextFromConfigurationHasNoMigrationsAssemblyWhenTheSectionLeavesItAbsentOrEmpty(string? assembly)
    {
        var configuration = Configuration(new()
        {
            ["Persistence:ConnectionStringName"] = OrdersDatabase,
            ["Persistence:MigrationsAssembly"] = assembly,
        });

        Assert.Null(PostgresContext.FromConfiguration(configuration).MigrationsAssembly);
    }

    [Fact]
    public void AContextFromConfigurationAcceptsTheApplicationRoleAndKeepsItsPasswordOutOfItsText()
    {
        var configuration = Configuration(new()
        {
            ["Persistence:ConnectionStringName"] = OrdersDatabase,
            ["Persistence:ApplicationRole:Name"] = "orders_app",
            ["Persistence:ApplicationRole:Password"] = RolePassword,
        });

        var context = PostgresContext.FromConfiguration(configuration);

        Assert.Equal(OrdersDatabase, context.ConnectionStringName);
        Assert.DoesNotContain(RolePassword, context.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void AContextFromConfigurationRefusesAKeyThePersistenceSectionDoesNotHave()
    {
        var configuration = Configuration(new()
        {
            ["Persistence:ConnectionStringName"] = OrdersDatabase,
            ["Persistence:ConnectionString"] = "Host=orders",
        });

        var error = Assert.Throws<InvalidOperationException>(() => PostgresContext.FromConfiguration(configuration));

        Assert.Contains("Persistence:ConnectionString is not a setting", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void AContextFromConfigurationRefusesAMissingOrEmptyConnectionStringName(string? name)
    {
        var configuration = Configuration(new() { ["Persistence:ConnectionStringName"] = name });

        var error = Assert.Throws<InvalidOperationException>(() => PostgresContext.FromConfiguration(configuration));

        Assert.Contains("Persistence:ConnectionStringName must be the name of a connection string", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AContextWithNoConnectionStringNameIsRefused()
    {
        var builder = TestHosts.Builder("Host=unused");

        var error = Assert.Throws<InvalidOperationException>(() => builder.AddPostgresContext<OrdersContext>(new PostgresContext()));

        Assert.Contains("OrdersContext:ConnectionStringName must be the name of a connection string", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AnOutboxNamesEverySettingOutOfRange()
    {
        var services = new ServiceCollection();

        var error = Assert.Throws<InvalidOperationException>(() => services.AddOutbox<ShopContext>(
            new OutboxSettings { BatchSize = 0, MaxAttempts = 0, LongestRetry = TimeSpan.FromSeconds(1) }));

        Assert.Contains("ShopContext:Outbox:JobName must be", error.Message, StringComparison.Ordinal);
        Assert.Contains("ShopContext:Outbox:BatchSize must be at least 1; it is 0", error.Message, StringComparison.Ordinal);
        Assert.Contains("ShopContext:Outbox:MaxAttempts must be at least 1; it is 0", error.Message, StringComparison.Ordinal);
        Assert.Contains("ShopContext:Outbox:LongestRetry must be at least FirstRetry", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 4)]
    [InlineData(3, 5)]
    [InlineData(1000, 5)]
    public void AnOutboxWaitsAsItsSettingsSay(int failures, int seconds)
    {
        var settings = new OutboxSettings { JobName = "shop-outbox", FirstRetry = TimeSpan.FromSeconds(2), LongestRetry = TimeSpan.FromSeconds(5) };

        Assert.Equal(TimeSpan.FromSeconds(seconds), OutboxDeliveryJob<ShopContext>.RetryAfter(settings, failures));
    }

    [Fact]
    public void AnOutboxsSettingsAreReadFromConfiguration()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Shop:Outbox:JobName"] = "shop-outbox",
            ["Shop:Outbox:FirstRetry"] = "00:00:30",
        }).Build();

        var settings = SettingsReader.Read<OutboxSettings>(configuration, "Shop:Outbox");

        Assert.Equal(new OutboxSettings { JobName = "shop-outbox", FirstRetry = TimeSpan.FromSeconds(30) }, settings);
    }

    [Fact]
    public void TheSessionSweeperIsNamedAndTimedAsItsSettingsSay()
    {
        var builder = TestHosts.Builder("Host=unused");
        builder.AddPostgresContext<DoorContext>(new PostgresContext { ConnectionStringName = TestHosts.OrdersConnection });

        builder.AddPostgresSessions<DoorContext>(new SessionSettings { SweeperJobName = "door-sweeper", RetryAfterFailure = TimeSpan.FromMinutes(1) });

        var schedule = Assert.Single(builder.Services.Select(descriptor => descriptor.ImplementationInstance).OfType<JobSchedule>());
        Assert.Equal(("door-sweeper", TimeSpan.FromMinutes(1)), (schedule.Name, schedule.RetryAfterFailure));
    }

    [Fact]
    public void SessionSettingsOutOfRangeAreRefused()
    {
        var builder = TestHosts.Builder("Host=unused");

        var error = Assert.Throws<InvalidOperationException>(
            () => builder.AddPostgresSessions<DoorContext>(new SessionSettings { SweepInterval = TimeSpan.Zero }));

        Assert.Contains("Sessions:SweepInterval must be longer than zero", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TheCollisionRetryTriesAsOftenAsItsSettingsSayWhereverTheyAreGiven(bool settingsFirst)
    {
        var builder = TestHosts.Builder("Host=unused");
        if (settingsFirst)
        {
            builder.AddPostgresServices(new CollisionRetrySettings { MaxAttempts = 2, WaitStep = TimeSpan.Zero });
        }

        builder.AddPostgresContext<OrdersContext>(TestHosts.Orders);
        if (!settingsFirst)
        {
            builder.AddPostgresServices(new CollisionRetrySettings { MaxAttempts = 2, WaitStep = TimeSpan.Zero });
        }

        await using var services = builder.Services.BuildServiceProvider();
        await using var scope = services.CreateAsyncScope();
        var attempts = 0;

        await Assert.ThrowsAsync<PostgresException>(() => scope.ServiceProvider.GetRequiredService<ICollisionRetry>().RunAsync(
            scope.ServiceProvider.GetRequiredService<OrdersContext>(),
            _ =>
            {
                attempts++;
                throw PostgresErrors.Collision(PostgresErrors.Deadlock);
            },
            TestContext.Current.CancellationToken));

        Assert.Equal(2, attempts);
    }

    [Fact]
    public void ACollisionRetryOutOfRangeIsRefused()
    {
        var error = Assert.Throws<InvalidOperationException>(
            () => new ServiceCollection().AddPostgresServices(new CollisionRetrySettings { MaxAttempts = 0 }));

        Assert.Contains("CollisionRetry:MaxAttempts must be at least 1; it is 0", error.Message, StringComparison.Ordinal);
    }

    private static IConfiguration Configuration(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();
}
