using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Meadowlark.Foundation.Persistence.Postgres.Migrations;

/// <summary>One context's migrations, which the migration job applies.</summary>
internal interface IContextMigration
{
    /// <summary>The context's type.</summary>
    Type Context { get; }

    /// <summary>The context's name, for the log.</summary>
    string Name { get; }

    /// <summary>The context's database, for statements run after migrating.</summary>
    DatabaseFacade Database { get; }

    /// <summary>The name of the table that records which of the context's migrations are applied.</summary>
    string HistoryTable { get; }

    /// <summary>Applies the pending migrations and returns the context's default schema, if it has one.</summary>
    Task<string?> MigrateAsync(CancellationToken cancellationToken);
}
