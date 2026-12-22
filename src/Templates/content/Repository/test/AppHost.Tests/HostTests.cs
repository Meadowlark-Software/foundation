using System.Reflection;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using Meadowlark.Foundation.AppHost.Testing;

namespace Meadowlark.Starling.AppHost.Tests;

/// <summary>
/// Builds each host with the settings the app host publishes, so an invalid setting, or a service that cannot be created,
/// fails here and not in the deployment. No host runs, so nothing is migrated or connected to.
/// </summary>
public sealed class HostTests
{
    private const string AssemblyPrefix = "Meadowlark.Starling.";

    // The settings the app host leaves to the deployment: the sign-in provider and the network of the proxy in front of the
    // API. Remove a setting here once src/AppHost/Program.cs sets it.
    private static readonly IReadOnlyDictionary<string, string> SetByTheDeployment = new Dictionary<string, string>
    {
        ["SignIn__OpenId__Authority"] = "https://sign-in.example.test",
        ["SignIn__OpenId__ClientId"] = "starling",
        ["ForwardedHeaders__KnownNetworks__0"] = "172.16.0.0/12",
    };

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task TheApiStartsWithWhatADeploymentGivesIt()
    {
        await using var appHost = await PublishedAppHostAsync();
        var api = appHost.CreateResourceBuilder(ResourceNamed(appHost, "starling-api"));
        foreach (var (name, value) in SetByTheDeployment)
        {
            api.WithEnvironment(name, value);
        }

        using var host = await ProjectHost.BuildAsync(api.Resource, Assembly.Load($"{AssemblyPrefix}Web.Api.Host"), cancellationToken: Token);
    }

    [Fact]
    public async Task TheMigrationJobStartsWithWhatADeploymentGivesIt()
    {
        await using var appHost = await PublishedAppHostAsync();

        using var host = await ProjectHost.BuildAsync(
            ResourceNamed(appHost, "starling-migrations"), Assembly.Load($"{AssemblyPrefix}Persistence.Migrations.Host"), cancellationToken: Token);
    }

    private static Task<IDistributedApplicationTestingBuilder> PublishedAppHostAsync()
    {
        // Loaded by name because every host's class is called Program.
        var entryPoint = Assembly.Load($"{AssemblyPrefix}AppHost").EntryPoint?.DeclaringType
            ?? throw new InvalidOperationException("The app host has no entry point.");
        return DistributedApplicationTestingBuilder.CreateAsync(entryPoint, ["--operation", "publish"], Token);
    }

    private static IResourceWithEnvironment ResourceNamed(IDistributedApplicationTestingBuilder appHost, string name) =>
        appHost.Resources.OfType<IResourceWithEnvironment>().Single(resource => resource.Name == name);
}
