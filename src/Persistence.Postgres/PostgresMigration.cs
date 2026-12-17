using System.Collections.Immutable;
using Meadowlark.Foundation.Persistence.Postgres.Migrations;

namespace Meadowlark.Foundation.Persistence.Postgres;

/// <summary>Represents the settings for migrating one <c>DbContext</c>.</summary>
public sealed record PostgresMigration
{
    /// <summary>
    /// Gets the rights the application role has on each table the context maps, unless
    /// <see cref="ApplicationRoleRightsByEntity"/> overrides them. The default is <see cref="TableRights.All"/>.
    /// </summary>
    /// <remarks>
    /// The package's own tables, such as the outbox and sessions, keep every right their stores need. The rights are
    /// granted again on each run of the migration job, so widening them takes effect on the next run.
    /// </remarks>
    public TableRights ApplicationRoleRights { get; init; } = TableRights.All;

    /// <summary>
    /// Gets the rights the application role has on the table of each entity type, in place of
    /// <see cref="ApplicationRoleRights"/>, such as <c>Select | Insert | Delete</c> for a table whose rows never change.
    /// </summary>
    /// <remarks>
    /// An owned or derived type that is not listed takes its owner's or base type's rights, and a table shared by several
    /// entity types gets every right any of them has. An entity type not in the context's model fails the migration job
    /// before it migrates anything.
    /// </remarks>
    public IReadOnlyDictionary<Type, TableRights> ApplicationRoleRightsByEntity { get; init; } = ImmutableDictionary<Type, TableRights>.Empty;
}
