using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Azure;
using Aspire.Hosting.Azure.AppContainers;
using Aspire.Hosting.Dotnet;
using Aspire.Hosting.Pipelines;
using Azure.Provisioning.Expressions;
using Azure.Provisioning.KeyVault;
using Meadowlark.Foundation.AppHost.Azure.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.AppHost.Azure;

// Static because extension methods must be.

/// <summary>
/// Provides extension methods that add a service's Postgres database to an Aspire app host that publishes to Azure
/// Container Apps, and connect services to it.
/// </summary>
public static class AzureServiceDatabaseBuilderExtensions
{
    // The tag Aspire gives each step that provisions a resource's Bicep, including its container app.
    internal const string ProvisionTag = "provision-infra";

    // The output of the environment's Bicep that holds its resource ID, which Aspire passes to every container app.
    internal const string EnvironmentIdOutput = "AZURE_CONTAINER_APPS_ENVIRONMENT_ID";

    // Encrypts, and checks that the server's certificate chains to a root the container trusts and names the host.
    private const string CheckedTls = "SSL Mode=VerifyFull";

    /// <summary>
    /// Adds a service's database: an Azure Database for PostgreSQL flexible server when the app host publishes to Azure
    /// Container Apps, or otherwise the Postgres container that <c>AddServiceDatabase</c> adds.
    /// </summary>
    /// <param name="builder">The app host's builder.</param>
    /// <param name="name">The service's name, such as <c>orders</c>: lowercase letters, digits, and hyphens, starting with a letter.</param>
    /// <param name="migrations">The migration host's project file, relative to the app host's directory.</param>
    /// <param name="options">The options that override the defaults, or <see langword="null"/> to use the defaults.</param>
    /// <param name="names">
    /// The names that override the defaults for the published server, vault and migration job, or <see langword="null"/> to
    /// use the defaults.
    /// </param>
    /// <returns>The resources added, which <c>WithServiceDatabase</c> connects a service to.</returns>
    /// <exception cref="ArgumentException">
    /// <paramref name="name"/> or the role in <paramref name="options"/> is empty, contains a character that is not
    /// allowed, or does not start with a letter; or, when publishing, a name in <paramref name="names"/> is not a valid
    /// resource name.
    /// </exception>
    /// <remarks>
    /// <para>
    /// When published to Azure, adds the following:
    /// </para>
    /// <list type="bullet">
    /// <item><description>A flexible server, <c>&lt;name&gt;-postgres</c>, which uses password authentication.</description></item>
    /// <item><description>
    /// A Key Vault, <c>&lt;name&gt;-postgres-kv</c>, that holds the administrator's connection string.
    /// </description></item>
    /// <item><description>The database, <c>&lt;name&gt;-db</c>, named <c>&lt;name&gt;</c> on the server.</description></item>
    /// <item><description>The application role and its password.</description></item>
    /// <item><description>
    /// The migration job, <c>&lt;name&gt;-migrations</c>, as a manually triggered Container Apps job.
    /// </description></item>
    /// </list>
    /// <para>
    /// The services and the migration job connect only to a server whose certificate names its host and chains to a
    /// root their container trusts. The .NET images include the system's root certificates, so rebuild your images
    /// periodically; a custom base image needs <c>ca-certificates</c>. <see cref="ServiceDatabaseOptions.DataVolume"/>
    /// has no effect on the flexible server.
    /// </para>
    /// <para>
    /// Aspire's flexible server accepts connections from any address in Azure. For a server reached only from a virtual
    /// network, add a private endpoint for <see cref="AzureServiceDatabase.Server"/> with
    /// <c>Aspire.Hosting.Azure.Network</c>.
    /// </para>
    /// <para>
    /// <c>aspire deploy</c> runs the job in its own step, <c>migrate-&lt;name&gt;</c>, after the job's container app is
    /// provisioned, and waits up to 35 minutes for it to succeed before it deploys any service that
    /// <c>WithServiceDatabase</c> connects. If the job fails, the deployment stops before the services are changed. The
    /// identity that <c>aspire deploy</c> signs in with needs permission to start jobs in the resource group, which the
    /// Contributor role gives. A deployment by other means, such as the Bicep alone, does not run the job: start it
    /// with <c>az containerapp job start</c>.
    /// </para>
    /// <para>
    /// Whether the database goes to Azure is decided from the compute environments added before this method is called:
    /// Azure when there is none or one is a Container Apps environment. When publishing, the app host throws
    /// <see cref="InvalidOperationException"/> as it starts if an environment added later would change that.
    /// </para>
    /// <para>
    /// Azure names each resource from its Aspire name. To take over a database already deployed under other names, give
    /// them in <paramref name="names"/>; with the defaults, the deployment adds a new, empty server beside it.
    /// </para>
    /// </remarks>
    public static AzureServiceDatabase AddAzureServiceDatabase(
        this IDistributedApplicationBuilder builder,
        string name,
        string migrations,
        ServiceDatabaseOptions? options = null,
        AzureServiceDatabaseNames? names = null)
    {
        var toAzure = builder.ExecutionContext.IsPublishMode && PublishesToContainerApps(builder.Resources);
        RefuseAnotherTargetLater(builder, name, toAzure);
        if (!toAzure)
        {
            return new AzureServiceDatabase(builder.AddServiceDatabase(name, migrations, options));
        }

        options ??= new ServiceDatabaseOptions();
        names ??= new AzureServiceDatabaseNames();
        var role = ServiceDatabaseConventions.RoleOf(name, options);
        var password = ServiceDatabaseConventions.AddRolePassword(builder, name);

        var vault = builder.AddAzureKeyVault(names.Vault ?? $"{name}-postgres-kv");
        var server = builder.AddAzurePostgresFlexibleServer(names.Server ?? $"{name}-postgres").WithPasswordAuthentication(vault);
        CheckTheServersCertificate(server);
        var database = server.AddDatabase($"{name}-db", name);

        var migrateStep = $"migrate-{name}";
        builder.Services.AddAppHostAzureServices();
        var migrationJob = builder
            .AddDotnetProject(names.Migrations ?? $"{name}-migrations", migrations)
            .WithReference(database)
            .WithEnvironment(ServiceDatabaseConventions.RoleNameVariable, role)
            .WithEnvironment(ServiceDatabaseConventions.RolePasswordVariable, password)
            .WaitFor(database)
            .PublishAsAzureContainerAppJob();
        migrationJob
            .WithPipelineStepFactory(context => new PipelineStep
            {
                Name = migrateStep,
                Description = $"Runs the migration job {migrationJob.Resource.Name} and waits for it to succeed.",
                Action = step => RunMigrationsAsync(step, migrationJob.Resource),
                Resource = context.Resource,
                RequiredBySteps = [WellKnownPipelineSteps.Deploy],
            })
            .WithPipelineConfiguration(context =>
            {
                if (ProvisionStepOf(context, migrationJob.Resource) is { } provision)
                {
                    StepOf(context, migrateStep).DependsOn(provision);
                }
            });

        var connectionString = ReferenceExpression.Create(
            $"Host={server.Resource.HostName};Port=5432;Database={name};Username={role};Password={password.Resource};{CheckedTls}");
        return new AzureServiceDatabase(server, vault, database, migrationJob, password, role, connectionString, migrateStep);
    }

    // Aspire writes the administrator's connection strings with no SSL mode, so Npgsql would accept any certificate.
    // The migration job connects before any service is deployed, so a certificate that fails the check stops the
    // deployment before the services change.
    private static void CheckTheServersCertificate(IResourceBuilder<AzurePostgresFlexibleServerResource> server) =>
        server.ConfigureInfrastructure(infrastructure =>
        {
            foreach (var secret in infrastructure.GetProvisionableResources().OfType<KeyVaultSecret>())
            {
                var connectionString = secret.Properties.Value;
                secret.Properties.Value = BicepFunction.Interpolate($"{connectionString};{CheckedTls}");
            }
        });

    // Azure is the default when the model has no compute environment.
    private static bool PublishesToContainerApps(IEnumerable<IResource> resources)
    {
        var environments = resources.OfType<IComputeEnvironmentResource>().ToList();
        return environments.Count == 0 || environments.Any(environment => environment is AzureContainerAppEnvironmentResource);
    }

    // The target is chosen when AddAzureServiceDatabase is called, so an environment added later would be missed.
    private static void RefuseAnotherTargetLater(IDistributedApplicationBuilder builder, string name, bool toAzure)
    {
        if (!builder.ExecutionContext.IsPublishMode)
        {
            return;
        }

        builder.Eventing.Subscribe<BeforeStartEvent>((started, _) =>
        {
            if (PublishesToContainerApps(started.Model.Resources) != toAzure)
            {
                throw new InvalidOperationException(
                    $"AddAzureServiceDatabase put the database '{name}' {(toAzure ? "on Azure" : "in a Postgres container")}, but the compute environments "
                    + $"added after it publish {(toAzure ? "elsewhere" : "to Azure Container Apps")}. Add the environments before AddAzureServiceDatabase.");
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
    /// <param name="database">The database that <c>AddAzureServiceDatabase</c> added.</param>
    /// <returns>The resource builder, for chaining.</returns>
    /// <remarks>
    /// When published to Azure, the service gets no role on the database's Key Vault, so it cannot read the administrator's
    /// login, and <c>aspire deploy</c> provisions its container app only after the migration job has succeeded.
    /// </remarks>
    public static IResourceBuilder<T> WithServiceDatabase<T>(this IResourceBuilder<T> service, AzureServiceDatabase database)
        where T : IResourceWithEnvironment, IResourceWithWaitSupport
    {
        if (database.Local is { } local)
        {
            return service.WithServiceDatabase(local);
        }

        service
            .WithEnvironment($"ConnectionStrings__{database.Database.Resource.Name}", database.ApplicationConnectionString)
            .WaitFor(database.Database)
            .WaitForCompletion(database.Migrations);
        if (database.Vault is { } vault)
        {
            service.WithRoleAssignments(vault, Array.Empty<KeyVaultBuiltInRole>());
        }

        if (database.MigrationStep is { } migrateStep)
        {
            service.WithPipelineConfiguration(context => ProvisionStepOf(context, service.Resource)?.DependsOn(migrateStep));
        }

        return service;
    }

    private static async Task RunMigrationsAsync(PipelineStepContext step, DotnetProjectResource migrations)
    {
        var environment = PublishTarget.EnvironmentOf(migrations, step.Model.Resources) as AzureContainerAppEnvironmentResource
            ?? throw new InvalidOperationException(
                $"'{migrations.Name}' is not published to an Azure Container Apps environment, which AddAzureServiceDatabase requires.");

        // The job is deployed to the environment's subscription and resource group, which the environment's ID names.
        var environmentId = await new BicepOutputReference(EnvironmentIdOutput, environment).GetValueAsync(step.CancellationToken)
            ?? throw new InvalidOperationException($"The environment '{environment.Name}' has no ID yet; expected it to be provisioned before '{migrations.Name}'.");
        var providers = environmentId.IndexOf("/providers/", StringComparison.OrdinalIgnoreCase);
        if (providers < 0)
        {
            throw new InvalidOperationException($"The environment's ID is '{environmentId}'; expected '/subscriptions/…/resourceGroups/…/providers/…'.");
        }

        var jobId = $"{environmentId[..providers]}/providers/Microsoft.App/jobs/{migrations.Name}";
        await step.Services.GetRequiredService<IContainerAppJobRunner>().RunAsync(jobId, step.CancellationToken);
    }

    private static PipelineStep StepOf(PipelineConfigurationContext context, string name) =>
        context.Steps.SingleOrDefault(step => step.Name == name)
        ?? throw new InvalidOperationException($"The deployment pipeline has no '{name}' step; expected the one AddAzureServiceDatabase adds.");

    // Finds the step that provisions the resource's container app by its deployment target, so as not to depend on
    // Aspire's step names. Aspire builds the pipeline once before the Container Apps environment gives the resources
    // their deployment targets, when there is no step to find, and again after.
    private static PipelineStep? ProvisionStepOf(PipelineConfigurationContext context, IResource resource)
    {
        if (resource.Annotations.OfType<DeploymentTargetAnnotation>().LastOrDefault()?.DeploymentTarget is not { } target)
        {
            return null;
        }

        return context.GetSteps(target, ProvisionTag).SingleOrDefault()
            ?? throw new InvalidOperationException(
                $"The deployment pipeline has no '{ProvisionTag}' step for '{target.Name}'; expected the one that provisions its container app.");
    }
}
