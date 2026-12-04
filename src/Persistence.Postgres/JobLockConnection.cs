namespace Meadowlark.Foundation.Persistence.Postgres;

/// <summary>The connection string <see cref="PostgresJobLock"/> holds its locks on.</summary>
internal sealed record JobLockConnection(string ConnectionString);
