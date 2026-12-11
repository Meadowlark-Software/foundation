# Meadowlark.Foundation.AppHost.Testing

For a Meadowlark service's tests: builds the service's host with the environment its Aspire app host's model gives it,
so a setting the app host gives and the host does not read stops the test, not the deploy. Reference it from a test
project only.

A host whose settings are checked, with `AddSettings` or `AddWebDefaults`, stops as it starts on a key it does not read.
A key the app host sets and the host does not read therefore passes every test that builds the host with settings of its
own, and stops the deploy. `ProjectHost.BuildAsync` reads the environment the app host's model gives a resource, through
Aspire's `ExecutionConfigurationBuilder`, and runs the host's entry point with it until it has built its host. The
host's composition runs, with its settings checks and the options checked as it starts, and the host is not run: no
hosted service starts, and nothing is migrated or connected to, even when the entry point builds its host only after the
test has given up on it.

The test project references the app host, the host, `Aspire.Hosting.Testing` and this package, and builds the app host's
model as `aspire publish` does:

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

- **What the host is given.** Each variable is given as the configuration the host would read from it: `__` as `:`, a
  `DOTNET_` variable also without the prefix, and an `ASPNETCORE_` one also without it when the host is a web host, one
  whose assembly uses `Microsoft.AspNetCore`. They are passed as command-line arguments, so the test process's own
  variables stay as they are for the tests beside it; they still reach the host, as they always do. The host's
  environment is `Production`, as deployed, unless the app host names another, and its content root is the project's
  directory, so it reads its own `appsettings.json`. The entry point must take `args`, as a top-level `Program` does.
- **What it is not given.** The environment is the one the model gives, not all a deployment gives: what a publisher
  adds as it deploys, such as Azure's `AZURE_CLIENT_ID`, what a `PublishAsAzureContainerApp` callback changes, what a
  `BeforeStartEvent` subscriber adds, and the arguments `WithArgs` gives are left out.
- **Values.** Published, a value a deployment resolves is the expression it resolves, such as
  `{orders-db.connectionString}`. A port of the resource's own endpoint, such as the `Health__Port` `WithHealthProbes`
  gives, is given as the endpoint's target port, or 0, any free port, where the app host leaves it to the deployment.
  `ProjectHostOptions.Values` gives another value for any variable the app host gives, matched whatever its case;
  naming one it does not give is refused, so the host is never given a key a deployment does not give it. A failure
  names the variables still holding an expression.
- **Run.** `ProjectHostOptions.Operation = DistributedApplicationOperation.Run` reads what a running app host gives
  instead. Build the model in the same operation, so the branches it takes on `IsPublishMode` are the ones being
  tested. Run, every endpoint the values name must be allocated, so the app must have been started; reading stops after
  `ProjectHostOptions.Timeout` when it is not. The values are then the real ones, secrets such as the application role's
  password among them, read into the test process.
- **A failure** is an `InvalidOperationException` naming the host and the resource, with what the host threw, such as
  `Orders:Unread is not a setting OrdersSettings reads`, as its message and inner exception.
- **The entry point** is stopped as it builds the host, through the announcement the generic host makes, as
  `WebApplicationFactory` does, and so is one that builds after `ProjectHostOptions.Timeout` or the test's cancellation.
