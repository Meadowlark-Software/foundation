using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Meadowlark.Foundation.Persistence.Postgres.Migrations;

/// <summary>Keeps the application's role in step with the schemas it may use.</summary>
internal interface IApplicationRole
{
    /// <summary>
    /// Makes the role, or sets its password again, and lets it read and change the rows of each schema, but only read
    /// the tables named <paramref name="historyTables"/> in them, and do no more than <paramref name="narrowedTables"/>
    /// say to theirs, on <paramref name="database"/>'s connection as the
    /// administrator the migrations connect as. Throws <see cref="InvalidOperationException"/>, changing nothing, when the
    /// role exists with more rights than these: the administrator's, a schema's ownership, or a role attribute.
    /// </summary>
    Task EnsureAsync(
        DatabaseFacade database,
        IReadOnlyCollection<string> schemas,
        IReadOnlyCollection<string> historyTables,
        IReadOnlyCollection<NarrowedTable> narrowedTables,
        CancellationToken cancellationToken);

    /// <summary>
    /// Signs in as the role, to <paramref name="database"/>'s host and database with its other connection settings, such
    /// as its SSL mode, as the services will. Throws <see cref="InvalidOperationException"/>, with Npgsql's error as the
    /// inner exception, when the role cannot: its password, its <c>CONNECT</c> right on the database, the server's
    /// authentication rules or TLS refuses it.
    /// </summary>
    Task SignInAsync(DatabaseFacade database, CancellationToken cancellationToken);
}
