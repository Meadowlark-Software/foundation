using Microsoft.EntityFrameworkCore;

namespace Meadowlark.Foundation.Persistence.Postgres.Migrations;

/// <summary>Defines rows that a developer's database starts with, such as a few orders to page through.</summary>
/// <typeparam name="TContext">The context whose tables the rows go in.</typeparam>
/// <remarks>
/// Register it with <c>AddPostgresDevelopmentData</c>. The migration job adds the rows after migrating
/// <typeparamref name="TContext"/>, in the <c>Development</c> environment only.
/// </remarks>
public interface IDevelopmentData<in TContext>
    where TContext : DbContext
{
    /// <summary>Adds the rows and saves them.</summary>
    /// <param name="context">The context to add the rows to.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <remarks>
    /// It runs every time the migration job runs, so it must leave existing rows alone, such as by returning if the table
    /// has any.
    /// </remarks>
    Task SeedAsync(TContext context, CancellationToken cancellationToken);
}
