using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Meadowlark.Foundation.DataProtection;
using Meadowlark.Foundation.Persistence.Postgres.DataProtection;
using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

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

    // Whoever could write as the service could otherwise add a key they knew, and forge sessions with it.
    [Fact]
    public async Task AServiceMakesNoKeysOfItsOwn()
    {
        var database = await CreateVaultAsync(stock: false);
        using var shop = Process(database, "shop", AppContext.BaseDirectory);

        Assert.ThrowsAny<CryptographicException>(() => Protector(shop).Protect("ada"));
        Assert.Empty(await StoredKeysAsync(shop));
    }

    // ASP.NET's own Redis store, or any other, stands in as the old store; a second run must not copy again what the table
    // already holds, read back from Postgres.
    [Fact]
    public async Task KeysCopiedIntoTheTableStillReadWhatTheyProtectedAndAreCopiedOnce()
    {
        var old = new MemoryXmlStore();
        string protectedText;
        using (var before = OldService(old))
        {
            protectedText = Protector(before).Protect("ada");
        }

        var database = await CreateVaultAsync(stock: false);
        using var job = KeyJob(database, importFrom: old);
        var stock = job.Services.GetRequiredService<IDataProtectionKeyStock>();
        stock.Fill();
        var stored = (await StoredKeysAsync(job)).Count;

        stock.Fill();

        Assert.Equal(stored, (await StoredKeysAsync(job)).Count);
        using var shop = Process(database, "shop", AppContext.BaseDirectory);
        Assert.Equal("ada", Protector(shop).Unprotect(protectedText));
    }

    [Fact]
    public async Task KeysEncryptedBeforeTheyAreStoredAreUnreadableInTheTable()
    {
        using var certificate = SelfSignedCertificate();
        var database = await CreateVaultAsync(certificate: certificate);
        using var first = Process(database, "shop", AppContext.BaseDirectory, certificate);
        using var second = Process(database, "shop", ParentOf(AppContext.BaseDirectory), certificate);

        var protectedText = Protector(first).Protect("ada");

        Assert.Equal("ada", Protector(second).Unprotect(protectedText));
        Assert.All(await StoredKeysAsync(first), stored =>
        {
            Assert.Contains("encryptedSecret", stored, StringComparison.Ordinal);
            Assert.DoesNotContain("<value>", stored, StringComparison.Ordinal);
        });
    }

    private static X509Certificate2 SelfSignedCertificate()
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=data protection test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        return request.CreateSelfSigned(TimeProvider.System.GetUtcNow().AddDays(-1), TimeProvider.System.GetUtcNow().AddDays(1));
    }

    private static async Task<List<string>> StoredKeysAsync(IHost host)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<VaultContext>().Database
            .SqlQueryRaw<string>($"select xml as \"Value\" from {VaultContext.Schema}.{DataProtectionModelBuilderExtensions.TableName}")
            .ToListAsync(Token);
    }

    private static IDataProtector Protector(IHost host) =>
        host.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector(Purpose);

    private static string ParentOf(string directory) =>
        Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(directory)) ?? throw new InvalidOperationException($"{directory} has no parent.");

    private static HostApplicationBuilder Builder(string connectionString, string applicationName, string contentRoot)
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
        return builder;
    }

    private static IHost Process(string connectionString, string applicationName, string contentRoot, X509Certificate2? certificate = null)
    {
        var builder = Builder(connectionString, applicationName, contentRoot);
        if (certificate is null)
        {
            builder.AddPostgresDataProtection<VaultContext>();
        }
        else
        {
            builder.AddPostgresDataProtection<VaultContext>(Protected(certificate));
        }

        return builder.Build();
    }

    private static SharedDataProtection Protected(X509Certificate2 certificate) =>
        new() { Protect = protection => protection.ProtectKeysWithCertificate(certificate) };

    // A service before the move, making its own keys in another store.
    private static IHost OldService(MemoryXmlStore old)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings { ApplicationName = "shop" });
        builder.Services.AddDataProtection().SetApplicationName("shop");
        builder.Services.Configure<KeyManagementOptions>(options => options.XmlRepository = old);
        return builder.Build();
    }

    // The part of the migration job that stores the keys.
    private static IHost KeyJob(string connectionString, X509Certificate2? certificate = null, MemoryXmlStore? importFrom = null)
    {
        var builder = Builder(connectionString, "migrations", AppContext.BaseDirectory);
        var protection = certificate is null ? new SharedDataProtection() : Protected(certificate);
        if (importFrom is null)
        {
            builder.AddPostgresDataProtectionKeys<VaultContext>(protection);
        }
        else
        {
            builder.AddPostgresDataProtectionKeys<VaultContext>(protection, _ => importFrom);
        }

        return builder.Build();
    }

    private async Task<string> CreateVaultAsync(bool stock = true, X509Certificate2? certificate = null)
    {
        var database = await _server.CreateDatabaseAsync(Token);
        using var job = KeyJob(database, certificate: certificate);
        await using (var scope = job.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<VaultContext>().Database.EnsureCreatedAsync(Token);
        }

        if (stock)
        {
            job.Services.GetRequiredService<IDataProtectionKeyStock>().Fill();
        }

        return database;
    }
}
