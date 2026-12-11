using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Docker.Resources.ServiceNodes;
using Aspire.Hosting.Dotnet;
using Meadowlark.Foundation.AppHost.Tests.Shared;

namespace Meadowlark.Foundation.AppHost.Tests;

/// <summary>What Aspire's own publishers write for a service with health probes, read from the files they write.</summary>
public sealed class HealthProbePublishTests
{
    private const string Api = "orders-api";
    private const string Environment = "orders-env";
    private const string ApiBicep = $"{Api}/{Api}.bicep";
    private const string ComposeFile = "docker-compose.yaml";
    private const int OtherPort = 9091;
    private const string OwnHealthcheck = "pgrep dotnet";

    public static TheoryData<bool> CallOrders => [true, false];

    [Theory]
    [MemberData(nameof(CallOrders))]
    public async Task PublishedToContainerAppsTheHealthPortIsAnInternalMappingOn8081WhicheverIsCalledFirst(bool externalFirst)
    {
        // Container Apps takes one external endpoint, so a health endpoint marked external by WithExternalHttpEndpoints
        // stopped the publish with "Multiple external endpoints are not supported".
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddAzureContainerAppEnvironment(Environment);
            ExternalApi(builder, externalFirst);
        });

        var bicep = Squeezed(files[ApiBicep]);
        Assert.Contains("ingress:{external:true", bicep, StringComparison.Ordinal);
        Assert.Contains("additionalPortMappings:[{external:falsetargetPort:8081}]", bicep, StringComparison.Ordinal);
        Assert.Equal(2, Occurrences(bicep, "port:int('8081')"));
        Assert.Contains("name:'Health__Port'value:'8081'", bicep, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(CallOrders))]
    public async Task PublishedToComposeTheHealthPortIsExposedOnlyToTheNetworkWhicheverIsCalledFirst(bool externalFirst)
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddDockerComposeEnvironment(Environment);
            ExternalApi(builder, externalFirst);
        });

        var service = Squeezed(ComposeService(files[ComposeFile]));
        Assert.Contains("Health__Port:\"8081\"", service, StringComparison.Ordinal);
        Assert.Contains("ports:-\"${ORDERS_API_PORT}\"expose:-\"8081\"networks:", service, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PublishedToComposeTheServiceIsCheckedAliveWithBashNotCurl()
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddDockerComposeEnvironment(Environment);
            builder.AddDotnetProject(Api, Model.ApiProject).WithHealthProbes();
        });

        var service = ComposeService(files[ComposeFile]);
        Assert.Contains("healthcheck:", service, StringComparison.Ordinal);
        Assert.Contains("- \"bash\"", service, StringComparison.Ordinal);
        Assert.Contains(
            "exec 3<>/dev/tcp/127.0.0.1/8081 && printf 'GET /health/live HTTP/1.0\\\\r\\\\n\\\\r\\\\n' >&3 && head -n 1 <&3 | grep -q ' 200 '",
            service,
            StringComparison.Ordinal);
        Assert.DoesNotContain("curl", service, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AGivenPublishedPortIsWhereTheServiceListensAndIsAsked()
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddDockerComposeEnvironment(Environment);
            builder.AddDotnetProject(Api, Model.ApiProject).WithHealthProbes(new HealthProbeOptions { PublishedPort = OtherPort });
        });

        var service = ComposeService(files[ComposeFile]);
        Assert.Contains($"Health__Port: \"{OtherPort}\"", service, StringComparison.Ordinal);
        Assert.Contains($"- \"{OtherPort}\"", service, StringComparison.Ordinal);
        Assert.Contains($"/dev/tcp/127.0.0.1/{OtherPort} ", service, StringComparison.Ordinal);
        Assert.DoesNotContain("8081", service, StringComparison.Ordinal);
    }

    [Fact]
    public async Task APortTheAppHostMovesIsTheOneTheHealthcheckAsks()
    {
        // The healthcheck asked the port the options gave while Health__Port and expose followed the moved one, so the
        // service never turned healthy.
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddDockerComposeEnvironment(Environment);
            builder
                .AddDotnetProject(Api, Model.ApiProject)
                .WithHealthProbes()
                .WithEndpoint(HealthProbeBuilderExtensions.EndpointName, endpoint => endpoint.TargetPort = OtherPort);
        });

        var service = ComposeService(files[ComposeFile]);
        Assert.Contains($"Health__Port: \"{OtherPort}\"", service, StringComparison.Ordinal);
        Assert.Contains($"/dev/tcp/127.0.0.1/{OtherPort} ", service, StringComparison.Ordinal);
        Assert.DoesNotContain("8081", service, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AHealthPortThatIsAnotherEndpointsPortStopsThePublish()
    {
        var refusal = await Assert.ThrowsAsync<InvalidOperationException>(() => Model.PublishAsync(builder =>
        {
            builder.AddDockerComposeEnvironment(Environment);
            builder
                .AddDotnetProject(Api, Model.ApiProject)
                .WithHealthProbes(new HealthProbeOptions { PublishedPort = OtherPort })
                .WithEndpoint("http", endpoint => endpoint.TargetPort = OtherPort);
        }));

        Assert.Contains($"listens on port {OtherPort} in the container, as does its 'http' endpoint", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AHealthcheckTheAppHostSetsIsKept()
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddDockerComposeEnvironment(Environment);
            builder
                .AddDotnetProject(Api, Model.ApiProject)
                .WithHealthProbes()
                .PublishAsDockerComposeService((_, service) => service.Healthcheck = new Healthcheck { Test = ["CMD-SHELL", OwnHealthcheck], Timeout = "5s", Interval = "10s", Retries = 3, StartPeriod = "10s" });
        });

        var service = ComposeService(files[ComposeFile]);
        Assert.Contains(OwnHealthcheck, service, StringComparison.Ordinal);
        Assert.DoesNotContain("/dev/tcp", service, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PublishedToContainerAppsNoComposeHealthcheckIsAsked()
    {
        // A Compose customization on a service no Compose environment publishes stops the publish.
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddAzureContainerAppEnvironment(Environment);
            builder.AddDotnetProject(Api, Model.ApiProject).WithHealthProbes();
        });

        Assert.Contains(ApiBicep, files.Keys);
        Assert.DoesNotContain(ComposeFile, files.Keys);
    }

    private static IResourceBuilder<DotnetProjectResource> ExternalApi(IDistributedApplicationBuilder builder, bool externalFirst)
    {
        var api = builder.AddDotnetProject(Api, Model.ApiProject);
        return externalFirst ? api.WithExternalHttpEndpoints().WithHealthProbes() : api.WithHealthProbes().WithExternalHttpEndpoints();
    }

    // The service's own lines of the Compose file: from its name to the next line indented as little.
    private static string ComposeService(string compose)
    {
        var start = compose.IndexOf($"\n  {Api}:\n", StringComparison.Ordinal);
        Assert.True(start >= 0, $"The Compose file has no service {Api}:\n{compose}");
        var lines = compose[(start + 1)..].Split('\n');
        var own = lines.Skip(1).TakeWhile(line => line.StartsWith("    ", StringComparison.Ordinal));
        return string.Join('\n', [lines[0], .. own]);
    }

    // Bicep and YAML with no whitespace, so an assertion reads across lines without depending on the indentation.
    private static string Squeezed(string text) => string.Concat(text.Where(character => !char.IsWhiteSpace(character)));

    private static int Occurrences(string text, string part) => (text.Length - text.Replace(part, "", StringComparison.Ordinal).Length) / part.Length;
}
