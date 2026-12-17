# Meadowlark.Foundation.AppHost.Testing

Builds a service's host in a test with the environment its Aspire app host's model gives it, so a setting the app host
gives and the host does not read fails the test, not the deployment. Reference it from a test project only.

A host whose settings are checked with `AddSettings` or `AddWebDefaults` refuses to start on a key it does not read.
`ProjectHost.BuildAsync` reads the environment the app host's model gives a resource and runs the host's entry point
with it until it has built its host. The host's composition runs, with its settings checks and the options validated at
startup, but the host is not run: no hosted service starts, and nothing is migrated or connected to.

## Usage

The test project references the app host, the host, `Aspire.Hosting.Testing` and this package, and builds the app
host's model as `aspire publish` does:

```csharp
using System.Reflection;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using Meadowlark.Foundation.AppHost.Testing;

public sealed class DeploymentTests
{
    [Fact]
    public async Task TheMigrationJobStartsWithWhatADeploymentGivesIt()
    {
        var token = TestContext.Current.CancellationToken;
        await using var appHost = await DistributedApplicationTestingBuilder.CreateAsync<Projects.AppHost>(["--operation", "publish"], token);
        var migrations = appHost.Resources.OfType<IResourceWithEnvironment>().Single(resource => resource.Name == "orders-migrations");

        // Published, the connection string is the expression a deployment resolves, which the host would parse.
        using var host = await ProjectHost.BuildAsync(
            migrations,
            Assembly.Load("Orders.Persistence.Migrations.Host"),
            new ProjectHostOptions
            {
                Values = new Dictionary<string, string> { ["ConnectionStrings__orders-db"] = "Host=localhost;Database=orders;Username=test;Password=test" },
            },
            token);
    }
}
```

The host's entry point must take `args`, as a top-level `Program` does.

## Environment

Each variable is passed as a command-line argument in the form of a configuration key: `__` as `:`, a `DOTNET_` variable
also without the prefix, and an `ASPNETCORE_` variable also without it when the host's assembly uses
`Microsoft.AspNetCore`. The test process's own variables are unchanged, and still reach the host. The host's environment
is `Production` unless the app host names another, and its content root is the project's directory, so it reads its own
`appsettings.json`.

The environment is the one the model gives, not everything a deployment gives. It excludes what a publisher adds as it
deploys, such as Azure's `AZURE_CLIENT_ID`, what a `PublishAsAzureContainerApp` callback changes, what a
`BeforeStartEvent` subscriber adds, and the arguments `WithArgs` gives.

## Values

When published, a value a deployment resolves is an expression, such as `{orders-db.connectionString}`. A port of the
resource's own endpoint, such as the `Health__Port` that `WithHealthProbes` gives, is the endpoint's target port, or 0
for any free port when the app host leaves it to the deployment.

`ProjectHostOptions.Values` replaces the value of any variable the app host gives, matched case-insensitively. Naming a
variable it does not give throws, so the host is never given a key a deployment does not give it. A failure names the
variables that still hold an expression.

## Run

`ProjectHostOptions.Operation = DistributedApplicationOperation.Run` reads what a running app host gives instead. Build
the model in the same operation, so its `IsPublishMode` branches match. Every endpoint the values name must be
allocated, so the app host must have started; otherwise, reading fails after `ProjectHostOptions.Timeout`. The values
are the real ones, including secrets such as the application role's password, read into the test process.

## Failures

A failure is an `InvalidOperationException` naming the host and the resource, with what the host threw, such as
`Orders:Unread is not a setting OrdersSettings reads`, as its message and inner exception. An entry point that builds
its host after `ProjectHostOptions.Timeout` or the test's cancellation is stopped before the host runs.
