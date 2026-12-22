# Meadowlark.Foundation.AppHost.Testing

Builds a service's host in a test with the environment its Aspire app host's model gives it, so a setting the app host
gives and the host does not read, or a service the host cannot make, fails the test, not the deployment. Reference it
from a test project only.

## Checking a deployment's settings

`ProjectHost.BuildAsync` reads the environment the app host's model gives a resource and runs the host's entry point
with it until the host is built. Its settings checks, such as those of `AddSettings` and `AddWebDefaults`, and its
options validated at startup run, but the host does not: no hosted service starts, and nothing is migrated or connected
to.

The test project references the app host, the host, `Aspire.Hosting.Testing` and this package, and builds the app
host's model as `aspire publish` does:

```csharp
[Fact]
public async Task TheMigrationJobStartsWithWhatADeploymentGivesIt()
{
    var token = TestContext.Current.CancellationToken;
    await using var appHost = await DistributedApplicationTestingBuilder.CreateAsync<Projects.AppHost>(
        ["--operation", "publish"], token);
    var migrations = appHost.Resources.OfType<IResourceWithEnvironment>()
        .Single(resource => resource.Name == "orders-migrations");

    using var host = await ProjectHost.BuildAsync(
        migrations,
        Assembly.Load("Orders.Persistence.Migrations.Host"),
        new ProjectHostOptions
        {
            Values = new Dictionary<string, string>
            {
                ["ConnectionStrings__orders-db"] = "Host=localhost;Database=orders;Username=test;Password=test",
            },
        },
        token);
}
```

## Checking a host's services

The same call checks that every service the host registers can be made: that what its constructor needs is registered,
and that no singleton depends on a scoped service. .NET checks this itself only in Development. The failure names each
service at once. One such test for each project in the app host covers every host, with no list of registrations or
settings to keep.

Services made by a factory, open generic ones, and what an endpoint or a controller asks for are not checked.

## Values

When published, a value a deployment resolves, such as a connection string, is an expression the host may fail to
parse. `ProjectHostOptions.Values` replaces it with a value of the right shape; it can name only a variable the app host
gives.

## Run

`ProjectHostOptions.Operation = DistributedApplicationOperation.Run` reads what a running app host gives instead, with
the real values. Build the model in the same operation, and start the app host first.
