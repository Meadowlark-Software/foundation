using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Meadowlark.Foundation.Persistence.Postgres.Concurrency;

/// <summary>Provides extension methods that save an entity only if it has not changed since a given version.</summary>
public static class RowVersionContextExtensions
{
    /// <summary>
    /// Sets the version of <paramref name="entity"/> that the change is made to, in place of the version the context read.
    /// </summary>
    /// <typeparam name="TEntity">The type of the entity.</typeparam>
    /// <param name="context">The context that tracks the entity.</param>
    /// <param name="entity">The entity being changed.</param>
    /// <param name="version">The version the change is made to, such as the one a client read and sends back with its edit.</param>
    /// <exception cref="InvalidOperationException">
    /// The entity's type has no row version from <see cref="RowVersionModelBuilderExtensions.HasRowVersion"/>.
    /// </exception>
    /// <remarks>The save then fails if the row has changed since <paramref name="version"/>.</remarks>
    public static void ExpectVersion<TEntity>(this DbContext context, TEntity entity, uint version)
        where TEntity : class
    {
        var entry = context.Entry(entity);
        var property = entry.Metadata.GetProperties().SingleOrDefault(IsRowVersion)
            ?? throw new InvalidOperationException(
                $"{entry.Metadata.DisplayName()} has no row version; give it one with HasRowVersion in OnModelCreating.");
        entry.Property(property).OriginalValue = version;
    }

    /// <summary>
    /// Saves the context's changes, unless a row it updates or deletes has changed since the expected version.
    /// </summary>
    /// <param name="context">The context to save.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>
    /// A task whose result is <see langword="true"/> if the changes were saved; otherwise, <see langword="false"/>, and
    /// nothing was saved.
    /// </returns>
    /// <remarks>
    /// On <see langword="false"/>, the caller typically responds with 409 Conflict. The context's changes are kept, so it can
    /// try again after reloading.
    /// </remarks>
    public static async Task<bool> SaveUnlessChangedAsync(this DbContext context, CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }

    private static bool IsRowVersion(IProperty property) =>
        property.IsConcurrencyToken && property.ValueGenerated == ValueGenerated.OnAddOrUpdate;
}
