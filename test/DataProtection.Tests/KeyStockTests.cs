using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Meadowlark.Foundation.DataProtection.DependencyInjection;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;

namespace Meadowlark.Foundation.DataProtection.Tests;

public sealed class KeyStockTests
{
    private const string Purpose = "stored tokens";
    private const string Token = "refresh-token";
    private const string SharedName = "Factor";

    private static readonly DateTimeOffset Now = new(2026, 12, 6, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void TheStoredKeysReachAYearAheadEachTakingOverBeforeTheLastExpires()
    {
        var time = new FakeTimeProvider(Now);
        using var job = Job(new MemoryKeys(), new SharedDataProtection(), time);

        job.Services.GetRequiredService<IDataProtectionKeyStock>().Fill();

        var keys = Keys(job);
        Assert.Equal(Now, keys[0].ActivationDate);
        Assert.True(keys[^1].ExpirationDate >= Now + YearAheadKeyStock.Ahead);
        foreach (var (before, after) in keys.Zip(keys.Skip(1)))
        {
            Assert.Equal(before.ExpirationDate - YearAheadKeyStock.Overlap, after.ActivationDate);
        }
    }

    [Fact]
    public void ARunWithAYearStillAheadStoresNothingAndALaterOneTopsUp()
    {
        var time = new FakeTimeProvider(Now);
        var store = new MemoryKeys();
        using var job = Job(store, new SharedDataProtection(), time);
        var stock = job.Services.GetRequiredService<IDataProtectionKeyStock>();
        stock.Fill();
        var first = store.Count;

        stock.Fill();
        Assert.Equal(first, store.Count);

        time.Advance(TimeSpan.FromDays(100));
        stock.Fill();
        Assert.True(store.Count > first);
        Assert.True(Keys(job)[^1].ExpirationDate >= time.GetUtcNow() + YearAheadKeyStock.Ahead);
    }

    [Fact]
    public void OnceEveryKeyIsRevokedTheNextRunStartsANewKeyNow()
    {
        var time = new FakeTimeProvider(TimeProvider.System.GetUtcNow());
        using var job = Job(new MemoryKeys(), new SharedDataProtection(), time);
        var stock = job.Services.GetRequiredService<IDataProtectionKeyStock>();
        stock.Fill();
        // ASP.NET dates a key's creation by the system clock, or by its activation if earlier, and revokes the keys
        // created before the revocation; the next run comes after it.
        job.Services.GetRequiredService<IKeyManager>().RevokeAllKeys(TimeProvider.System.GetUtcNow(), "test");
        time.Advance(TimeSpan.FromMinutes(1));

        stock.Fill();

        var usable = Keys(job).Where(key => !key.IsRevoked).ToList();
        Assert.Equal(time.GetUtcNow(), usable[0].ActivationDate);
        Assert.True(usable[^1].ExpirationDate >= time.GetUtcNow() + YearAheadKeyStock.Ahead);
    }

    // A process that could write to the store could add a key it knows and forge values with it.
    [Fact]
    public void AProcessThatReadsTheKeysMakesNone()
    {
        var store = new MemoryKeys();
        using var api = Reader(store, new SharedDataProtection(), "Api");

        Assert.ThrowsAny<CryptographicException>(() => Protector(api).Protect(Token));
        Assert.Equal(0, store.Count);
    }

    [Fact]
    public void ProcessesGivenTheSameApplicationNameReadWhatEachOtherProtected()
    {
        var store = Stocked(new SharedDataProtection { ApplicationName = SharedName });
        using var api = Reader(store, new SharedDataProtection { ApplicationName = SharedName }, "Api");
        using var worker = Reader(store, new SharedDataProtection { ApplicationName = SharedName }, "Worker");

        Assert.Equal(Token, Protector(worker).Unprotect(Protector(api).Protect(Token)));
    }

    [Fact]
    public void ProcessesWithoutAnApplicationNameAreKeptApartByTheirHosts()
    {
        var store = Stocked(new SharedDataProtection());
        using var api = Reader(store, new SharedDataProtection(), "Api");
        using var worker = Reader(store, new SharedDataProtection(), "Worker");

        var protectedToken = Protector(api).Protect(Token);

        Assert.ThrowsAny<CryptographicException>(() => Protector(worker).Unprotect(protectedToken));
    }

    // Keys copied from a site that encrypted them another way once counted as a year of keys, so the job succeeded and left
    // the site with none that it could use.
    [Fact]
    public void KeysThatCannotBeDecryptedStopTheRunAndNothingIsStored()
    {
        using var old = SelfSignedCertificate();
        using var current = SelfSignedCertificate();
        var store = Stocked(ProtectedWith(old));
        var before = store.Count;
        using var job = Job(store, ProtectedWith(current), TimeProvider.System);

        var failure = Assert.Throws<InvalidOperationException>(job.Services.GetRequiredService<IDataProtectionKeyStock>().Fill);

        Assert.Contains($"{before} of the {before} unexpired keys", failure.Message, StringComparison.Ordinal);
        Assert.NotNull(failure.InnerException);
        Assert.Equal(before, store.Count);
    }

    // As when a previous certificate is removed before the last key that it encrypted has expired.
    [Fact]
    public void AKeyThatCanBeDecryptedButIsNotActiveYetDoesNotHideThatTheActiveOnesCannotBe()
    {
        using var old = SelfSignedCertificate();
        using var current = SelfSignedCertificate();
        var store = Stocked(ProtectedWith(old));
        AddKey(store, ProtectedWith(current), TimeProvider.System.GetUtcNow().AddDays(300));
        using var job = Job(store, ProtectedWith(current), TimeProvider.System);

        Assert.Throws<InvalidOperationException>(job.Services.GetRequiredService<IDataProtectionKeyStock>().Fill);
    }

    [Fact]
    public void WithOnlyAKeyThatIsNotActiveYetTheRunStartsANewKeyNow()
    {
        var store = new MemoryKeys();
        var time = new FakeTimeProvider(Now);
        AddKey(store, new SharedDataProtection(), Now.AddDays(300));
        using var job = Job(store, new SharedDataProtection(), time);

        job.Services.GetRequiredService<IDataProtectionKeyStock>().Fill();

        Assert.Equal(Now, Keys(job)[0].ActivationDate);
    }

    [Fact]
    public void KeysThatCannotBeDecryptedDoNotCountTowardTheYearBesideOneThatCan()
    {
        using var old = SelfSignedCertificate();
        using var current = SelfSignedCertificate();
        var store = Stocked(ProtectedWith(old));
        AddKey(store, ProtectedWith(current), TimeProvider.System.GetUtcNow());
        using var job = Job(store, ProtectedWith(current), TimeProvider.System);
        var before = store.Count;

        job.Services.GetRequiredService<IDataProtectionKeyStock>().Fill();

        Assert.True(store.Count > before);
        using var api = Reader(store, ProtectedWith(current), "Api");
        Assert.Equal(Token, Protector(api).Unprotect(Protector(api).Protect(Token)));
    }

    [Fact]
    public void ExpiredKeysThatCannotBeDecryptedDoNotStopTheRun()
    {
        using var old = SelfSignedCertificate();
        using var current = SelfSignedCertificate();
        var store = Stocked(ProtectedWith(old));
        var before = store.Count;
        var time = new FakeTimeProvider(TimeProvider.System.GetUtcNow().AddYears(2));
        using var job = Job(store, ProtectedWith(current), time);

        job.Services.GetRequiredService<IDataProtectionKeyStock>().Fill();

        Assert.True(store.Count > before);
    }

    // What the old store's keys protected, such as tokens kept in a database, must stay readable after the move.
    [Fact]
    public void KeysCopiedFromTheOldStoreStillReadWhatTheyProtected()
    {
        using var certificate = SelfSignedCertificate();
        var protection = ProtectedWith(certificate);
        var old = new MemoryKeys();
        var protectedToken = ProtectedBefore(old, protection);
        var store = new MemoryKeys();
        using var job = Job(store, protection, TimeProvider.System, old);

        job.Services.GetRequiredService<IDataProtectionKeyStock>().Fill();

        using var api = Reader(store, protection, "Api");
        Assert.Equal(Token, Protector(api).Unprotect(protectedToken));
    }

    [Fact]
    public void ACopyRunTwiceCopiesNothingNewAndKeepsARevocation()
    {
        var old = new MemoryKeys();
        Guid leaked;
        using (var before = Writer(old))
        {
            var keys = before.Services.GetRequiredService<IKeyManager>();
            leaked = keys.CreateNewKey(Now, Now.AddDays(90)).KeyId;
            keys.RevokeKey(leaked, "leaked");
        }

        var store = new MemoryKeys();
        using var job = Job(store, new SharedDataProtection(), new FakeTimeProvider(Now), old);
        var stock = job.Services.GetRequiredService<IDataProtectionKeyStock>();
        stock.Fill();
        var afterFirst = store.Count;

        stock.Fill();

        Assert.Equal(afterFirst, store.Count);
        Assert.True(Keys(job).Single(key => key.KeyId == leaked).IsRevoked);
    }

    // ASP.NET would read the keys as the process starts, which may be before the store is ready, and log the failure.
    [Fact]
    public void TheProcessThatStoresTheKeysDoesNotReadThemAsItStarts()
    {
        using var job = Job(new MemoryKeys(), new SharedDataProtection(), TimeProvider.System);

        Assert.DoesNotContain(
            job.Services.GetServices<IHostedService>(),
            service => service.GetType().Assembly == typeof(IKeyManager).Assembly);
    }

    // The hosts given this protection use the certificate, so it must outlive them.
    private static SharedDataProtection ProtectedWith(X509Certificate2 certificate) =>
        new() { ApplicationName = SharedName, Protect = builder => builder.ProtectKeysWithCertificate(certificate) };

    private static X509Certificate2 SelfSignedCertificate()
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=data protection test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        return request.CreateSelfSigned(TimeProvider.System.GetUtcNow().AddDays(-1), TimeProvider.System.GetUtcNow().AddDays(1));
    }

    private static List<IKey> Keys(IHost host) =>
        [.. host.Services.GetRequiredService<IKeyManager>().GetAllKeys().OrderBy(key => key.ActivationDate)];

    private static IDataProtector Protector(IHost host) =>
        host.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector(Purpose);

    private static MemoryKeys Stocked(SharedDataProtection protection)
    {
        var store = new MemoryKeys();
        using var job = Job(store, protection, TimeProvider.System);
        job.Services.GetRequiredService<IDataProtectionKeyStock>().Fill();
        return store;
    }

    private static void AddKey(MemoryKeys store, SharedDataProtection protection, DateTimeOffset activation)
    {
        using var writer = Job(store, protection, TimeProvider.System);
        writer.Services.GetRequiredService<IKeyManager>().CreateNewKey(activation, activation.AddDays(90));
    }

    // Protects a token as a service did before the move.
    private static string ProtectedBefore(MemoryKeys old, SharedDataProtection protection)
    {
        var builder = Builder("Api");
        var dataProtection = builder.Services.AddDataProtection().SetApplicationName(protection.ApplicationName!);
        builder.Services.Configure<KeyManagementOptions>(options => options.XmlRepository = old);
        protection.Protect?.Invoke(dataProtection);
        using var host = builder.Build();
        return Protector(host).Protect(Token);
    }

    private static IHost Writer(MemoryKeys store)
    {
        var builder = Builder("Api");
        builder.Services.AddDataProtection();
        builder.Services.Configure<KeyManagementOptions>(options => options.XmlRepository = store);
        return builder.Build();
    }

    private static IHost Reader(MemoryKeys store, SharedDataProtection protection, string hostName)
    {
        var builder = Builder(hostName);
        builder.AddSharedDataProtection(protection, _ => store);
        return builder.Build();
    }

    private static IHost Job(MemoryKeys store, SharedDataProtection protection, TimeProvider time, MemoryKeys? importFrom = null)
    {
        var builder = Builder("Migrations");
        if (importFrom is null)
        {
            builder.AddDataProtectionKeyStock(protection, _ => store);
        }
        else
        {
            builder.AddDataProtectionKeyStock(protection, _ => store, _ => importFrom);
        }

        builder.Services.AddSingleton(time);
        return builder.Build();
    }

    private static HostApplicationBuilder Builder(string hostName) =>
        Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings { ApplicationName = hostName });
}
