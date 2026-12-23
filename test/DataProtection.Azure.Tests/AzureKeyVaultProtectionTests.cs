using Azure.Identity;
using Meadowlark.Foundation.DataProtection.DependencyInjection;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.DataProtection.Azure.Tests;

// No test reaches a vault: the encryptor and the credential make no calls until a key is wrapped.
public sealed class AzureKeyVaultProtectionTests
{
    private const string Production = "Production";
    private const string KeyId = "https://factor-vault.vault.azure.net/keys/data-protection";
    private const string PlainHttpKeyId = "http://factor-vault.vault.azure.net/keys/data-protection";
    private const string ClientId = "00000000-0000-0000-0000-000000000001";
    private const string Purpose = "session cookies";
    private const string Token = "refresh-token";

    // AppHost.Azure sets these names on each process; renaming one breaks every deployment it makes.
    [Fact]
    public void TheWayIsNamedAzureKeyVaultAndNeedsTheKeyVaultKeyId()
    {
        Assert.Equal("AzureKeyVault", AzureKeyVaultProtection.Name);
        Assert.Equal(["KeyVaultKeyId"], AzureKeyVaultProtection.Way.RequiredSettings);
    }

    [Fact]
    public async Task AHostBuildsStartsItsChecksAndMakesProtectorsWithNoKeyVaultSettings()
    {
        var builder = Builder(new() { ["DataProtection:Protection"] = AzureKeyVaultProtection.Name });
        builder.Services.AddOptions<KeyManagementOptions>().ValidateOnStart();
        builder.AddSharedDataProtection(AzureKeyVaultProtection.FromConfiguration(builder), _ => new MemoryKeys());
        using var host = builder.Build();

        await host.Services.GetRequiredService<IAsyncStartupValidator>().ValidateAsync(TestContext.Current.CancellationToken);

        Assert.NotNull(host.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector(Purpose));
    }

    [Fact]
    public void WithoutAKeyVaultKeyIdTheFirstUseOfTheKeysFailsNamingIt()
    {
        var builder = Builder(new() { ["DataProtection:Protection"] = AzureKeyVaultProtection.Name });
        builder.AddSharedDataProtection(AzureKeyVaultProtection.FromConfiguration(builder), _ => new MemoryKeys());
        using var host = builder.Build();

        var protector = host.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector(Purpose);

        var error = Record.Exception(() => protector.Protect(Token));
        while (error is not null and not InvalidOperationException)
        {
            error = error.InnerException;
        }

        Assert.Equal(
            "DataProtection:KeyVaultKeyId is not set, but DataProtection:Protection 'AzureKeyVault' requires it.",
            Assert.IsType<InvalidOperationException>(error).Message);
    }

    // ASP.NET's own read of the key ring as the host starts only logs a failure, so the service would otherwise start.
    [Theory]
    [InlineData(null, "DataProtection:KeyVaultKeyId is not set")]
    [InlineData(PlainHttpKeyId, $"DataProtection:KeyVaultKeyId is '{PlainHttpKeyId}', which is not the https URI")]
    public async Task AMisconfiguredDeploymentFailsToStartNamingTheSetting(string? keyId, string expected)
    {
        using var host = Started(keyId);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => host.StartAsync(TestContext.Current.CancellationToken));

        Assert.StartsWith(expected, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ADeploymentWithAKeyIdStartsWithoutReachingTheVault()
    {
        using var host = Started(KeyId);

        await host.StartAsync(TestContext.Current.CancellationToken);
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public void TheWayEncryptsNewKeysWithKeyVaultReadingTheKeyIdOnlyWhenTheEncryptorIsMade()
    {
        var settings = new ConfigurationManager();
        using var services = Registered(settings.GetSection("DataProtection"));
        settings.AddInMemoryCollection(new Dictionary<string, string?> { ["DataProtection:KeyVaultKeyId"] = KeyId });

        var options = new KeyManagementOptions();
        foreach (var configure in services.GetServices<IConfigureOptions<KeyManagementOptions>>())
        {
            configure.Configure(options);
        }

        Assert.Equal("AzureKeyVaultXmlEncryptor", options.XmlEncryptor?.GetType().Name);
    }

    [Fact]
    public void AKeyVaultKeyIdThatIsNotAnHttpsUriFailsNamingIt()
    {
        var settings = new ConfigurationManager();
        settings.AddInMemoryCollection(new Dictionary<string, string?> { ["DataProtection:KeyVaultKeyId"] = PlainHttpKeyId });
        using var services = Registered(settings.GetSection("DataProtection"));

        var error = Assert.Throws<InvalidOperationException>(() =>
        {
            foreach (var configure in services.GetServices<IConfigureOptions<KeyManagementOptions>>())
            {
                configure.Configure(new KeyManagementOptions());
            }
        });

        Assert.StartsWith($"DataProtection:KeyVaultKeyId is '{PlainHttpKeyId}', which is not the https URI", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AManagedIdentityClientIdNamesTheIdentityTheProcessSignsInAs()
    {
        var section = Section(new() { ["DataProtection:ManagedIdentityClientId"] = ClientId });

        Assert.Equal(ClientId, AzureKeyVaultProtection.CredentialOptions(section).ManagedIdentityClientId);
    }

    // Azure's default reads AZURE_CLIENT_ID, which Aspire sets to each container's identity in Container Apps.
    [Fact]
    public void WithoutAManagedIdentityClientIdTheCredentialKeepsAzuresDefault()
    {
        var section = Section([]);

        Assert.Equal(
            new DefaultAzureCredentialOptions().ManagedIdentityClientId,
            AzureKeyVaultProtection.CredentialOptions(section).ManagedIdentityClientId);
    }

    [Fact]
    public void TheApplicationNameGivenInCodeWinsOverTheSetting()
    {
        var builder = Builder(new() { ["DataProtection:ApplicationName"] = "FromSettings" });

        Assert.Equal("FromCode", AzureKeyVaultProtection.FromConfiguration(builder, "FromCode").ApplicationName);
        Assert.Equal("FromSettings", AzureKeyVaultProtection.FromConfiguration(builder).ApplicationName);
    }

    private static IHost Started(string? keyId)
    {
        var builder = Builder(new()
        {
            ["DataProtection:Protection"] = AzureKeyVaultProtection.Name,
            ["DataProtection:KeyVaultKeyId"] = keyId,
        });
        builder.AddSharedDataProtection(AzureKeyVaultProtection.FromConfiguration(builder), _ => new MemoryKeys());
        return builder.Build();
    }

    private static ServiceProvider Registered(IConfigurationSection section)
    {
        var services = new ServiceCollection();
        AzureKeyVaultProtection.Way.Register(services.AddDataProtection(), section);
        return services.BuildServiceProvider();
    }

    private static IConfigurationSection Section(Dictionary<string, string?> settings) =>
        new ConfigurationBuilder().AddInMemoryCollection(settings).Build().GetSection("DataProtection");

    private static HostApplicationBuilder Builder(Dictionary<string, string?> settings)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings { ApplicationName = "Api", EnvironmentName = Production });
        builder.Configuration.AddInMemoryCollection(settings);
        return builder;
    }
}
