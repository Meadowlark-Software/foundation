using System.Security.Cryptography;
using Meadowlark.Foundation.Persistence.Postgres.DataProtection;
using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

/// <summary>A context in the <c>vault</c> schema that holds data protection keys; its tests create its table from the model.</summary>
public sealed class VaultContext : DbContext
{
    public const string Schema = "vault";

    public VaultContext(DbContextOptions<VaultContext> options)
        : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.HasDefaultSchema(Schema).HasDataProtectionKeys();
}

public sealed class DataProtectionTests
{
    private const string Purpose = "session cookies";

    private readonly PostgresServer _server;

    public DataProtectionTests(PostgresServer server)
    {
        _server = server;
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task EveryProcessOfAServiceReadsWhatAnyOfThemProtected()
    {
        var database = await CreateVaultAsync();
        using var first = Process(database, "shop", AppContext.BaseDirectory);
        using var second = Process(database, "shop", ParentOf(AppContext.BaseDirectory));

        var protectedText = Protector(first).Protect("ada");

        Assert.Equal("ada", Protector(second).Unprotect(protectedText));
        Assert.Equal(1, await KeysAsync(first));
    }

    [Fact]
    public async Task AnotherServiceCannotReadWhatThisOneProtected()
    {
        var database = await CreateVaultAsync();
        using var shop = Process(database, "shop", AppContext.BaseDirectory);
        using var stock = Process(database, "stock", AppContext.BaseDirectory);

        var protectedText = Protector(shop).Protect("ada");

        Assert.ThrowsAny<CryptographicException>(() => Protector(stock).Unprotect(protectedText));
    }

    private static IDataProtector Protector(IHost host) =>
        host.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector(Purpose);

    private static async Task<int> KeysAsync(IHost host)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<VaultContext>().Database
            .SqlQueryRaw<int>($"select count(*)::int as \"Value\" from {VaultContext.Schema}.{DataProtectionModelBuilderExtensions.TableName}")
            .SingleAsync(Token);
    }

    private static string ParentOf(string directory) =>
        Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(directory)) ?? throw new InvalidOperationException($"{directory} has no parent.");

    /// <summary>A host as one process of a service would build it, in the folder given.</summary>
    private static IHost Process(string connectionString, string applicationName, string contentRoot)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings
        {
            ApplicationName = applicationName,
            ContentRootPath = contentRoot,
        });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"ConnectionStrings:{TestHosts.OrdersConnection}"] = connectionString,
        });
        builder.AddPostgresContext<VaultContext>(new PostgresContext { ConnectionStringName = TestHosts.OrdersConnection });
        builder.AddPostgresDataProtection<VaultContext>();
        return builder.Build();
    }

    private async Task<string> CreateVaultAsync()
    {
        var database = await _server.CreateDatabaseAsync(Token);
        using var host = Process(database, "setup", AppContext.BaseDirectory);
        await using var scope = host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<VaultContext>().Database.EnsureCreatedAsync(Token);
        return database;
    }
}
