using System.Reflection;
using Meadowlark.Foundation.AppHost.Testing;
using Microsoft.Extensions.Hosting;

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

    [Fact]
    public async Task TheApiStartsWithWhatADeploymentGivesIt()
    {
        using var host = await BuildAsync("starling-api", "Web.Api.Host", new ProjectHostOptions { DeploymentValues = SetByTheDeployment });
    }

    [Fact]
    public async Task TheMigrationJobStartsWithWhatADeploymentGivesIt()
    {
        using var host = await BuildAsync("starling-migrations", "Persistence.Migrations.Host", new ProjectHostOptions());
    }

    // The assemblies are loaded by name because every host's class is called Program.
    private static Task<IHost> BuildAsync(string resource, string project, ProjectHostOptions options) => ProjectHost.BuildPublishedAsync(
        Assembly.Load($"{AssemblyPrefix}AppHost"),
        resource,
        Assembly.Load($"{AssemblyPrefix}{project}"),
        options,
        TestContext.Current.CancellationToken);
}
