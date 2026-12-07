using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Meadowlark.Foundation.DataProtection.DependencyInjection;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.DataProtection.Tests;

public sealed class ConfigurationTests : IDisposable
{
    private const string Production = "Production";
    private const string KeyVaultWay = "AzureKeyVault";
    private const string KeyIdSetting = "KeyId";
    private const string KeyId = "https://vault.example/keys/data-protection";
    private const string UnknownWay = "Rot13";
    private const string CertificatePassword = "test-password";
    private const string ConfiguredName = "Factor";
    private const string NameInCode = "Ledger";
    private const string Purpose = "stored tokens";
    private const string Token = "refresh-token";

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "foundation-tests", Guid.NewGuid().ToString("N"));

    public ConfigurationTests() => Directory.CreateDirectory(_directory);

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public void OutsideDevelopmentAnUnsetProtectionRefusesToStartNamingTheKnownWays()
    {
        var builder = Builder(Production, []);

        var error = Assert.Throws<InvalidOperationException>(() => Register(builder, SharedDataProtection.FromConfiguration(builder, KeyVault(_ => { }))));

        Assert.Contains("DataProtection:Protection is not set", error.Message, StringComparison.Ordinal);
        Assert.Contains("Certificate, AzureKeyVault", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TheSettingsAreCheckedOnlyWhenDataProtectionIsRegistered()
    {
        var builder = Builder(Production, []);

        var protection = SharedDataProtection.FromConfiguration(builder, KeyVault(_ => { }));

        Assert.NotNull(protection.Protect);
    }

    [Fact]
    public void InDevelopmentAnUnsetProtectionLeavesTheKeysUnencrypted()
    {
        var builder = Builder(Environments.Development, []);

        using var services = Register(builder, SharedDataProtection.FromConfiguration(builder)).BuildServiceProvider();

        Assert.Null(services.GetRequiredService<IOptions<KeyManagementOptions>>().Value.XmlEncryptor);
    }

    [Fact]
    public void AProtectionNamingNoKnownWayRefusesToStartNamingItAndTheKnownWays()
    {
        var builder = Builder(Environments.Development, new() { ["DataProtection:Protection"] = UnknownWay });

        var error = Assert.Throws<InvalidOperationException>(() => Register(builder, SharedDataProtection.FromConfiguration(builder, KeyVault(_ => { }))));

        Assert.Equal($"DataProtection:Protection is {UnknownWay}, which is none of: Certificate, AzureKeyVault.", error.Message);
    }

    [Fact]
    public void TheCertificateWayWithoutAPathRefusesToStartNamingTheSetting()
    {
        var builder = Builder(Production, new() { ["DataProtection:Protection"] = "Certificate" });

        var error = Assert.Throws<InvalidOperationException>(() => Register(builder, SharedDataProtection.FromConfiguration(builder)));

        Assert.Equal("DataProtection:CertificatePath is not set, and DataProtection:Protection Certificate needs it.", error.Message);
    }

    [Fact]
    public void AGivenWayWithoutASettingItNeedsRefusesToStartNamingTheSetting()
    {
        var builder = Builder(Production, new() { ["DataProtection:Protection"] = KeyVaultWay });

        var error = Assert.Throws<InvalidOperationException>(() => Register(builder, SharedDataProtection.FromConfiguration(builder, KeyVault(_ => { }))));

        Assert.Equal("DataProtection:KeyId is not set, and DataProtection:Protection AzureKeyVault needs it.", error.Message);
    }

    [Fact]
    public void AGivenWayIsChosenIgnoringCaseAndReadsItsSettingsFromTheSection()
    {
        var builder = Builder(Production, new()
        {
            ["DataProtection:Protection"] = "azurekeyvault",
            ["DataProtection:KeyId"] = KeyId,
        });
        string? read = null;

        var protection = SharedDataProtection.FromConfiguration(builder, KeyVault(section => read = section[KeyIdSetting]));
        Register(builder, protection);

        Assert.Equal(KeyId, read);
    }

    [Fact]
    public void AGivenWayCannotTakeTheNameOfTheBuiltInCertificate()
    {
        var builder = Builder(Production, []);
        var ways = new Dictionary<string, KeyProtectionWay> { ["certificate"] = new() { Protect = (_, _) => { } } };

        Assert.Throws<ArgumentException>(() => SharedDataProtection.FromConfiguration(builder, ways));
    }

    // A process given the same settings must read the keys another stored, and the stored keys must not be in the clear.
    [Fact]
    public void TheCertificateWayEncryptsTheStoredKeysWithThePfxFileItNames()
    {
        var path = Path.Combine(_directory, "data-protection.pfx");
        using (var certificate = SelfSignedCertificate())
        {
            File.WriteAllBytes(path, certificate.Export(X509ContentType.Pfx, CertificatePassword));
        }

        var settings = new Dictionary<string, string?>
        {
            ["DataProtection:Protection"] = "Certificate",
            ["DataProtection:CertificatePath"] = path,
            ["DataProtection:CertificatePassword"] = CertificatePassword,
            ["DataProtection:ApplicationName"] = ConfiguredName,
        };
        var store = new MemoryKeys();
        var jobBuilder = Builder(Production, settings, "Migrations");
        jobBuilder.AddDataProtectionKeyStock(SharedDataProtection.FromConfiguration(jobBuilder), _ => store);
        using (var job = jobBuilder.Build())
        {
            job.Services.GetRequiredService<IDataProtectionKeyStock>().Fill();
        }

        var apiBuilder = Builder(Production, settings, "Api");
        apiBuilder.AddSharedDataProtection(SharedDataProtection.FromConfiguration(apiBuilder), _ => store);
        using var api = apiBuilder.Build();
        var protector = api.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector(Purpose);

        Assert.Equal(Token, protector.Unprotect(protector.Protect(Token)));
        Assert.All(store.GetAllElements(), key => Assert.Contains("encryptedSecret", key.ToString(), StringComparison.Ordinal));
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

    private static Dictionary<string, KeyProtectionWay> KeyVault(Action<IConfigurationSection> protect) =>
        new()
        {
            [KeyVaultWay] = new() { RequiredSettings = [KeyIdSetting], Protect = (_, section) => protect(section) },
        };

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

    // Runs the way the settings chose, as registering data protection with the result does.
    private static IServiceCollection Register(HostApplicationBuilder builder, SharedDataProtection protection)
    {
        Assert.NotNull(protection.Protect);
        protection.Protect(builder.Services.AddDataProtection());
        return builder.Services;
    }
}
