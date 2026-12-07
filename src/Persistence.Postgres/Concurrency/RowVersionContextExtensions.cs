using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Meadowlark.Foundation.Persistence.Postgres.Concurrency;

/// <summary>Saves an entity only if no one changed it since the version a person saw.</summary>
public static class RowVersionContextExtensions
{
    /// <summary>
    /// Says which version of <paramref name="entity"/> the change is made to, such as the one a client read and sends
    /// back with its edit, in place of the version the context read; the save then fails if the row has moved on. The
    /// entity's type needs a row version, given by <see cref="RowVersionModelBuilderExtensions.HasRowVersion"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">The entity's type has no row version.</exception>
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
    /// Saves the context's changes, unless a row it updates or deletes was changed or deleted since the version it
    /// expected: then nothing is saved and the answer is <see langword="false"/>, for the caller to answer 409 and let
    /// the person reload. The context's changes stay as they were, so it may try again after reloading.
    /// </summary>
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
