using System.Data;
using Meadowlark.Foundation.Jobs;
using Npgsql;

namespace Meadowlark.Foundation.Persistence.Postgres;

/// <summary>Represents a job's advisory lock, held on the connection that took it. Disposing it unlocks and closes the connection.</summary>
internal sealed class PostgresJobLease : IJobLease
{
    private const string Held = """
        SELECT EXISTS (
            SELECT 1 FROM pg_locks WHERE locktype = 'advisory' AND pid = pg_backend_pid() AND granted)
        """;

    private const string Unlock = "SELECT pg_advisory_unlock(hashtextextended(@key, 0))";

    private readonly NpgsqlConnection _connection;
    private readonly string _key;

    public PostgresJobLease(NpgsqlConnection connection, string key)
    {
        _connection = connection;
        _key = key;
    }

    public async Task<bool> IsHeldAsync(CancellationToken cancellationToken)
    {
        if (_connection.State != ConnectionState.Open)
        {
            return false;
        }

        try
        {
            await using var command = new NpgsqlCommand(Held, _connection);
            return await command.ExecuteScalarAsync(cancellationToken) is true;
        }
        catch (NpgsqlException)
        {
            // The session is gone, and its lock with it.
            return false;
        }
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (_connection.State == ConnectionState.Open)
            {
                await using var command = new NpgsqlCommand(Unlock, _connection);
                command.Parameters.AddWithValue("key", _key);
                await command.ExecuteScalarAsync();
            }
        }
        catch (NpgsqlException)
        {
            // Closing the connection ends the session, which frees the lock anyway.
        }
        finally
        {
            await _connection.DisposeAsync();
        }
    }
}
