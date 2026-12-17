using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Meadowlark.Foundation.Persistence.Postgres.Migrations;

/// <summary>Defines one context's migrations, which the migration job applies.</summary>
internal interface IContextMigration
{
    /// <summary>Gets the context's type.</summary>
    Type Context { get; }

    /// <summary>Gets the context's name, for the log.</summary>
    string Name { get; }

    /// <summary>Gets the context's database, for statements run after migrating.</summary>
    DatabaseFacade Database { get; }

    /// <summary>Gets the name of the migrations history table.</summary>
    string HistoryTable { get; }

    /// <summary>
    /// Gets the context's tables on which the application role has fewer rights than <see cref="TableRights.All"/>, read
    /// from the model without connecting.
    /// </summary>
    /// <remarks>
    /// It throws <see cref="InvalidOperationException"/> if <see cref="PostgresMigration.ApplicationRoleRightsByEntity"/>
    /// names an entity type the model does not have.
    /// </remarks>
    IReadOnlyList<NarrowedTable> NarrowedTables();

    /// <summary>Applies the pending migrations and returns the context's default schema, if it has one.</summary>
    Task<string?> MigrateAsync(CancellationToken cancellationToken);
}
