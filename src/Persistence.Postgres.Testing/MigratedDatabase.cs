using Microsoft.Extensions.Hosting;
using Npgsql;

namespace Meadowlark.Foundation.Persistence.Postgres.Testing;

/// <summary>
/// Represents a database that a service's own migration job has migrated, and what its application role may do there.
/// </summary>
/// <remarks>
/// Use it to check that the service can do its work as the role a deployment gives it, and nothing more. For a test of one
/// context, which needs no role, use <see cref="TestDatabase{TContext}"/>.
/// </remarks>
public sealed class MigratedDatabase
{
    private const string Password = "test";

    private MigratedDatabase(string applicationRoleConnectionString)
    {
        ApplicationRoleConnectionString = applicationRoleConnectionString;
    }

    /// <summary>Gets a connection string for the database as the application role, with pooling off.</summary>
    public string ApplicationRoleConnectionString { get; }

    /// <summary>Runs a service's migration job on a database until it ends.</summary>
    /// <param name="connectionString">
    /// A connection string for the database as the server's administrator, such as one that
    /// <see cref="PostgresServerFixture.CreateDatabaseAsync(CancellationToken)"/> returns.
    /// </param>
    /// <param name="connectionStringName">The name of the connection string the job reads, such as <c>orders-db</c>.</param>
    /// <param name="register">An action that registers the job as the service does, ending in <c>AddPostgresMigrationJob</c>.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task whose result is the migrated database.</returns>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled before the job ended.</exception>
    /// <remarks>
    /// <para>
    /// The job runs in an application builder whose environment is <c>Development</c> and whose only configuration is the
    /// connection string and the application role, so <paramref name="register"/> sets anything else the job reads. If the
    /// job fails, its exception propagates.
    /// </para>
    /// <para>
    /// The role is named for the database, because every database on a server shares its roles. Running the job again on the
    /// same database therefore keeps the role.
    /// </para>
    /// </remarks>
    public static async Task<MigratedDatabase> MigrateAsync(
        string connectionString, string connectionStringName, Action<HostApplicationBuilder> register, CancellationToken cancellationToken)
    {
        var administrator = new NpgsqlConnectionStringBuilder(connectionString);
        var role = $"{administrator.Database}_app";
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = Environments.Development });
        builder.Configuration[$"ConnectionStrings:{connectionStringName}"] = connectionString;
        builder.Configuration["Persistence:ApplicationRole:Name"] = role;
        builder.Configuration["Persistence:ApplicationRole:Password"] = Password;
        register(builder);
        using (var host = builder.Build())
        {
            await host.RunAsync(cancellationToken).ConfigureAwait(false);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new MigratedDatabase(
            new NpgsqlConnectionStringBuilder(connectionString) { Username = role, Password = Password, Pooling = false }.ConnectionString);
    }

    /// <summary>Determines whether Postgres lets the application role run a statement, without keeping what it changes.</summary>
    /// <param name="sql">The statement, such as <c>DELETE FROM orders.payments</c>.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>
    /// A task whose result is <see langword="true"/> if the statement ran; <see langword="false"/> if the role lacks a
    /// privilege it needs.
    /// </returns>
    /// <exception cref="PostgresException">The statement failed for any other reason, such as a table that does not exist.</exception>
    public async Task<bool> ApplicationRoleMayAsync(string sql, CancellationToken cancellationToken)
    {
        var connection = new NpgsqlConnection(ApplicationRoleConnectionString);
        await using (connection.ConfigureAwait(false))
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            // Rolled back when it is disposed.
            var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            await using (transaction.ConfigureAwait(false))
            {
                var command = new NpgsqlCommand(sql, connection, transaction);
                await using (command.ConfigureAwait(false))
                {
                    try
                    {
                        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
                        return true;
                    }
                    catch (PostgresException refusal) when (refusal.SqlState == PostgresErrorCodes.InsufficientPrivilege)
                    {
                        return false;
                    }
                }
            }
        }
    }
}
