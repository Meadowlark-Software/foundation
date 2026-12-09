using System.Collections.Immutable;
using Meadowlark.Foundation.Persistence.Postgres.Migrations;

namespace Meadowlark.Foundation.Persistence.Postgres;

/// <summary>How the migration job treats one <c>DbContext</c>, given when it is added to the job.</summary>
public sealed record PostgresMigration
{
    /// <summary>
    /// What the application role may do to the rows of each table the context maps, unless
    /// <see cref="ApplicationRoleRightsByEntity"/> says otherwise for it; <see cref="TableRights.All"/> unless set. The
    /// tables of the package's own stores, such as the outbox and the sessions, keep every right those stores need.
    /// </summary>
    public TableRights ApplicationRoleRights { get; init; } = TableRights.All;

    /// <summary>
    /// What the application role may do to the rows of the table of each entity type named, in place of
    /// <see cref="ApplicationRoleRights"/>, such as <c>Select | Insert | Delete</c> for a table whose rows are never
    /// changed. An owned or derived type that is not named takes its owner's or base type's rights, and a table several
    /// entity types share gets every right any of them is given. An entity type the context's model does not have fails
    /// the migration job before it migrates anything.
    /// </summary>
    public IReadOnlyDictionary<Type, TableRights> ApplicationRoleRightsByEntity { get; init; } = ImmutableDictionary<Type, TableRights>.Empty;
}
