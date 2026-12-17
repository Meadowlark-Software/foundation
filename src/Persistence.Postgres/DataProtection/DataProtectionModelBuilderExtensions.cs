using Microsoft.EntityFrameworkCore;

namespace Meadowlark.Foundation.Persistence.Postgres.DataProtection;

// Static because extension methods must be.

/// <summary>Provides extension methods that add the data protection keys table to a context's model.</summary>
public static class DataProtectionModelBuilderExtensions
{
    /// <summary>The name of the keys table, in the context's default schema.</summary>
    public const string TableName = "data_protection_keys";

    /// <summary>Adds the <c>data_protection_keys</c> table to the model, in the context's default schema.</summary>
    /// <param name="modelBuilder">The model builder of the context passed to <c>AddPostgresDataProtection</c>.</param>
    /// <returns>The same model builder, so calls can be chained.</returns>
    /// <remarks>Call it from <c>OnModelCreating</c>, then add a migration.</remarks>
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
