using Microsoft.EntityFrameworkCore;

namespace Meadowlark.Foundation.Persistence.Postgres.Migrations;

/// <summary>
/// Rows a developer's database starts with, such as a few orders to page through, which the migration job adds after
/// migrating <typeparamref name="TContext"/>, in <c>Development</c> only. Register it with
/// <c>AddPostgresDevelopmentData</c>.
/// </summary>
/// <typeparam name="TContext">The context whose tables the rows go in.</typeparam>
public interface IDevelopmentData<in TContext>
    where TContext : DbContext
{
    /// <summary>
    /// Adds the rows and saves them. It runs every time the migration job does, so each time the developer starts the
    /// service, and must leave rows already there alone, such as by returning when the table has any.
    /// </summary>
    Task SeedAsync(TContext context, CancellationToken cancellationToken);
}
