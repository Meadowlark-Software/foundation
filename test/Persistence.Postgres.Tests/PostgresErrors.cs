using Npgsql;

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

// Static because it holds only constants and a factory of exceptions.
internal static class PostgresErrors
{
    public const string SerializationFailure = "40001";
    public const string Deadlock = "40P01";

    public static PostgresException Collision(string sqlState) => new("collided", "ERROR", "ERROR", sqlState);
}
