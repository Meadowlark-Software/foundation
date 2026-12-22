using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Meadowlark.Foundation.Persistence.Postgres.Migrations;

/// <summary>Defines methods that create the application role, set its rights, and check that it can sign in.</summary>
internal interface IApplicationRole
{
    /// <summary>
    /// Creates the role or resets its password, and lets it read and change the rows of each schema, but only read
    /// <paramref name="historyTables"/> and do no more than <paramref name="narrowedTables"/> allow.
    /// </summary>
    /// <remarks>
    /// It runs on <paramref name="database"/>'s administrator connection. It throws <see cref="InvalidOperationException"/>,
    /// changing nothing, if the role already has more rights: the administrator's, ownership of a schema or an object in one,
    /// membership of a predefined role, or a role attribute such as <c>SUPERUSER</c>.
    /// </remarks>
    Task EnsureAsync(
        DatabaseFacade database,
        IReadOnlyCollection<string> schemas,
        IReadOnlyCollection<string> historyTables,
        IReadOnlyCollection<NarrowedTable> narrowedTables,
        CancellationToken cancellationToken);

    /// <summary>Signs in as the role with <paramref name="database"/>'s other connection settings, such as its SSL mode.</summary>
    /// <remarks>
    /// It throws <see cref="InvalidOperationException"/>, with Npgsql's error as the inner exception, if the sign-in fails,
    /// such as for the password, the <c>CONNECT</c> right, the server's authentication rules, or TLS.
    /// </remarks>
    Task SignInAsync(DatabaseFacade database, CancellationToken cancellationToken);
}
