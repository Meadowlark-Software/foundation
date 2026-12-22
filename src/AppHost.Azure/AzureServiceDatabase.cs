using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Azure;
using Aspire.Hosting.Dotnet;

namespace Meadowlark.Foundation.AppHost.Azure;

/// <summary>
/// Represents the resources <c>AddAzureServiceDatabase</c> adds: the server, the database, the migration job, and the
/// role the services connect as.
/// </summary>
/// <remarks>
/// When the database is published to Azure Container Apps, the server is an Azure Database for PostgreSQL flexible server
/// with its administrator's secret in a Key Vault of its own. Otherwise, it is the Postgres container that
/// <c>AddServiceDatabase</c> adds. Change a resource through its builder, such as
/// <c>Server?.ConfigureInfrastructure(...)</c> or <c>Migrations.WithEnvironment(...)</c>.
/// </remarks>
public sealed record AzureServiceDatabase
{
    internal AzureServiceDatabase(ServiceDatabase local)
    {
        Local = local;
        Database = local.Database.ApplicationBuilder.CreateResourceBuilder<IResourceWithConnectionString>(local.Database.Resource);
        Migrations = local.Migrations;
        ApplicationRolePassword = local.ApplicationRolePassword;
        ApplicationRole = local.ApplicationRole;
        ApplicationConnectionString = local.ApplicationConnectionString;
    }

    internal AzureServiceDatabase(
        IResourceBuilder<AzurePostgresFlexibleServerResource> server,
        IResourceBuilder<AzureKeyVaultResource> vault,
        IResourceBuilder<AzurePostgresFlexibleServerDatabaseResource> database,
        IResourceBuilder<DotnetProjectResource> migrations,
        IResourceBuilder<ParameterResource> applicationRolePassword,
        string applicationRole,
        ReferenceExpression applicationConnectionString,
        string migrationStep)
    {
        MigrationStep = migrationStep;
        Server = server;
        Vault = vault;
        Database = database.ApplicationBuilder.CreateResourceBuilder<IResourceWithConnectionString>(database.Resource);
        Migrations = migrations;
        ApplicationRolePassword = applicationRolePassword;
        ApplicationRole = applicationRole;
        ApplicationConnectionString = applicationConnectionString;
    }

    /// <summary>Gets the name of the deploy step that runs the migration job when published to Azure; otherwise, <see langword="null"/>.</summary>
    internal string? MigrationStep { get; }

    /// <summary>
    /// Gets the resources <c>AddServiceDatabase</c> added when the app host runs or publishes anywhere but Azure
    /// Container Apps; otherwise, <see langword="null"/>.
    /// </summary>
    /// <remarks>Use it to configure the Postgres container, such as with <c>Local?.Server.WithPgWeb()</c>.</remarks>
    public ServiceDatabase? Local { get; }

    /// <summary>
    /// Gets the flexible server when published to Azure; otherwise, <see langword="null"/>. It is named
    /// <c>&lt;name&gt;-postgres</c> unless <see cref="AzureServiceDatabaseNames.Server"/> is set.
    /// </summary>
    public IResourceBuilder<AzurePostgresFlexibleServerResource>? Server { get; }

    /// <summary>
    /// Gets the Key Vault that holds the administrator's connection string when published to Azure; otherwise,
    /// <see langword="null"/>. It is named <c>&lt;name&gt;-postgres-kv</c> unless <see cref="AzureServiceDatabaseNames.Vault"/>
    /// is set, and only the migration job can read it.
    /// </summary>
    public IResourceBuilder<AzureKeyVaultResource>? Vault { get; }

    /// <summary>
    /// Gets the database, named <c>&lt;name&gt;-db</c> in the app host and <c>&lt;name&gt;</c> on the server.
    /// </summary>
    /// <remarks>Its connection string signs in as the server's administrator, so only the migration job gets it.</remarks>
    public IResourceBuilder<IResourceWithConnectionString> Database { get; }

    /// <summary>
    /// Gets the migration job, named <c>&lt;name&gt;-migrations</c>, or, when published, <see cref="AzureServiceDatabaseNames.Migrations"/>
    /// if it is set.
    /// </summary>
    /// <remarks>
    /// The job waits for the database, migrates it as the administrator, creates or updates the application role from
    /// <c>Persistence__ApplicationRole__Name</c> and <c>Persistence__ApplicationRole__Password</c>, and exits. When published
    /// to Azure, it is a manually triggered Container Apps job that <c>aspire deploy</c> runs before the services.
    /// </remarks>
    public IResourceBuilder<DotnetProjectResource> Migrations { get; }

    /// <summary>
    /// Gets the application role's password parameter, named <c>&lt;name&gt;-db-app-password</c>: a secret of 32 letters
    /// and digits, generated once and kept in the app host's user secrets.
    /// </summary>
    public IResourceBuilder<ParameterResource> ApplicationRolePassword { get; }

    /// <summary>Gets the role the services connect as, which can read and change rows but not tables.</summary>
    public string ApplicationRole { get; }

    /// <summary>Gets the connection string that signs in to the database as <see cref="ApplicationRole"/>.</summary>
    /// <remarks>
    /// When published to Azure, it connects to the flexible server's host on port 5432 with <c>SSL Mode=VerifyFull</c>.
    /// </remarks>
    public ReferenceExpression ApplicationConnectionString { get; }
}
