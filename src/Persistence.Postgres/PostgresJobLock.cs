using Meadowlark.Foundation.Hosting;
using Npgsql;

namespace Meadowlark.Foundation.Persistence.Postgres;

/// <summary>
/// Grants each scheduled job to one process at a time through a Postgres session-level advisory lock, held on a
/// connection of its own for as long as the process runs the job.
/// </summary>
/// <remarks>
/// The connection is not pooled, so closing it ends the session and frees the lock even when unlocking fails, and it
/// sends keepalives, so a process that dies or is cut off loses the lock once Postgres notices.
/// </remarks>
internal sealed class PostgresJobLock : IJobLock
{
    private const int KeepAliveSeconds = 30;
    private const string TryLock = "SELECT pg_try_advisory_lock(hashtextextended(@key, 0))";

    private readonly string _connectionString;

    public PostgresJobLock(JobLockConnection connection)
    {
        _connectionString = new NpgsqlConnectionStringBuilder(connection.ConnectionString)
        {
            Pooling = false,
            KeepAlive = KeepAliveSeconds,
        }.ConnectionString;
    }

    /// <summary>The advisory lock key for a job, kept apart from other uses of advisory locks by its prefix.</summary>
    internal static string KeyOf(string jobName) => "meadowlark-job:" + jobName;

    public async Task<IJobLease?> TryTakeAsync(string jobName, CancellationToken cancellationToken)
    {
        var connection = new NpgsqlConnection(_connectionString);
        PostgresJobLease? lease = null;
        try
        {
            await connection.OpenAsync(cancellationToken);
            await using var command = new NpgsqlCommand(TryLock, connection);
            command.Parameters.AddWithValue("key", KeyOf(jobName));
            if (await command.ExecuteScalarAsync(cancellationToken) is true)
            {
                lease = new PostgresJobLease(connection, KeyOf(jobName));
            }

            return lease;
        }
        finally
        {
            // The lease holds the connection from here on; without one, nothing does.
            if (lease is null)
            {
                await connection.DisposeAsync();
            }
        }
    }
}
