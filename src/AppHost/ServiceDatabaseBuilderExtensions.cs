using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Docker;
using Aspire.Hosting.Docker.Resources.ServiceNodes;
using Aspire.Hosting.Dotnet;

namespace Meadowlark.Foundation.AppHost;

/// <summary>A service's Postgres database in an Aspire app host, and the services that connect to it.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class ServiceDatabaseBuilderExtensions
{
    private const string HealthyCondition = "service_healthy";

    // Over TCP: the image's first start runs a server on the socket alone while it makes the database, then restarts it.
    private static Healthcheck ServerHealthcheck => new()
    {
        Test = ["CMD", "pg_isready", "--host", "127.0.0.1", "--port", "5432"],
        Interval = "5s",
        Timeout = "5s",
        Retries = 12,
        StartPeriod = "10s",
    };

    /// <summary>
    /// Adds a Postgres container, <c>&lt;name&gt;-postgres</c>, with its data in a volume; its database,
    /// <c>&lt;name&gt;-db</c>, called <c>&lt;name&gt;</c> on the server; a generated secret, kept in the app host's user
    /// secrets, for the password of the role the services connect as; and the migration job, <c>&lt;name&gt;-migrations</c>,
    /// which waits for the database, migrates it as the administrator and keeps that role in step.
    /// </summary>
    /// <remarks>
    /// Published, the volume is named <c>&lt;name&gt;-postgres-data</c>, so publishing from another checkout finds the
    /// same data; run here, Aspire names it for the app host's directory. Published to Docker Compose, the server gets a
    /// healthcheck that asks it with <c>pg_isready</c>, unless the app host sets one, and the migration job waits for
    /// it to pass, not merely for the container to start.
    /// </remarks>
    /// <param name="builder">The app host's builder.</param>
    /// <param name="name">The service's name, such as <c>orders</c>: lowercase letters, digits and hyphens, starting with a letter.</param>
    /// <param name="migrations">The migration host's project file, relative to the app host's directory.</param>
    /// <param name="options">Where the database departs from the defaults; null keeps them all.</param>
    /// <returns>The resources added, which <c>WithServiceDatabase</c> connects a service to.</returns>
    /// <exception cref="ArgumentException"><paramref name="name"/> or the role in <paramref name="options"/> has a character it may not.</exception>
    public static ServiceDatabase AddServiceDatabase(
        this IDistributedApplicationBuilder builder, string name, string migrations, ServiceDatabaseOptions? options = null)
    {
        options ??= new ServiceDatabaseOptions();
        var role = ServiceDatabaseConventions.RoleOf(name, options);
        var password = ServiceDatabaseConventions.AddRolePassword(builder, name);

        var server = builder.AddPostgres($"{name}-postgres");
        if (options.DataVolume)
        {
            server.WithDataVolume(builder.ExecutionContext.IsPublishMode ? $"{server.Resource.Name}-data" : null);
        }

        var database = server.AddDatabase($"{name}-db", name);

        var migrationJob = builder
            .AddDotnetProject($"{name}-migrations", migrations)
            .WithReference(database)
            .WithEnvironment(ServiceDatabaseConventions.RoleNameVariable, role)
            .WithEnvironment(ServiceDatabaseConventions.RolePasswordVariable, password)
            .WaitFor(database);

        WaitForHealthyServerOnCompose(builder, server, migrationJob);
        return new ServiceDatabase(server, database, migrationJob, password, role);
    }

    // Decided as the app starts, once every resource and binding is in the model. A Compose customization added for a
    // resource that is not published to Compose stops the publish, so they are added only for one that is.
    private static void WaitForHealthyServerOnCompose(
        IDistributedApplicationBuilder builder, IResourceBuilder<PostgresServerResource> server, IResourceBuilder<DotnetProjectResource> migrations)
    {
        if (!builder.ExecutionContext.IsPublishMode)
        {
            return;
        }

        builder.Eventing.Subscribe<BeforeStartEvent>((started, _) =>
        {
            if (PublishTarget.EnvironmentOf(server.Resource, started.Model.Resources) is DockerComposeEnvironmentResource)
            {
                // Added after the app host's own customizations, so it leaves a healthcheck they set.
                server.WithAnnotation(new DockerComposeServiceCustomizationAnnotation(
                    (_, service) => service.Healthcheck ??= ServerHealthcheck));
            }

            if (PublishTarget.EnvironmentOf(migrations.Resource, started.Model.Resources) is DockerComposeEnvironmentResource)
            {
                migrations.WithAnnotation(new DockerComposeServiceCustomizationAnnotation((_, service) =>
                {
                    if (service.DependsOn.TryGetValue(server.Resource.Name, out var dependency))
                    {
                        dependency.Condition = HealthyCondition;
                    }
                }));
            }

            return Task.CompletedTask;
        });
    }

    /// <summary>
    /// Gives a service the connection string <c>ConnectionStrings__&lt;name&gt;-db</c>, which signs in as the application
    /// role, never as the administrator, and starts it only once the database is up and the migration job has finished.
    /// </summary>
    /// <typeparam name="T">The service's resource type, such as a .NET project.</typeparam>
    /// <param name="service">The service.</param>
    /// <param name="database">The database <c>AddServiceDatabase</c> added.</param>
    /// <returns><paramref name="service"/>, for chaining.</returns>
    public static IResourceBuilder<T> WithServiceDatabase<T>(this IResourceBuilder<T> service, ServiceDatabase database)
        where T : IResourceWithEnvironment, IResourceWithWaitSupport =>
        service
            .WithEnvironment($"ConnectionStrings__{database.Database.Resource.Name}", database.ApplicationConnectionString)
            .WaitFor(database.Database)
            .WaitForCompletion(database.Migrations);
}
