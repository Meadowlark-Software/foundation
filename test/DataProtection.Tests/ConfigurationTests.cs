using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Xml.Linq;
using Meadowlark.Foundation.DataProtection.DependencyInjection;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.DataProtection.XmlEncryption;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.DataProtection.Tests;

public sealed class ConfigurationTests : IDisposable
{
    private const string Production = "Production";
    private const string VaultWay = "Vault";
    private const string KeyIdSetting = "KeyId";
    private const string KeyId = "https://vault.example/keys/data-protection";
    private const string UnknownWay = "Rot13";
    private const string OtherWay = "Other";
    private const string CertificatePassword = "test-password";
    private const string ConfiguredName = "Factor";
    private const string NameInCode = "Ledger";
    private const string Purpose = "stored tokens";
    private const string Token = "refresh-token";

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "foundation-tests", Guid.NewGuid().ToString("N"));

    public ConfigurationTests() => Directory.CreateDirectory(_directory);

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    // A test that builds a service's host, and the build that writes its OpenAPI document, have no key material. The
    // cookie handler's options, checked on start, create the data protection provider and its key management options.
    [Fact]
    public async Task AHostBuildsStartsItsChecksAndMakesProtectorsWithNoneOfTheSettingsAWayNeeds()
    {
        var builder = Builder(Production, new() { ["DataProtection:Protection"] = VaultWay });
        var read = false;
        builder.Services.AddOptions<KeyManagementOptions>().ValidateOnStart();
        builder.AddSharedDataProtection(SharedDataProtection.FromConfiguration(builder, Vault(_ => read = true)), _ => new MemoryKeys());
        using var host = builder.Build();

        await host.Services.GetRequiredService<IAsyncStartupValidator>().ValidateAsync(TestContext.Current.CancellationToken);
        host.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector(Purpose);

        Assert.False(read);
    }

    [Fact]
    public void OutsideDevelopmentAnUnsetProtectionFailsTheFirstUseOfTheKeysNamingTheKnownWays()
    {
        using var host = Reader(Builder(Production, []), Vault(_ => { }));

        var error = FirstUseFails(host);

        Assert.Contains("DataProtection:Protection is not set", error.Message, StringComparison.Ordinal);
        Assert.Contains("Certificate, Vault", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void InDevelopmentAnUnsetProtectionLeavesTheKeysUnencrypted()
    {
        using var host = Reader(Builder(Environments.Development, []), []);

        Assert.Null(host.Services.GetRequiredService<IOptions<KeyManagementOptions>>().Value.XmlEncryptor);
    }

    [Fact]
    public void AProtectionNamingNoKnownWayFailsNamingItAndTheKnownWays()
    {
        using var host = Reader(Builder(Environments.Development, new() { ["DataProtection:Protection"] = UnknownWay }), Vault(_ => { }));

        var error = FirstUseFails(host);

        Assert.Equal($"DataProtection:Protection is '{UnknownWay}', which is not a known way. Set it to one of: Certificate, Vault.", error.Message);
    }

    // A misspelled PreviousCertificates was ignored, which left the keys that the old certificate encrypted unreadable.
    [Theory]
    [InlineData("PreviousCertificate:0:Path", "Nothing reads DataProtection:PreviousCertificate. Correct the name, or remove the setting.")]
    [InlineData("PreviousCertificates:0:Pasword", "Nothing reads DataProtection:PreviousCertificates:0:Pasword. Correct the name, or remove the setting.")]
    [InlineData("PreviousCertificates", "DataProtection:PreviousCertificates is a single value. Set the path of each previous certificate, such as DataProtection:PreviousCertificates:0:Path.")]
    public void ASettingThatNothingReadsFailsTheFirstUseOfTheKeysEvenInDevelopment(string key, string message)
    {
        using var host = Reader(Builder(Environments.Development, new() { [$"DataProtection:{key}"] = "old.pfx" }), []);

        Assert.Equal(message, FirstUseFails(host).Message);
    }

    [Fact]
    public void ASettingThatAnyGivenWayReadsIsAccepted()
    {
        var ways = new Dictionary<string, KeyProtectionWay>
        {
            [OtherWay] = new() { RequiredSettings = [KeyIdSetting], OptionalSettings = ["TenantId"], Register = (_, _) => { } },
        };
        var settings = new Dictionary<string, string?>
        {
            ["DataProtection:applicationname"] = ConfiguredName,
            ["DataProtection:KeyId"] = KeyId,
            ["DataProtection:tenantid"] = "a-tenant",
        };
        using var host = Reader(Builder(Environments.Development, settings), ways);

        Assert.Null(host.Services.GetRequiredService<IOptions<KeyManagementOptions>>().Value.XmlEncryptor);
    }

    [Fact]
    public void TheCertificateWayWithoutAPathFailsNamingTheSetting()
    {
        using var host = Reader(Builder(Production, new() { ["DataProtection:Protection"] = "Certificate" }), []);

        var error = FirstUseFails(host);

        Assert.Equal("DataProtection:CertificatePath is not set, but DataProtection:Protection 'Certificate' requires it.", error.Message);
    }

    [Fact]
    public void TheCertificateWayWithAPathThatIsNoPfxFileFailsToStoreKeysNamingThePath()
    {
        var path = Path.Combine(_directory, "missing.pfx");
        var settings = new Dictionary<string, string?> { ["DataProtection:Protection"] = "Certificate", ["DataProtection:CertificatePath"] = path };

        var error = Assert.Throws<InvalidOperationException>(() => StoreKeys(settings, new MemoryKeys(), []));

        Assert.StartsWith($"DataProtection:CertificatePath is '{path}', which could not be read as a PFX file", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AGivenWayWithoutASettingItNeedsFailsNamingTheSettingBeforeItsEncryptorIsMade()
    {
        var made = false;
        using var host = Reader(Builder(Production, new() { ["DataProtection:Protection"] = VaultWay }), Vault(_ => made = true));

        var error = FirstUseFails(host);

        Assert.Equal("DataProtection:KeyId is not set, but DataProtection:Protection 'Vault' requires it.", error.Message);
        Assert.False(made);
    }

    [Fact]
    public void AGivenWayIsChosenIgnoringCaseAndReadsItsSettingsWhenTheKeysAreFirstStored()
    {
        var builder = Builder(Production, new() { ["DataProtection:Protection"] = "vault" });
        string? read = null;
        var store = new MemoryKeys();
        builder.AddDataProtectionKeyStock(SharedDataProtection.FromConfiguration(builder, Vault(section => read = section[KeyIdSetting])), _ => store);
        using var job = builder.Build();

        // Set after the registration, as a test host's own settings may be.
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["DataProtection:KeyId"] = KeyId });
        job.Services.GetRequiredService<IDataProtectionKeyStock>().Fill();

        Assert.Equal(KeyId, read);
        Assert.All(store.GetAllElements(), key => Assert.Contains(nameof(NullXmlDecryptor), key.ToString(), StringComparison.Ordinal));
    }

    [Fact]
    public void OnlyTheChosenWayEncryptsTheKeysThoughEveryWayIsRegistered()
    {
        var builder = Builder(Production, new() { ["DataProtection:Protection"] = VaultWay, ["DataProtection:KeyId"] = KeyId });
        var ways = Vault(_ => { });
        ways[OtherWay] = new()
        {
            Register = (protection, _) =>
            {
                protection.Services.AddSingleton<OtherWayMarker>();
                protection.Services.Configure<KeyManagementOptions>(options => options.XmlEncryptor = new OtherWayEncryptor());
            },
        };
        var store = new MemoryKeys();
        builder.AddDataProtectionKeyStock(SharedDataProtection.FromConfiguration(builder, ways), _ => store);
        using var job = builder.Build();

        job.Services.GetRequiredService<IDataProtectionKeyStock>().Fill();

        Assert.All(store.GetAllElements(), key => Assert.Contains(nameof(NullXmlDecryptor), key.ToString(), StringComparison.Ordinal));
        Assert.NotNull(job.Services.GetService<OtherWayMarker>());
    }

    [Fact]
    public void AGivenWayCannotTakeTheNameOfTheBuiltInCertificate()
    {
        var builder = Builder(Production, []);
        var ways = new Dictionary<string, KeyProtectionWay> { ["certificate"] = new() { Register = (_, _) => { } } };

        Assert.Throws<ArgumentException>(() => SharedDataProtection.FromConfiguration(builder, ways));
    }

    // A process given the same settings must read the keys another stored, and the stored keys must not be in the clear.
    [Fact]
    public void TheCertificateWayEncryptsTheStoredKeysWithThePfxFileItNames()
    {
        var settings = CertificateSettings();
        var store = new MemoryKeys();
        StoreKeys(settings, store, []);

        var apiBuilder = Builder(Production, settings);
        apiBuilder.AddSharedDataProtection(SharedDataProtection.FromConfiguration(apiBuilder), _ => store);
        using var api = apiBuilder.Build();
        var protector = api.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector(Purpose);

        Assert.Equal(Token, protector.Unprotect(protector.Protect(Token)));
        Assert.All(store.GetAllElements(), key => Assert.Contains("encryptedSecret", key.ToString(), StringComparison.Ordinal));
    }

    // A deployment moving to another way keeps reading the keys the certificate encrypted while CertificatePath is set.
    [Fact]
    public void KeysTheCertificateEncryptedStayReadableAfterProtectionNamesAnotherWay()
    {
        var settings = CertificateSettings();
        var store = new MemoryKeys();
        StoreKeys(settings, store, []);
        var protectedBefore = Process(settings, store, []).Services.GetRequiredService<IDataProtectionProvider>().CreateProtector(Purpose).Protect(Token);

        settings["DataProtection:Protection"] = VaultWay;
        settings["DataProtection:KeyId"] = KeyId;
        using var api = Process(settings, store, Vault(_ => { }));

        Assert.Equal(Token, api.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector(Purpose).Unprotect(protectedBefore));
    }

    // Rotating CertificatePath would otherwise leave every key the old certificate encrypted unreadable.
    [Fact]
    public void KeysAPreviousCertificateEncryptedStayReadableAfterARotation()
    {
        var settings = CertificateSettings("old.pfx");
        var store = new MemoryKeys();
        StoreKeys(settings, store, []);
        string protectedBefore;
        using (var before = Process(settings, store, []))
        {
            protectedBefore = before.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector(Purpose).Protect(Token);
        }

        settings["DataProtection:PreviousCertificates:0:Path"] = settings["DataProtection:CertificatePath"];
        settings["DataProtection:PreviousCertificates:0:Password"] = CertificatePassword;
        settings["DataProtection:CertificatePath"] = WritePfx("new.pfx");
        using var api = Process(settings, store, []);

        Assert.Equal(Token, api.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector(Purpose).Unprotect(protectedBefore));
    }

    [Fact]
    public async Task AMisconfiguredDeploymentFailsToStartNamingTheSetting()
    {
        using var host = Reader(Builder(Production, new() { ["DataProtection:Protection"] = "Certificate" }), []);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => host.StartAsync(TestContext.Current.CancellationToken));

        Assert.Equal("DataProtection:CertificatePath is not set, but DataProtection:Protection 'Certificate' requires it.", error.Message);
    }

    [Fact]
    public async Task APreviousCertificateThatCannotBeReadFailsTheStartNamingIt()
    {
        var settings = CertificateSettings();
        var missing = Path.Combine(_directory, "missing.pfx");
        settings["DataProtection:PreviousCertificates:0:Path"] = missing;
        using var host = Process(settings, new MemoryKeys(), []);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => host.StartAsync(TestContext.Current.CancellationToken));

        Assert.StartsWith($"DataProtection:PreviousCertificates:0:Path is '{missing}', which could not be read", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AWellConfiguredDeploymentStarts()
    {
        using var host = Process(CertificateSettings(), new MemoryKeys(), []);

        await host.StartAsync(TestContext.Current.CancellationToken);
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    // A secret mounted a moment after the process starts would otherwise fail it until it restarted.
    [Fact]
    public void ACertificateThatCouldNotBeReadIsReadAgainOnTheNextUse()
    {
        var path = Path.Combine(_directory, "late.pfx");
        var settings = new Dictionary<string, string?>
        {
            ["DataProtection:Protection"] = "Certificate",
            ["DataProtection:CertificatePath"] = path,
            ["DataProtection:CertificatePassword"] = CertificatePassword,
        };
        var builder = Builder(Production, settings, "Migrations");
        builder.AddDataProtectionKeyStock(SharedDataProtection.FromConfiguration(builder), _ => new MemoryKeys());
        using var job = builder.Build();
        var stock = job.Services.GetRequiredService<IDataProtectionKeyStock>();
        Assert.Throws<InvalidOperationException>(stock.Fill);

        WritePfx("late.pfx");
        stock.Fill();
    }

    [Fact]
    public void AStoreThatCanDeleteKeysStillCanThroughTheCheck()
    {
        var builder = Builder(Environments.Development, []);
        builder.AddSharedDataProtection(SharedDataProtection.FromConfiguration(builder), _ => new DeletableMemoryKeys());
        using var host = builder.Build();

        Assert.IsAssignableFrom<IDeletableXmlRepository>(host.Services.GetRequiredService<IOptions<KeyManagementOptions>>().Value.XmlRepository);
    }

    [Fact]
    public void TheApplicationNameIsReadFromTheSection()
    {
        var builder = Builder(Environments.Development, new() { ["DataProtection:ApplicationName"] = ConfiguredName });

        Assert.Equal(ConfiguredName, SharedDataProtection.FromConfiguration(builder).ApplicationName);
    }

    [Fact]
    public void AnApplicationNameSetInCodeWinsOverTheSection()
    {
        var builder = Builder(Environments.Development, new() { ["DataProtection:ApplicationName"] = ConfiguredName });

        var protection = SharedDataProtection.FromConfiguration(builder) with { ApplicationName = NameInCode };

        Assert.Equal(NameInCode, protection.ApplicationName);
    }

    [Fact]
    public void WithoutAnApplicationNameInTheSectionItIsLeftToTheHost()
    {
        var builder = Builder(Environments.Development, []);

        Assert.Null(SharedDataProtection.FromConfiguration(builder).ApplicationName);
    }

    // Uses ASP.NET's encryptor that leaves the keys unencrypted, so no test needs a vault.
    private static Dictionary<string, KeyProtectionWay> Vault(Action<IConfigurationSection> encrypt) =>
        new(StringComparer.OrdinalIgnoreCase)
        {
            [VaultWay] = new()
            {
                RequiredSettings = [KeyIdSetting],
                Register = (protection, section) => protection.Services.AddSingleton<IConfigureOptions<KeyManagementOptions>>(_ =>
                {
                    encrypt(section);
                    return new ConfigureOptions<KeyManagementOptions>(options => options.XmlEncryptor = new NullXmlEncryptor());
                }),
            },
        };

    private Dictionary<string, string?> CertificateSettings(string file = "data-protection.pfx") =>
        new()
        {
            ["DataProtection:Protection"] = "Certificate",
            ["DataProtection:CertificatePath"] = WritePfx(file),
            ["DataProtection:CertificatePassword"] = CertificatePassword,
            ["DataProtection:ApplicationName"] = ConfiguredName,
        };

    private string WritePfx(string file)
    {
        var path = Path.Combine(_directory, file);
        using var certificate = SelfSignedCertificate();
        File.WriteAllBytes(path, certificate.Export(X509ContentType.Pfx, CertificatePassword));
        return path;
    }

    private static void StoreKeys(Dictionary<string, string?> settings, MemoryKeys store, Dictionary<string, KeyProtectionWay> ways)
    {
        var jobBuilder = Builder(Production, settings, "Migrations");
        jobBuilder.AddDataProtectionKeyStock(SharedDataProtection.FromConfiguration(jobBuilder, ways), _ => store);
        using var job = jobBuilder.Build();
        job.Services.GetRequiredService<IDataProtectionKeyStock>().Fill();
    }

    private static IHost Process(Dictionary<string, string?> settings, MemoryKeys store, Dictionary<string, KeyProtectionWay> ways)
    {
        var builder = Builder(Production, settings);
        builder.AddSharedDataProtection(SharedDataProtection.FromConfiguration(builder, ways), _ => store);
        return builder.Build();
    }

    private static X509Certificate2 SelfSignedCertificate()
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=data protection test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        return request.CreateSelfSigned(TimeProvider.System.GetUtcNow().AddDays(-1), TimeProvider.System.GetUtcNow().AddDays(1));
    }

    private static HostApplicationBuilder Builder(string environment, Dictionary<string, string?> settings, string hostName = "Api")
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings
        {
            ApplicationName = hostName,
            EnvironmentName = environment,
        });
        builder.Configuration.AddInMemoryCollection(settings);
        return builder;
    }

    private static IHost Reader(HostApplicationBuilder builder, Dictionary<string, KeyProtectionWay> ways)
    {
        builder.AddSharedDataProtection(SharedDataProtection.FromConfiguration(builder, ways), _ => new MemoryKeys());
        return builder.Build();
    }

    // Protecting a value is the first use of the keys, which ASP.NET reports as a failed cryptographic operation.
    private static InvalidOperationException FirstUseFails(IHost host)
    {
        var error = Record.Exception(() => host.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector(Purpose).Protect(Token));
        while (error is not null and not InvalidOperationException)
        {
            error = error.InnerException;
        }

        return Assert.IsType<InvalidOperationException>(error);
    }

    private sealed class OtherWayMarker;

    private sealed class DeletableMemoryKeys : IDeletableXmlRepository
    {
        public IReadOnlyCollection<XElement> GetAllElements() => [];

        public void StoreElement(XElement element, string friendlyName)
        {
        }

        public bool DeleteElements(Action<IReadOnlyCollection<IDeletableElement>> chooseElements) => true;
    }

    private sealed class OtherWayEncryptor : IXmlEncryptor
    {
        public EncryptedXmlInfo Encrypt(XElement plaintextElement) => throw new InvalidOperationException("The other way was not chosen.");
    }
}
