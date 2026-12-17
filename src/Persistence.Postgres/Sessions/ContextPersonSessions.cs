using Microsoft.EntityFrameworkCore;

namespace Meadowlark.Foundation.Persistence.Postgres.Sessions;

/// <summary>Provides an <see cref="IPersonSessions"/> that deletes a person's rows from <typeparamref name="TContext"/>'s sessions table.</summary>
internal sealed class ContextPersonSessions<TContext> : IPersonSessions
    where TContext : DbContext
{
    private readonly TContext _context;

    public ContextPersonSessions(TContext context)
    {
        _context = context;
    }

    public Task<int> EndAllAsync(string person, CancellationToken cancellationToken) =>
        _context.Set<SessionRow>().Where(session => session.Person == person).ExecuteDeleteAsync(cancellationToken);
}
