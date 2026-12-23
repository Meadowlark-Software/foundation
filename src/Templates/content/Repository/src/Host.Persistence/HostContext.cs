using Meadowlark.Foundation.Persistence.Postgres.DataProtection;
using Meadowlark.Foundation.Persistence.Postgres.Sessions;
using Microsoft.EntityFrameworkCore;

namespace Meadowlark.Starling.Host.Persistence;

// Holds the data protection keys and the sessions, which belong to no slice, so removing a slice does not lose them.
internal sealed class HostContext : DbContext
{
    public const string Schema = "host";

    public HostContext(DbContextOptions<HostContext> options)
        : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.HasDataProtectionKeys();
        modelBuilder.HasSessions();
    }
}
