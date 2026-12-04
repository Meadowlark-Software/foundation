using Microsoft.EntityFrameworkCore;

namespace Meadowlark.Foundation.Persistence.Postgres.DataProtection;

/// <summary>Adds a table of data protection keys to a context's model.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class DataProtectionModelBuilderExtensions
{
    /// <summary>Table name of the keys, in the context's default schema.</summary>
    public const string TableName = "data_protection_keys";

    /// <summary>
    /// Adds the <c>data_protection_keys</c> table, in the context's default schema, to the model; call it from
    /// <c>OnModelCreating</c> of the context given to <c>AddPostgresDataProtection</c>, and add a migration.
    /// </summary>
    public static ModelBuilder HasDataProtectionKeys(this ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<DataProtectionKeyRow>(entity =>
        {
            entity.ToTable(TableName);
            entity.HasKey(key => key.Id).HasName("pk_data_protection_keys");
            entity.Property(key => key.Id).HasColumnName("id").UseIdentityByDefaultColumn();
            entity.Property(key => key.FriendlyName).HasColumnName("friendly_name");
            entity.Property(key => key.Xml).HasColumnName("xml");
        });
        return modelBuilder;
    }
}
