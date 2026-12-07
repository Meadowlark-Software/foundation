using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Dotnet;

namespace Meadowlark.Foundation.AppHost;

/// <summary>
/// A service's database, made by <c>AddServiceDatabase</c>: its server, the database, the migration job and the role the
/// services connect as. Change a resource through its builder, such as <c>Server.WithImageTag(...)</c> or
/// <c>Migrations.WithEnvironment(...)</c>.
/// </summary>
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

    /// <summary>The Postgres container, named <c>&lt;name&gt;-postgres</c>.</summary>
    public IResourceBuilder<PostgresServerResource> Server { get; }

    /// <summary>
    /// The database, named <c>&lt;name&gt;-db</c> in the app host and <c>&lt;name&gt;</c> on the server; its connection
    /// string signs in as the server's administrator, so only the migration job is given it.
    /// </summary>
    public IResourceBuilder<PostgresDatabaseResource> Database { get; }

    /// <summary>
    /// The migration job, named <c>&lt;name&gt;-migrations</c>: it waits for the database, migrates it as the
    /// administrator, keeps the application role in step through <c>Persistence__ApplicationRole__Name</c> and
    /// <c>Password</c>, and exits.
    /// </summary>
    public IResourceBuilder<DotnetProjectResource> Migrations { get; }

    /// <summary>
    /// The application role's password, named <c>&lt;name&gt;-db-app-password</c>: a secret of 32 letters and digits,
    /// generated once and kept in the app host's user secrets.
    /// </summary>
    public IResourceBuilder<ParameterResource> ApplicationRolePassword { get; }

    /// <summary>The role the services connect as, which may read and change rows but not tables.</summary>
    public string ApplicationRole { get; }

    /// <summary>The connection string that signs in to the database as <see cref="ApplicationRole"/>.</summary>
    public ReferenceExpression ApplicationConnectionString { get; }
}
