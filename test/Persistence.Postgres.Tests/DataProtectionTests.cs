using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Meadowlark.Foundation.Persistence.Postgres.DataProtection;
using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;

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

    [Fact]
    public async Task TheStoredKeysReachAYearAheadEachTakingOverBeforeTheLastExpires()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 6, 9, 0, 0, TimeSpan.Zero));
        var database = await CreateVaultAsync(stock: false);
        using var job = KeyJob(database, time);

        job.Services.GetRequiredService<DataProtectionKeyStock>().Fill();

        var keys = Keys(job);
        Assert.Equal(time.GetUtcNow(), keys[0].ActivationDate);
        Assert.True(keys[^1].ExpirationDate >= time.GetUtcNow() + DataProtectionKeyStock.Ahead);
        foreach (var (before, after) in keys.Zip(keys.Skip(1)))
        {
            Assert.Equal(before.ExpirationDate - DataProtectionKeyStock.Overlap, after.ActivationDate);
        }
    }

    [Fact]
    public async Task ARunWithAYearStillAheadStoresNothingAndALaterOneTopsUp()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 6, 9, 0, 0, TimeSpan.Zero));
        var database = await CreateVaultAsync(stock: false);
        using var job = KeyJob(database, time);
        var stock = job.Services.GetRequiredService<DataProtectionKeyStock>();
        stock.Fill();
        var first = Keys(job).Count;

        stock.Fill();
        Assert.Equal(first, Keys(job).Count);

        time.Advance(TimeSpan.FromDays(100));
        stock.Fill();
        var keys = Keys(job);
        Assert.True(keys.Count > first);
        Assert.True(keys[^1].ExpirationDate >= time.GetUtcNow() + DataProtectionKeyStock.Ahead);
    }

    [Fact]
    public async Task OnceEveryKeyIsRevokedTheNextRunStartsANewKeyNow()
    {
        var time = new FakeTimeProvider(TimeProvider.System.GetUtcNow());
        var database = await CreateVaultAsync(stock: false);
        using var job = KeyJob(database, time);
        var stock = job.Services.GetRequiredService<DataProtectionKeyStock>();
        stock.Fill();
        // ASP.NET dates a key's creation by the system clock, or by its activation if earlier, and revokes the keys
        // created before the revocation; the next run comes after it.
        job.Services.GetRequiredService<IKeyManager>().RevokeAllKeys(TimeProvider.System.GetUtcNow(), "test");
        time.Advance(TimeSpan.FromMinutes(1));

        stock.Fill();

        var usable = Keys(job).Where(key => !key.IsRevoked).ToList();
        Assert.Equal(time.GetUtcNow(), usable[0].ActivationDate);
        Assert.True(usable[^1].ExpirationDate >= time.GetUtcNow() + DataProtectionKeyStock.Ahead);
    }

    // ASP.NET would read the keys as the job starts, before the job has made their table, and log the failure.
    [Fact]
    public void TheJobDoesNotReadTheKeysAsItStarts()
    {
        using var job = KeyJob("Host=unused");

        Assert.DoesNotContain(
            job.Services.GetServices<IHostedService>(),
            service => service.GetType().Assembly == typeof(IKeyManager).Assembly);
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

    private static List<IKey> Keys(IHost host) =>
        [.. host.Services.GetRequiredService<IKeyManager>().GetAllKeys().OrderBy(key => key.ActivationDate)];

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
            builder.AddPostgresDataProtection<VaultContext>(protection => protection.ProtectKeysWithCertificate(certificate));
        }

        return builder.Build();
    }

    // The part of the migration job that stores the keys.
    private static IHost KeyJob(string connectionString, TimeProvider? time = null, X509Certificate2? certificate = null)
    {
        var builder = Builder(connectionString, "migrations", AppContext.BaseDirectory);
        if (certificate is null)
        {
            builder.AddPostgresDataProtectionKeys<VaultContext>();
        }
        else
        {
            builder.AddPostgresDataProtectionKeys<VaultContext>(protection => protection.ProtectKeysWithCertificate(certificate));
        }

        if (time is not null)
        {
            builder.Services.AddSingleton(time);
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
            job.Services.GetRequiredService<DataProtectionKeyStock>().Fill();
        }

        return database;
    }
}
