using Microsoft.EntityFrameworkCore;

namespace Meadowlark.Foundation.Persistence.Postgres.Outbox;

/// <summary>Adds an outbox table to a context's model.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class OutboxModelBuilderExtensions
{
    /// <summary>Table name of the outbox, in the context's default schema.</summary>
    public const string TableName = "outbox_messages";

    /// <summary>
    /// Adds the <c>outbox_messages</c> table, in the context's default schema, to the model; call it from
    /// <c>OnModelCreating</c> of a context given to <c>AddOutbox</c>, and add a migration.
    /// </summary>
    public static ModelBuilder HasOutbox(this ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<OutboxMessage>(entity =>
        {
            entity.ToTable(TableName);
            entity.HasKey(message => message.Id).HasName("pk_outbox_messages");
            entity.Property(message => message.Id).HasColumnName("id").UseIdentityByDefaultColumn();
            entity.Property(message => message.Type).HasColumnName("type");
            entity.Property(message => message.Payload).HasColumnName("payload").HasColumnType("jsonb");
            entity.Property(message => message.CreatedAt).HasColumnName("created_at");
            entity.Property(message => message.Attempts).HasColumnName("attempts");
            entity.Property(message => message.NextAttemptAt).HasColumnName("next_attempt_at");
            entity.Property(message => message.LastError).HasColumnName("last_error");
            entity.HasIndex(message => message.NextAttemptAt).HasDatabaseName("ix_outbox_messages_next_attempt_at");
        });
        return modelBuilder;
    }
}
