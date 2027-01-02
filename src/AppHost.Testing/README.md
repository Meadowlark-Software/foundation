# Meadowlark.Foundation.AppHost.Testing

Builds a service's host in a test with the environment its Aspire app host's model gives it, to find settings the host
does not read and services it cannot create before a deployment does. It also
publishes the app host's Docker Compose file for a test to read. Reference it from a test project only.

## Checking a deployment's settings

`ProjectHost.BuildPublishedAsync` builds the app host's model as `aspire publish` does, reads the environment it gives a
resource, and runs the host's entry point with it until the host is built. Settings checks run, such as those of
`AddSettings` and `AddWebDefaults`, and so does the validation of options at startup. The host itself does not run: no
hosted service starts, and nothing is migrated or connected to.

The test project references the app host, the host, and this package:

```csharp
[Fact]
public async Task TheMigrationJobStartsWithWhatADeploymentGivesIt()
{
    using var host = await ProjectHost.BuildPublishedAsync(
        typeof(Projects.AppHost).Assembly,
        "orders-migrations",
        Assembly.Load("Orders.Persistence.Migrations.Host"),
        new ProjectHostOptions
        {
            Values = new Dictionary<string, string>
            {
                ["ConnectionStrings__orders-db"] = "Host=localhost;Database=orders;Username=test;Password=test",
            },
        },
        TestContext.Current.CancellationToken);
}
```

## Checking a host's services

The same call checks that every service the host registers can be created: everything its constructor needs is
registered, and no singleton depends on a scoped service. By default, .NET checks this only in Development. The failure
names every service that cannot be created. Write one such test for each project in the app host.

Services created by a factory, open generic services, and the services that an endpoint or a controller requests are not
checked.

## Checking the Compose file

`PublishedComposeFile.PublishAsync` publishes the app host as `aspire publish` does, and reads the Compose file. Given
the site's name, it first checks that a server with several sites can run the file, as `aspire do check-orders` does.
Nothing is built or started.

```csharp
[Fact]
public async Task OnlyTheDatabaseAndItsMigrationsGetTheAdministratorsPassword()
{
    var file = await PublishedComposeFile.PublishAsync(
        typeof(Projects.AppHost).Assembly, site: "orders", cancellationToken: TestContext.Current.CancellationToken);

    Assert.Equal(["orders-migrations", "orders-postgres"], file.ServicesWith("${ORDERS_POSTGRES_PASSWORD}"));
}
```

`Services` holds the text of each service by its name, for any other check.

## Values

When published, a value that a deployment resolves, such as a connection string, is an expression that the host may fail
to parse. Replace it with a valid value in `ProjectHostOptions.Values`, as in the sample above.

Set a value that the deployment sets and the app host does not, such as a sign-in provider's client ID, in
`ProjectHostOptions.DeploymentValues`. Pass the app host's own arguments, such as the one that chooses where it
publishes, in `ProjectHostOptions.AppHostArguments`.

## Your own model

To change the app host's model first, build it in the test and pass its resource to `ProjectHost.BuildAsync`. To read the
real values that a running app host gives, also set `ProjectHostOptions.Operation` to
`DistributedApplicationOperation.Run`, build the model for the same operation, and start the app host first.
