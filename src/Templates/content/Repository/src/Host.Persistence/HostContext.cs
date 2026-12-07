using Meadowlark.Foundation.Persistence.Postgres.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace Meadowlark.Starling.Host.Persistence;

// What the API keeps that belongs to no slice, so a slice can be removed without losing it.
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
    }
}
