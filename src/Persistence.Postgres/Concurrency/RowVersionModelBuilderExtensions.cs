using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Meadowlark.Foundation.Persistence.Postgres.Concurrency;

/// <summary>Gives an entity a row version, so a save that would overwrite someone else's change is refused.</summary>
public static class RowVersionModelBuilderExtensions
{
    /// <summary>
    /// Maps <paramref name="version"/> to the row's <c>xmin</c>, the number Postgres changes on every update of the row,
    /// and makes it the entity's concurrency token: an update or delete matches the row only while it still has the
    /// version the context read, or the one <see cref="RowVersionContextExtensions.ExpectVersion"/> set. The column is
    /// Postgres's own, so no migration adds it.
    /// </summary>
    public static EntityTypeBuilder<TEntity> HasRowVersion<TEntity>(this EntityTypeBuilder<TEntity> entity, Expression<Func<TEntity, uint>> version)
        where TEntity : class
    {
        entity.Property(version).IsRowVersion();
        return entity;
    }
}
