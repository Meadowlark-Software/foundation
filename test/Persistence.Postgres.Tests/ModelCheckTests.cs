using Meadowlark.Foundation.DataProtection;
using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

public sealed class BareContext : DbContext
{
    public BareContext(DbContextOptions<BareContext> options)
        : base(options)
    {
    }
}

public sealed class ModelCheckTests
{
    private static readonly PostgresContext Bare = new() { ConnectionStringName = TestHosts.OrdersConnection, ReadinessCheck = false };

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    // The host started, and the first read of the key ring failed with EF's "Cannot create a DbSet for
    // 'DataProtectionKeyRow'", which names a type the consumer cannot see.
    [Fact]
    public async Task KeysKeptInAContextWithNoKeysTableStopTheHostFromStartingNamingTheCallItLacks()
    {
        var builder = TestHosts.Builder("Host=unused");
        builder.AddPostgresContext<BareContext>(Bare);
        builder.AddPostgresDataProtection<BareContext>(new SharedDataProtection());
        using var host = builder.Build();

        var error = await Assert.ThrowsAsync<OptionsValidationException>(() => host.StartAsync(Token));

        Assert.Contains($"modelBuilder.HasDataProtectionKeys() in {nameof(BareContext)}.OnModelCreating", error.Message, StringComparison.Ordinal);
    }

    // The host started, and the first sign-in failed with EF's "Cannot create a DbSet for 'SessionRow'".
    [Fact]
    public async Task SessionsKeptInAContextWithNoSessionsTableStopTheHostFromStartingNamingTheCallItLacks()
    {
        var builder = TestHosts.Builder(
            "Host=unused",
            new() { ["Jobs:Off:0"] = SessionHostApplicationBuilderExtensions.SweeperJobName });
        builder.AddPostgresContext<BareContext>(Bare);
        builder.AddPostgresSessions<BareContext>();
        using var host = builder.Build();

        var error = await Assert.ThrowsAsync<OptionsValidationException>(() => host.StartAsync(Token));

        Assert.Contains($"modelBuilder.HasSessions() in {nameof(BareContext)}.OnModelCreating", error.Message, StringComparison.Ordinal);
    }
}
