using Meadowlark.Foundation.DataProtection;
using Meadowlark.Foundation.Jobs;
using Meadowlark.Foundation.Persistence.Postgres.DataProtection;
using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

// The build that writes an API's document runs its Program.cs and starts the host, with no database. Before, the API
// needed a placeholder connection string there, and its keys and the sweeper's lock were read from whatever it named.
public sealed class ApiDocumentBuildTests
{
    private const string Database = "shop-db";
    private const string UnreachableDatabase = "Host=unreachable.invalid;Timeout=1";
    private const string Purpose = "session cookies";

    private static readonly PostgresContext Keyring = new() { ConnectionStringName = Database, HistorySchema = KeyringContext.Schema };

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AnApiStartsWithNoConnectionStringAndProtectsWithKeysKeptInMemory()
    {
        var protectCalled = false;

        // In that build, scheduled jobs have no host, which the Hosting package's tests check. This test cannot simulate
        // the build for the sweeper's registration, so the settings switch the sweeper off instead.
        var builder = Api(new Dictionary<string, string?> { [$"Jobs:{SessionHostApplicationBuilderExtensions.SweeperJobName}:Enabled"] = "false" });
        builder.AddPostgresDataProtection<KeyringContext>(new SharedDataProtection { Protect = _ => protectCalled = true }, writingApiDocument: true);
        builder.AddPostgresSessions<KeyringContext>();
        builder.AddPostgresJobLock(Database, writingApiDocument: true);
        using var host = builder.Build();

        await host.StartAsync(Token);
        var protector = host.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector(Purpose);
        var roundTrip = protector.Unprotect(protector.Protect("ada"));
        await host.StopAsync(Token);

        Assert.Equal("ada", roundTrip);
        Assert.IsType<MemoryXmlRepository>(host.Services.GetRequiredService<IOptions<KeyManagementOptions>>().Value.XmlRepository);
        Assert.False(protectCalled);
        Assert.IsNotType<PostgresJobLock>(host.Services.GetRequiredService<IJobLock>());
    }

    // A developer's own settings may name a database the build could otherwise reach.
    [Fact]
    public void AContextUsesNoConnectionStringThatIsSetAndHasNoReadinessCheck()
    {
        var builder = Api(new Dictionary<string, string?> { [$"ConnectionStrings:{Database}"] = UnreachableDatabase });
        using var host = builder.Build();
        using var scope = host.Services.CreateScope();

        var context = scope.ServiceProvider.GetRequiredService<KeyringContext>();

        Assert.NotNull(context.Model.FindEntityType(typeof(DataProtectionKeyRow)));
        Assert.Null(context.Database.GetConnectionString());
        Assert.Empty(host.Services.GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value.Registrations);
    }

    [Fact]
    public void OutsideTheBuildAContextUsesTheConnectionStringAndHasAReadinessCheck()
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { [$"ConnectionStrings:{Database}"] = UnreachableDatabase });
        builder.Services.AddPostgresContext<KeyringContext>(builder.Configuration, Keyring, writingApiDocument: false);
        using var host = builder.Build();
        using var scope = host.Services.CreateScope();

        Assert.Equal(UnreachableDatabase, scope.ServiceProvider.GetRequiredService<KeyringContext>().Database.GetConnectionString());
        Assert.Single(host.Services.GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value.Registrations);
    }

    private static HostApplicationBuilder Api(Dictionary<string, string?> settings)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Configuration.AddInMemoryCollection(settings);
        builder.Services.AddPostgresContext<KeyringContext>(builder.Configuration, Keyring, writingApiDocument: true);
        return builder;
    }
}
