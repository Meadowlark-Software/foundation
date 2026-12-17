using Microsoft.EntityFrameworkCore;

namespace Meadowlark.Foundation.Persistence.Postgres.Sessions;

// Static because extension methods must be.

/// <summary>Provides extension methods that add the sessions table to a context's model.</summary>
public static class SessionModelBuilderExtensions
{
    /// <summary>The name of the sessions table, in the context's default schema.</summary>
    public const string TableName = "sessions";

    /// <summary>Adds the <c>sessions</c> table to the model, in the context's default schema.</summary>
    /// <param name="modelBuilder">The model builder of the context passed to <c>AddPostgresSessions</c>.</param>
    /// <returns>The same model builder, so calls can be chained.</returns>
    /// <remarks>Call it from <c>OnModelCreating</c>, then add a migration.</remarks>
    public static ModelBuilder HasSessions(this ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<SessionRow>(entity =>
        {
            entity.ToTable(TableName);
            entity.HasKey(session => session.Key).HasName("pk_sessions");
            entity.Property(session => session.Key).HasColumnName("key");
            entity.Property(session => session.Person).HasColumnName("person");
            entity.Property(session => session.Ticket).HasColumnName("ticket");
            entity.Property(session => session.ExpiresAt).HasColumnName("expires_at");
            entity.HasIndex(session => session.Person).HasDatabaseName("ix_sessions_person");
            entity.HasIndex(session => session.ExpiresAt).HasDatabaseName("ix_sessions_expires_at");
        });
        return modelBuilder;
    }
}
