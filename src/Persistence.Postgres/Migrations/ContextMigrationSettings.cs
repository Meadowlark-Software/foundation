namespace Meadowlark.Foundation.Persistence.Postgres.Migrations;

/// <summary>Represents the <see cref="PostgresMigration"/> settings for <typeparamref name="TContext"/>.</summary>
internal sealed record ContextMigrationSettings<TContext>(PostgresMigration Migration);
