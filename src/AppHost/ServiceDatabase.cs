using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Dotnet;

namespace Meadowlark.Foundation.AppHost;

/// <summary>
/// Represents the resources <c>AddServiceDatabase</c> adds: the server, the database, the migration job, and the role
/// the services connect as.
/// </summary>
/// <remarks>
/// Change a resource through its builder, such as <c>Server.WithImageTag(...)</c> or <c>Migrations.WithEnvironment(...)</c>.
/// </remarks>
public sealed record ServiceDatabase
{
    internal ServiceDatabase(
        IResourceBuilder<PostgresServerResource> server,
        IResourceBuilder<PostgresDatabaseResource> database,
        IResourceBuilder<DotnetProjectResource> migrations,
        IResourceBuilder<ParameterResource> applicationRolePassword,
        string applicationRole)
    {
        Server = server;
        Database = database;
        Migrations = migrations;
        ApplicationRolePassword = applicationRolePassword;
        ApplicationRole = applicationRole;
        ApplicationConnectionString = ReferenceExpression.Create(
            $"Host={server.Resource.Host};Port={server.Resource.Port};Database={database.Resource.DatabaseName};Username={applicationRole};Password={applicationRolePassword.Resource}");
    }

    /// <summary>Gets the Postgres container, named <c>&lt;name&gt;-postgres</c>.</summary>
    public IResourceBuilder<PostgresServerResource> Server { get; }

    /// <summary>
    /// Gets the database, named <c>&lt;name&gt;-db</c> in the app host and <c>&lt;name&gt;</c> on the server.
    /// </summary>
    /// <remarks>Its connection string signs in as the server's administrator, so only the migration job gets it.</remarks>
    public IResourceBuilder<PostgresDatabaseResource> Database { get; }

    /// <summary>Gets the migration job, named <c>&lt;name&gt;-migrations</c>.</summary>
    /// <remarks>
    /// The job waits for the database, migrates it as the administrator, creates or updates the application role from
    /// <c>Persistence__ApplicationRole__Name</c> and <c>Persistence__ApplicationRole__Password</c>, and exits.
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
    public ReferenceExpression ApplicationConnectionString { get; }
}
