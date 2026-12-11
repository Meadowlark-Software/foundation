using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Persistence.Postgres;

/// <summary>
/// Checks at startup that a context a package keeps its rows in maps the package's table, which otherwise fails only at
/// the first use, with an error naming a row type the consumer cannot see.
/// </summary>
/// <remarks>Static because it holds only the check.</remarks>
internal static class ContextTables
{
    /// <param name="scopes">Makes the scope the context is taken from.</param>
    /// <param name="row">The package's row type the context must map.</param>
    /// <param name="registration">The call that keeps the rows in the context, such as <c>AddPostgresSessions</c>.</param>
    /// <param name="what">What the rows are, such as <c>data protection keys</c>.</param>
    /// <param name="table">What the table is called, such as <c>keys</c>.</param>
    /// <param name="modelCall">The model builder call that maps the table, such as <c>HasSessions</c>.</param>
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
