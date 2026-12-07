using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Migrations.Internal;

namespace Meadowlark.Foundation.Persistence.Postgres.Migrations;

/// <summary>Npgsql's migrations history table, put in the context's default schema when no schema is set for it.</summary>
/// <remarks>
/// EF leaves a history table with no schema unqualified, so Postgres puts it in the first schema of the search path,
/// usually <c>public</c>, whatever schema the model's <c>HasDefaultSchema</c> sets, and every context of the database
/// then shares one table. The schema is read from the model when asked for, not in the constructor, because the context
/// makes this while it is still being built.
/// </remarks>
#pragma warning disable EF1001 // Npgsql's repository is public but in an internal namespace; deriving from it keeps its SQL and its lock.
internal sealed class ContextSchemaHistoryRepository(HistoryRepositoryDependencies dependencies) : NpgsqlHistoryRepository(dependencies)
{
    protected override string? TableSchema => base.TableSchema ?? Dependencies.CurrentContext.Context.Model.GetDefaultSchema();
}
#pragma warning restore EF1001
