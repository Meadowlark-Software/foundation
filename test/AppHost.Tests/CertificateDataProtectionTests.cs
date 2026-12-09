using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;

namespace Meadowlark.Foundation.AppHost.Tests;

/// <summary>What <c>WithCertificateDataProtection</c> gives a service, read from the files Aspire's publishers write.</summary>
public sealed class CertificateDataProtectionTests
{
    private const string Api = "orders-api";
    private const string Worker = "orders-worker";
    private const string Environment = "orders-env";
    private const string ComposeFile = "docker-compose.yaml";

    [Fact]
    public async Task PublishedToComposeTheServiceReadsTheMountedCertificateWithItsSecretPassword()
    {
        var files = await PublishToComposeAsync();

        var api = ComposeService(files[ComposeFile], Api);
        Assert.Contains("DataProtection__Protection: \"Certificate\"", api, StringComparison.Ordinal);
        Assert.Contains("DataProtection__CertificatePath: \"/run/secrets/data-protection.pfx\"", api, StringComparison.Ordinal);
        Assert.Contains("DataProtection__CertificatePassword: \"${DATA_PROTECTION_CERTIFICATE_PASSWORD}\"", api, StringComparison.Ordinal);
        Assert.Contains(
            """
                volumes:
                  - type: "bind"
                    target: "/run/secrets/data-protection.pfx"
                    source: "${DATA_PROTECTION_CERTIFICATE_FILE}"
                    read_only: true
            """,
            api,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task PublishedToComposeEveryServiceSharesTheOneCertificate()
    {
        var files = await PublishToComposeAsync();

        var worker = ComposeService(files[ComposeFile], Worker);
        Assert.Contains("source: \"${DATA_PROTECTION_CERTIFICATE_FILE}\"", worker, StringComparison.Ordinal);
        Assert.Contains("DataProtection__CertificatePassword: \"${DATA_PROTECTION_CERTIFICATE_PASSWORD}\"", worker, StringComparison.Ordinal);
    }

    [Fact]
    public void PublishedThePasswordIsASecretParameterAndTheFileIsNot()
    {
        var builder = Model.CreatePublishBuilder();

        builder.AddDotnetProject(Api, Model.ApiProject).WithCertificateDataProtection();
        builder.AddDotnetProject(Worker, Model.ApiProject).WithCertificateDataProtection();

        var parameters = builder.Resources.OfType<ParameterResource>().ToDictionary(parameter => parameter.Name, StringComparer.Ordinal);
        Assert.True(parameters[CertificateDataProtectionBuilderExtensions.CertificatePasswordParameter].Secret);
        Assert.False(parameters[CertificateDataProtectionBuilderExtensions.CertificateFileParameter].Secret);
    }

    [Fact]
    public async Task PublishedToContainerAppsNothingChangesAndThePublishSucceeds()
    {
        // A Compose customization on a service no Compose environment publishes stops the publish.
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddAzureContainerAppEnvironment(Environment);
            builder.AddDotnetProject(Api, Model.ApiProject).WithCertificateDataProtection();
        });

        Assert.DoesNotContain("DataProtection__", files[$"{Api}/{Api}.bicep"], StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunHereNothingChanges()
    {
        var builder = Model.CreateBuilder();
        var api = builder.AddDotnetProject(Api, Model.ApiProject).WithCertificateDataProtection();

        var environment = await Model.EnvironmentAsync(api.Resource);

        Assert.DoesNotContain(environment.Keys, key => key.StartsWith("DataProtection__", StringComparison.Ordinal));
        Assert.DoesNotContain(builder.Resources, resource => resource.Name.StartsWith("data-protection-", StringComparison.Ordinal));
    }

    private static Task<IReadOnlyDictionary<string, string>> PublishToComposeAsync() => Model.PublishAsync(builder =>
    {
        builder.AddDockerComposeEnvironment(Environment);
        builder.AddDotnetProject(Api, Model.ApiProject).WithCertificateDataProtection();
        builder.AddDotnetProject(Worker, Model.ApiProject).WithCertificateDataProtection();
    });

    // The service's own lines of the Compose file: from its name to the next line indented as little.
    private static string ComposeService(string compose, string name)
    {
        var start = compose.IndexOf($"\n  {name}:\n", StringComparison.Ordinal);
        Assert.True(start >= 0, $"The Compose file has no service {name}:\n{compose}");
        var lines = compose[(start + 1)..].Split('\n');
        var own = lines.Skip(1).TakeWhile(line => line.StartsWith("    ", StringComparison.Ordinal));
        return string.Join('\n', [lines[0], .. own]);
    }
}
