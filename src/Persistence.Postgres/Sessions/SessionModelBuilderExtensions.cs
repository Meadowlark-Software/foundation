using Microsoft.EntityFrameworkCore;

namespace Meadowlark.Foundation.Persistence.Postgres.Sessions;

/// <summary>Adds a table of signed-in sessions to a context's model.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class SessionModelBuilderExtensions
{
    /// <summary>Table name of the sessions, in the context's default schema.</summary>
    public const string TableName = "sessions";

    /// <summary>
    /// Adds the <c>sessions</c> table, in the context's default schema, to the model; call it from
    /// <c>OnModelCreating</c> of the context given to <c>AddPostgresSessions</c>, and add a migration.
    /// </summary>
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
