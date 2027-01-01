using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Meadowlark.Foundation.AppHost.Tests.Shared;
using static Meadowlark.Foundation.AppHost.Tests.Shared.PublishedText;

namespace Meadowlark.Foundation.AppHost.Tests;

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
    public async Task PublishedToComposeThePasswordIsASecretParameterAndTheFileIsNot()
    {
        var builder = Model.CreatePublishBuilder();
        builder.AddDockerComposeEnvironment(Environment);
        builder.AddDotnetProject(Api, Model.ApiProject).WithCertificateDataProtection();
        builder.AddDotnetProject(Worker, Model.ApiProject).WithCertificateDataProtection();

        await Model.StartingAsync(builder);

        var parameters = builder.Resources.OfType<ParameterResource>().ToDictionary(parameter => parameter.Name, StringComparer.Ordinal);
        Assert.True(parameters[CertificateDataProtectionBuilderExtensions.CertificatePasswordParameter].Secret);
        Assert.False(parameters[CertificateDataProtectionBuilderExtensions.CertificateFileParameter].Secret);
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
}
