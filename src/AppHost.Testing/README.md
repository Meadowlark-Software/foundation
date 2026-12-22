# Meadowlark.Foundation.AppHost.Testing

Builds a service's host in a test with the environment its Aspire app host's model gives it, to find settings the host
does not read and services it cannot create before a deployment does. Reference it from a test project only.

## Checking a deployment's settings

`ProjectHost.BuildAsync` reads the environment the app host's model gives a resource and runs the host's entry point
with it until the host is built. Settings checks run, such as those of `AddSettings` and `AddWebDefaults`, and so does
the validation of options at startup. The host itself does not run: no hosted service starts, and nothing is migrated or
connected to.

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

The same call checks that every service the host registers can be created: everything its constructor needs is
registered, and no singleton depends on a scoped service. By default, .NET checks this only in Development. The failure
names every service that cannot be created. Write one such test for each project in the app host.

Services created by a factory, open generic services, and the services that an endpoint or a controller requests are not
checked.

## Values

When published, a value that a deployment resolves, such as a connection string, is an expression that the host may fail
to parse. Replace it with a valid value in `ProjectHostOptions.Values`, as in the sample above.

## Run

To read the real values that a running app host gives, set `ProjectHostOptions.Operation` to
`DistributedApplicationOperation.Run`. Build the model for the same operation, and start the app host first.
