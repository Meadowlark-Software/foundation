using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;

namespace Meadowlark.Foundation.Persistence.Postgres;

/// <summary>
/// Whether the database answers, connecting as the service does, so a process that cannot reach it is taken out of
/// rotation rather than sent requests it would fail. It is not a liveness check: an outage of the database should not
/// restart every process that uses it.
/// </summary>
internal sealed class PostgresReadinessCheck : IHealthCheck
{
    /// <summary>The start of the check's name, followed by the connection string's.</summary>
    public const string NamePrefix = "postgres-";

    /// <summary>How long the database has to answer before the process is reported not ready.</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private readonly string _connectionString;

    public PostgresReadinessCheck(string connectionString)
    {
        _connectionString = connectionString;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            await using var connection = new NpgsqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            await using var command = new NpgsqlCommand("select 1", connection);
            await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
            return HealthCheckResult.Healthy();
        }
        catch (Exception exception) when (exception is NpgsqlException or TimeoutException or InvalidOperationException)
        {
            return HealthCheckResult.Unhealthy("The database did not answer.", exception);
        }
    }
}
