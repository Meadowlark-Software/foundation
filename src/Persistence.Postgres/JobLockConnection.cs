namespace Meadowlark.Foundation.Persistence.Postgres;

/// <summary>Represents the connection string <see cref="PostgresJobLock"/> takes its locks on.</summary>
internal sealed record JobLockConnection(string ConnectionString);
