namespace Meadowlark.Foundation.Persistence.Postgres.Migrations;

/// <summary>The <see cref="PostgresMigration"/> given when <typeparamref name="TContext"/> was added to the migration job.</summary>
internal sealed record ContextMigrationSettings<TContext>(PostgresMigration Migration);
