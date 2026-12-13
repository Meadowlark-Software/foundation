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

/// <summary>
/// A service's Postgres database in an Aspire app host that publishes to Azure Container Apps, and the services that
/// connect to it.
/// </summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class AzureServiceDatabaseBuilderExtensions
{
    // Aspire tags the step that provisions a resource's Bicep, its container app among them, with this.
    internal const string ProvisionTag = "provision-infra";

    // The output of the environment's Bicep that holds its resource ID, which Aspire passes to every container app.
    internal const string EnvironmentIdOutput = "AZURE_CONTAINER_APPS_ENVIRONMENT_ID";

    // Encrypts, and checks that the server's certificate chains to a root the container trusts and names the host.
    private const string CheckedTls = "SSL Mode=VerifyFull";

    /// <summary>
    /// Run here, does exactly what <c>AddServiceDatabase</c> does: a Postgres container, <c>&lt;name&gt;-postgres</c>,
    /// its database, <c>&lt;name&gt;-db</c>, the application role's password and the migration job. Published, adds in
    /// their place an Azure Database for PostgreSQL flexible server, <c>&lt;name&gt;-postgres</c>, which signs in with a
    /// password, as the services connect with a plain connection string; a Key Vault of its own,
    /// <c>&lt;name&gt;-postgres-kv</c>, holding the administrator's connection string; its database, <c>&lt;name&gt;-db</c>,
    /// called <c>&lt;name&gt;</c> on the server; the same application role and password; and the migration job,
    /// <c>&lt;name&gt;-migrations</c>, as a manually triggered Container Apps job, since a container app is started again
    /// whenever it exits. <c>aspire deploy</c> runs the job once it is deployed, and waits for it to succeed before it
    /// deploys any service <c>WithServiceDatabase</c> connects.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The deploy runs the job in a step of its own, <c>migrate-&lt;name&gt;</c>, after the job's container app is
    /// provisioned: it starts an execution through Azure Resource Manager, as the identity <c>aspire deploy</c> signed in
    /// with, and asks for its status every 10 seconds for up to 35 minutes. An execution that fails, is stopped or does not
    /// end stops the deploy before the services are changed, so they keep running the code that matches the old schema.
    /// A deploy run some other way, such as with the Bicep alone, does not run the job: start it with
    /// <c>az containerapp job start</c>.
    /// </para>
    /// <para>
    /// Published to a compute environment that is not Azure Container Apps, such as Docker Compose, it does what
    /// <c>AddServiceDatabase</c> does there, as run here, so one app host publishes to either. It decides from the compute
    /// environments added before it is called: Azure when there is none or one is Container Apps'. An environment added
    /// after it that would change that stops the app host as it starts.
    /// </para>
    /// <para>
    /// On Azure, the services and the migration job connect only to a server whose certificate names its host and chains
    /// to a root their container trusts.
    /// </para>
    /// <para><see cref="ServiceDatabaseOptions.DataVolume"/> applies only to a Postgres container, as the flexible server keeps its own data.</para>
    /// <para>
    /// Azure names each resource from its name here, so a database already deployed under other names is taken over by
    /// giving them in <paramref name="names"/>; with the defaults, the deploy would add a new, empty server beside it.
    /// </para>
    /// </remarks>
    /// <param name="builder">The app host's builder.</param>
    /// <param name="name">The service's name, such as <c>orders</c>: lowercase letters, digits and hyphens, starting with a letter.</param>
    /// <param name="migrations">The migration host's project file, relative to the app host's directory.</param>
    /// <param name="options">Where the database departs from the defaults; null keeps them all.</param>
    /// <param name="names">Published, the names of the server, its vault and the migration job where they depart from the defaults; null keeps them all.</param>
    /// <returns>The resources added, which <c>WithServiceDatabase</c> connects a service to.</returns>
    /// <exception cref="ArgumentException">
    /// <paramref name="name"/> or the role in <paramref name="options"/> has a character it may not, or, published, a name
    /// in <paramref name="names"/> is not a valid resource name.
    /// </exception>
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

    // Aspire writes the administrator's connection strings with no SSL mode, with which Npgsql accepts any certificate. The
    // migration job signs in with one before any service is deployed, so a certificate that cannot be checked stops the
    // deploy there, with the services as they were.
    private static void CheckTheServersCertificate(IResourceBuilder<AzurePostgresFlexibleServerResource> server) =>
        server.ConfigureInfrastructure(infrastructure =>
        {
            foreach (var secret in infrastructure.GetProvisionableResources().OfType<KeyVaultSecret>())
            {
                var connectionString = secret.Properties.Value;
                secret.Properties.Value = BicepFunction.Interpolate($"{connectionString};{CheckedTls}");
            }
        });

    // Published with no compute environment yet, the database goes to Azure, as before an environment chose otherwise.
    private static bool PublishesToContainerApps(IEnumerable<IResource> resources)
    {
        var environments = resources.OfType<IComputeEnvironmentResource>().ToList();
        return environments.Count == 0 || environments.Any(environment => environment is AzureContainerAppEnvironmentResource);
    }

    // The choice is made as the call is, from the environments added by then; one added later would be missed.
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
                    $"AddAzureServiceDatabase(\"{name}\") put the database {(toAzure ? "on Azure" : "in a Postgres container")}, but the app host's compute "
                    + $"environments, added after it, publish {(toAzure ? "elsewhere" : "to Azure Container Apps")}; add the environments before AddAzureServiceDatabase.");
            }

            return Task.CompletedTask;
        });
    }

    /// <summary>
    /// Gives a service the connection string <c>ConnectionStrings__&lt;name&gt;-db</c>, which signs in as the application
    /// role, never as the administrator, and starts it only once the database is up and the migration job has finished.
    /// Published, the service is given no role on the database's Key Vault, so it cannot read the administrator's login,
    /// and <c>aspire deploy</c> provisions its container app only once the migration job has succeeded.
    /// </summary>
    /// <remarks>
    /// The connection string names the flexible server's host, which Aspire takes as using the server, and so would let
    /// the service read the vault that holds its administrator's connection string.
    /// </remarks>
    /// <typeparam name="T">The service's resource type, such as a .NET project.</typeparam>
    /// <param name="service">The service.</param>
    /// <param name="database">The database <c>AddAzureServiceDatabase</c> added.</param>
    /// <returns><paramref name="service"/>, for chaining.</returns>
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
                $"'{migrations.Name}' is not published to an Azure Container Apps environment; expected AddAzureServiceDatabase to be used only where it is.");

        // The environment's ID names the subscription and resource group the job is deployed to, beside it.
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
        ?? throw new InvalidOperationException($"The deploy has no step '{name}'; expected the one AddAzureServiceDatabase adds.");

    // The step that provisions the resource's container app, found by the deployment target Aspire gives it, so it does
    // not depend on how Aspire names its steps. Aspire builds the pipeline once before its Container Apps environment
    // gives the resources their deployment targets, and again after, with their steps; the first time there is nothing
    // to wire.
    private static PipelineStep? ProvisionStepOf(PipelineConfigurationContext context, IResource resource)
    {
        if (resource.Annotations.OfType<DeploymentTargetAnnotation>().LastOrDefault()?.DeploymentTarget is not { } target)
        {
            return null;
        }

        return context.GetSteps(target, ProvisionTag).SingleOrDefault()
            ?? throw new InvalidOperationException(
                $"The deploy has no '{ProvisionTag}' step for '{target.Name}'; expected the one that provisions its container app.");
    }
}
