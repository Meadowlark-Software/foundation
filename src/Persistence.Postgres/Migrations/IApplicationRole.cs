using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Meadowlark.Foundation.Persistence.Postgres.Migrations;

/// <summary>Keeps the application's role in step with the schemas it may use.</summary>
internal interface IApplicationRole
{
    /// <summary>
    /// Makes the role, or sets its password again, and lets it read and change the rows of each schema, but only read
    /// the tables named <paramref name="historyTables"/> in them, on <paramref name="database"/>'s connection as the
    /// administrator the migrations connect as. Throws <see cref="InvalidOperationException"/>, changing nothing, when the
    /// role exists with more rights than these: the administrator's, a schema's ownership, or a role attribute.
    /// </summary>
    Task EnsureAsync(
        DatabaseFacade database,
        IReadOnlyCollection<string> schemas,
        IReadOnlyCollection<string> historyTables,
        CancellationToken cancellationToken);
}
