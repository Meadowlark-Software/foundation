using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Azure.Provisioning.KeyVault;

namespace Meadowlark.Foundation.AppHost.Azure;

/// <summary>
/// A service's Postgres database in an Aspire app host that publishes to Azure Container Apps, and the services that
/// connect to it.
/// </summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class AzureServiceDatabaseBuilderExtensions
{
    // The names Meadowlark.Foundation.Persistence.Postgres' migration job reads, as AddServiceDatabase gives them.
    internal const string RoleNameVariable = "Persistence__ApplicationRole__Name";
    internal const string RolePasswordVariable = "Persistence__ApplicationRole__Password";
    internal const int PasswordLength = 32;

    /// <summary>
    /// Run here, does exactly what <c>AddServiceDatabase</c> does: a Postgres container, <c>&lt;name&gt;-postgres</c>,
    /// its database, <c>&lt;name&gt;-db</c>, the application role's password and the migration job. Published, adds in
    /// their place an Azure Database for PostgreSQL flexible server, <c>&lt;name&gt;-postgres</c>, which signs in with a
    /// password, as the services connect with a plain connection string; a Key Vault of its own,
    /// <c>&lt;name&gt;-postgres-kv</c>, holding the administrator's connection string; its database, <c>&lt;name&gt;-db</c>,
    /// called <c>&lt;name&gt;</c> on the server; the same application role and password; and the migration job,
    /// <c>&lt;name&gt;-migrations</c>, as a manually started Container Apps job, since a container app is started again
    /// whenever it exits.
    /// </summary>
    /// <remarks>
    /// Published, the migration job is deployed but not started: start it after each deploy that brings migrations, before
    /// the services take traffic, such as with <c>az containerapp job start</c>. The services wait for it only where the
    /// platform runs waits, as Aspire and Docker Compose do. <see cref="ServiceDatabaseOptions.DataVolume"/> applies only
    /// run here, as the flexible server keeps its own data.
    /// </remarks>
    /// <param name="builder">The app host's builder.</param>
    /// <param name="name">The service's name, such as <c>orders</c>: lowercase letters, digits and hyphens, starting with a letter.</param>
    /// <param name="migrations">The migration host's project file, relative to the app host's directory.</param>
    /// <param name="options">Where the database departs from the defaults; null keeps them all.</param>
    /// <returns>The resources added, which <c>WithServiceDatabase</c> connects a service to.</returns>
    /// <exception cref="ArgumentException"><paramref name="name"/> or the role in <paramref name="options"/> has a character it may not.</exception>
    public static AzureServiceDatabase AddAzureServiceDatabase(
        this IDistributedApplicationBuilder builder, string name, string migrations, ServiceDatabaseOptions? options = null)
    {
        if (!builder.ExecutionContext.IsPublishMode)
        {
            return new AzureServiceDatabase(builder.AddServiceDatabase(name, migrations, options));
        }

        options ??= new ServiceDatabaseOptions();
        ThrowIfInvalid(name, '-', "service's name", "orders", nameof(name));
        var role = options.ApplicationRole ?? $"{name.Replace('-', '_')}_app";
        ThrowIfInvalid(role, '_', "application role", "orders_app", nameof(options));

        // As AddServiceDatabase makes it, so a deployment asks for the same secret.
        var password = builder.AddParameter(
            $"{name}-db-app-password", new GenerateParameterDefault { MinLength = PasswordLength, Special = false }, secret: true, persist: true);

        var vault = builder.AddAzureKeyVault($"{name}-postgres-kv");
        var server = builder.AddAzurePostgresFlexibleServer($"{name}-postgres").WithPasswordAuthentication(vault);
        var database = server.AddDatabase($"{name}-db", name);

        var migrationJob = builder
            .AddDotnetProject($"{name}-migrations", migrations)
            .WithReference(database)
            .WithEnvironment(RoleNameVariable, role)
            .WithEnvironment(RolePasswordVariable, password)
            .WaitFor(database)
            .PublishAsAzureContainerAppJob();

        var connectionString = ReferenceExpression.Create(
            $"Host={server.Resource.HostName};Port=5432;Database={name};Username={role};Password={password.Resource};SSL Mode=Require");
        return new AzureServiceDatabase(server, vault, database, migrationJob, password, role, connectionString);
    }

    /// <summary>
    /// Gives a service the connection string <c>ConnectionStrings__&lt;name&gt;-db</c>, which signs in as the application
    /// role, never as the administrator, and starts it only once the database is up and the migration job has finished.
    /// Published, the service is given no role on the database's Key Vault, so it cannot read the administrator's login.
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

        return service;
    }

    // The same as AddServiceDatabase's: the name becomes resource and database names, and the role is written into the
    // connection string as it is, where a semicolon or an equals sign would change it.
    private static void ThrowIfInvalid(string value, char separator, string what, string example, string parameter)
    {
        if (value.Length == 0 || value[0] is < 'a' or > 'z'
            || value.Any(character => character != separator && character is not (>= 'a' and <= 'z' or >= '0' and <= '9')))
        {
            var separators = separator == '-' ? "hyphens" : "underscores";
            throw new ArgumentException(
                $"The {what} is '{value}'; expected lowercase letters, digits and {separators}, starting with a letter, such as '{example}'.", parameter);
        }
    }
}
