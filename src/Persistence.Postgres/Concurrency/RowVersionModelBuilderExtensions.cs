using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Meadowlark.Foundation.Persistence.Postgres.Concurrency;

/// <summary>Provides extension methods that give an entity a row version, so a save that would overwrite another change fails.</summary>
public static class RowVersionModelBuilderExtensions
{
    /// <summary>Maps <paramref name="version"/> to the row's <c>xmin</c> system column and makes it the entity's concurrency token.</summary>
    /// <typeparam name="TEntity">The type of the entity.</typeparam>
    /// <param name="entity">The builder for the entity type.</param>
    /// <param name="version">The property that holds the row version.</param>
    /// <returns>The same builder, so calls can be chained.</returns>
    /// <remarks>
    /// An update or delete matches the row only while it has the version the context read, or the one
    /// <see cref="RowVersionContextExtensions.ExpectVersion"/> set. The column is Postgres's own, so no migration adds it.
    /// </remarks>
    public static EntityTypeBuilder<TEntity> HasRowVersion<TEntity>(this EntityTypeBuilder<TEntity> entity, Expression<Func<TEntity, uint>> version)
        where TEntity : class
    {
        entity.Property(version).IsRowVersion();
        return entity;
    }
}
