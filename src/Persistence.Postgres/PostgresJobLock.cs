using Meadowlark.Foundation.Jobs;
using Npgsql;

namespace Meadowlark.Foundation.Persistence.Postgres;

/// <summary>
/// Provides an <see cref="IJobLock"/> that grants each job to one process through a Postgres session-level advisory lock.
/// </summary>
/// <remarks>
/// Each lock is held on its own unpooled connection, so closing it frees the lock even when unlocking fails. The
/// connection sends keepalives, so a process that dies or is cut off loses the lock once Postgres notices.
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

    /// <summary>Gets the advisory lock key for a job, prefixed to keep it apart from other advisory locks.</summary>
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
            // A lease owns the connection from here on. Without one, nothing else disposes it.
            if (lease is null)
            {
                await connection.DisposeAsync();
            }
        }
    }
}
