using Microsoft.EntityFrameworkCore;

namespace Meadowlark.Foundation.Persistence.Postgres.Outbox;

/// <summary>The settings one context's outbox was added with, for its delivery job.</summary>
internal sealed record OutboxRegistration<TContext>(OutboxSettings Settings)
    where TContext : DbContext;
