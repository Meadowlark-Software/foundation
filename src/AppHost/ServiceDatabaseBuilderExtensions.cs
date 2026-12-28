using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Docker;
using Aspire.Hosting.Docker.Resources.ServiceNodes;
using Aspire.Hosting.Dotnet;

namespace Meadowlark.Foundation.AppHost;

// Static because extension methods must be.

/// <summary>Provides extension methods that add a service's Postgres database to an Aspire app host and connect services to it.</summary>
public static class ServiceDatabaseBuilderExtensions
{
    // Set here, not left to Aspire, so that updating Aspire never moves a server with data to another major version.
    internal const string PostgresTag = "18.7";
    private const string HealthyCondition = "service_healthy";
    private const string DatabaseVariable = "POSTGRES_DB";

    // Over TCP, because on its first start the image runs a server on the Unix socket only while it creates the
    // database, and then restarts it.
    private static Healthcheck ServerHealthcheck => new()
    {
        Test = ["CMD", "pg_isready", "--host", "127.0.0.1", "--port", "5432"],
        Interval = "5s",
        Timeout = "5s",
        Retries = 12,
        StartPeriod = "10s",
    };

    /// <summary>
    /// Adds a Postgres container, <c>&lt;name&gt;-postgres</c>, its database, <c>&lt;name&gt;-db</c>, a generated password
    /// for the role the services connect as, and the migration job, <c>&lt;name&gt;-migrations</c>.
    /// </summary>
    /// <param name="builder">The app host's builder.</param>
    /// <param name="name">The service's name, such as <c>orders</c>: lowercase letters, digits, and hyphens, starting with a letter.</param>
    /// <param name="migrations">The migration host's project file, relative to the app host's directory.</param>
    /// <param name="options">The options that override the defaults, or <see langword="null"/> to use the defaults.</param>
    /// <returns>The resources added, which <c>WithServiceDatabase</c> connects a service to.</returns>
    /// <exception cref="ArgumentException">
    /// <paramref name="name"/> or the role in <paramref name="options"/> is empty, contains a character that is not
    /// allowed, or does not start with a letter.
    /// </exception>
    /// <remarks>
    /// <para>
    /// The database is named <c>&lt;name&gt;</c> on the server, which keeps its data in a volume unless
    /// <see cref="ServiceDatabaseOptions.DataVolume"/> is <see langword="false"/>. The password is kept in the app
    /// host's user secrets, so the app host needs a <c>UserSecretsId</c>. The migration job waits for the database,
    /// migrates it as the administrator, and creates or updates the application role.
    /// </para>
    /// <para>
    /// The server runs Postgres 18.7, whichever version Aspire's own default is. <c>Server.WithImageTag(...)</c> changes
    /// it. A server does not start on a volume that another major version wrote: to change the major version, dump the
    /// database with the old version's <c>pg_dump</c>, remove the volume, and restore the dump into the new server.
    /// </para>
    /// <para>
    /// The volume is mounted at <c>/var/lib/postgresql</c>, where Postgres 18 and later keep their data. Postgres 17 and
    /// earlier keep it in <c>/var/lib/postgresql/data</c>, and lose it when their container is removed. To run one, turn
    /// off <see cref="ServiceDatabaseOptions.DataVolume"/>, and call <c>Server.WithDataVolume(...)</c> after
    /// <c>Server.WithImageTag(...)</c>.
    /// </para>
    /// <para>
    /// When the app host publishes, the volume is named <c>&lt;name&gt;-postgres-data</c>, whichever checkout it
    /// publishes from. When the app host runs, Aspire names the volume for the app host's directory.
    /// </para>
    /// <para>
    /// When published to Docker Compose, the server creates the database on its first start, while its volume is empty,
    /// from <c>POSTGRES_DB</c>. It also gets a <c>pg_isready</c> healthcheck, and the migration job waits for it to pass.
    /// A <c>POSTGRES_DB</c> or a healthcheck that the app host sets is kept.
    /// </para>
    /// </remarks>
    public static ServiceDatabase AddServiceDatabase(
        this IDistributedApplicationBuilder builder, string name, string migrations, ServiceDatabaseOptions? options = null)
    {
        options ??= new ServiceDatabaseOptions();
        var role = ServiceDatabaseConventions.RoleOf(name, options);
        var password = ServiceDatabaseConventions.AddRolePassword(builder, name);

        // Set before the volume is added, because Aspire chooses the folder it mounts the volume at from the tag.
        var server = builder.AddPostgres($"{name}-postgres").WithImageTag(PostgresTag);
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

        PrepareServerOnCompose(builder, server, database.Resource.DatabaseName, migrationJob);
        return new ServiceDatabase(server, database, migrationJob, password, role);
    }

    // Decided when the app starts, because resources and bindings can be added after this call. A Compose customization
    // on a resource that is not published to Compose stops the publish.
    private static void PrepareServerOnCompose(
        IDistributedApplicationBuilder builder,
        IResourceBuilder<PostgresServerResource> server,
        string databaseName,
        IResourceBuilder<DotnetProjectResource> migrations)
    {
        if (!builder.ExecutionContext.IsPublishMode)
        {
            return;
        }

        builder.Eventing.Subscribe<BeforeStartEvent>((started, _) =>
        {
            if (PublishTarget.EnvironmentOf(server.Resource, started.Model.Resources) is DockerComposeEnvironmentResource)
            {
                // Added after the app host's own customizations, so it leaves a healthcheck or a database they set.
                server.WithAnnotation(new DockerComposeServiceCustomizationAnnotation((_, service) =>
                {
                    service.Healthcheck ??= ServerHealthcheck;

                    // Aspire creates the database only when it runs the app host itself.
                    service.Environment.TryAdd(DatabaseVariable, databaseName);
                }));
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
    /// Gives the service the connection string <c>ConnectionStrings__&lt;name&gt;-db</c>, which signs in as the
    /// application role, and starts the service only after the database is up and the migration job has exited
    /// successfully.
    /// </summary>
    /// <typeparam name="T">The service's resource type, such as a .NET project.</typeparam>
    /// <param name="service">The service.</param>
    /// <param name="database">The database that <c>AddServiceDatabase</c> added.</param>
    /// <returns>The resource builder, for chaining.</returns>
    public static IResourceBuilder<T> WithServiceDatabase<T>(this IResourceBuilder<T> service, ServiceDatabase database)
        where T : IResourceWithEnvironment, IResourceWithWaitSupport =>
        service
            .WithEnvironment($"ConnectionStrings__{database.Database.Resource.Name}", database.ApplicationConnectionString)
            .WaitFor(database.Database)
            .WaitForCompletion(database.Migrations);
}
