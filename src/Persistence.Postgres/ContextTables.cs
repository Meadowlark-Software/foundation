using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Persistence.Postgres;

// Static because it holds only the check.

/// <summary>Provides a startup check that a context maps a package's table.</summary>
/// <remarks>Without it, a missing table fails only at first use, with an error naming a row type the consumer cannot see.</remarks>
internal static class ContextTables
{
    /// <param name="scopes">The factory for the scope the context is resolved from.</param>
    /// <param name="row">The package's row type the context must map.</param>
    /// <param name="registration">The registration method, such as <c>AddPostgresSessions</c>.</param>
    /// <param name="what">A description of the rows, such as <c>data protection keys</c>.</param>
    /// <param name="table">The table's short name, such as <c>keys</c>.</param>
    /// <param name="modelCall">The model builder method that maps the table, such as <c>HasSessions</c>.</param>
    public static ValidateOptionsResult Validate<TContext>(IServiceScopeFactory scopes, Type row, string registration, string what, string table, string modelCall)
        where TContext : DbContext
    {
        using var scope = scopes.CreateScope();
        var context = typeof(TContext).Name;
        return scope.ServiceProvider.GetRequiredService<TContext>().Model.FindEntityType(row) is null
            ? ValidateOptionsResult.Fail(
                $"{registration}<{context}>() keeps the {what} in {context}, but its model has no {table} table; "
                + $"expected modelBuilder.{modelCall}() in {context}.OnModelCreating, and a migration that adds the table.")
            : ValidateOptionsResult.Success;
    }
}
