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

    // What the API reads while it is built, and the server's settings hold.
    private static readonly IReadOnlyDictionary<string, string> OnTheServer = new Dictionary<string, string>
    {
        ["SignIn__OpenId__Authority"] = "https://sign-in.example.test",
    };

    [Fact]
    public async Task TheApiStartsWithWhatADeploymentGivesIt()
    {
        using var host = await BuildAsync("starling-api", "Web.Api.Host", new ProjectHostOptions { Values = OnTheServer });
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
