using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Azure;
using Aspire.Hosting.Dotnet;

namespace Meadowlark.Foundation.AppHost.Azure;

/// <summary>
/// A service's database, made by <c>AddAzureServiceDatabase</c>: run here, or published anywhere but Azure Container
/// Apps, the Postgres container <c>AddServiceDatabase</c> makes; published to Azure, an Azure Database for PostgreSQL flexible server with its administrator's
/// secret in a Key Vault of its own. Either way, the migration job and the role the services connect as. Change a
/// resource through its builder, such as <c>Server?.ConfigureInfrastructure(...)</c> or
/// <c>Migrations.WithEnvironment(...)</c>.
/// </summary>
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

    /// <summary>Published to Azure, the name of the deploy step that runs the migration job; otherwise, null.</summary>
    internal string? MigrationStep { get; }

    /// <summary>
    /// Run here, or published anywhere but Azure Container Apps, what <c>AddServiceDatabase</c> made, the same in every
    /// way, such as for <c>Local.Server.WithPgWeb()</c>; published to Azure, null.
    /// </summary>
    public ServiceDatabase? Local { get; }

    /// <summary>
    /// Published to Azure, the flexible server, named <c>&lt;name&gt;-postgres</c> unless <see cref="AzureServiceDatabaseNames.Server"/>
    /// names it; otherwise, null.
    /// </summary>
    public IResourceBuilder<AzurePostgresFlexibleServerResource>? Server { get; }

    /// <summary>
    /// Published to Azure, the Key Vault that holds the administrator's connection string, named <c>&lt;name&gt;-postgres-kv</c>
    /// unless <see cref="AzureServiceDatabaseNames.Vault"/> names it, which only the migration job may read; otherwise, null.
    /// </summary>
    public IResourceBuilder<AzureKeyVaultResource>? Vault { get; }

    /// <summary>
    /// The database, named <c>&lt;name&gt;-db</c> in the app host and <c>&lt;name&gt;</c> on the server; its connection
    /// string signs in as the server's administrator, so only the migration job is given it.
    /// </summary>
    public IResourceBuilder<IResourceWithConnectionString> Database { get; }

    /// <summary>
    /// The migration job, named <c>&lt;name&gt;-migrations</c>, or published <see cref="AzureServiceDatabaseNames.Migrations"/>
    /// when that names it: it waits for the database, migrates it as the
    /// administrator, keeps the application role in step through <c>Persistence__ApplicationRole__Name</c> and
    /// <c>Password</c>, and exits. Published, it is a manually triggered Container Apps job that <c>aspire deploy</c> runs before the services.
    /// </summary>
    public IResourceBuilder<DotnetProjectResource> Migrations { get; }

    /// <summary>
    /// The application role's password, named <c>&lt;name&gt;-db-app-password</c>: a secret of 32 letters and digits,
    /// generated once and kept in the app host's user secrets.
    /// </summary>
    public IResourceBuilder<ParameterResource> ApplicationRolePassword { get; }

    /// <summary>The role the services connect as, which may read and change rows but not tables.</summary>
    public string ApplicationRole { get; }

    /// <summary>
    /// The connection string that signs in to the database as <see cref="ApplicationRole"/>: published, to the flexible
    /// server's host on port 5432, over TLS.
    /// </summary>
    public ReferenceExpression ApplicationConnectionString { get; }
}
