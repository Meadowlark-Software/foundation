using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Migrations.Internal;

namespace Meadowlark.Foundation.Persistence.Postgres.Migrations;

/// <summary>Represents Npgsql's migrations history table, placed in the context's default schema if no schema is set.</summary>
/// <remarks>
/// EF otherwise leaves the table unqualified, in the first schema of the search path, so every context of the database
/// shares one table. The schema is read lazily because the context creates this while its model is still being built.
/// </remarks>
#pragma warning disable EF1001 // Npgsql's repository is public but in an internal namespace; deriving from it keeps its SQL and its lock.
internal sealed class ContextSchemaHistoryRepository(HistoryRepositoryDependencies dependencies) : NpgsqlHistoryRepository(dependencies)
{
    protected override string? TableSchema => base.TableSchema ?? Dependencies.CurrentContext.Context.Model.GetDefaultSchema();
}
#pragma warning restore EF1001
