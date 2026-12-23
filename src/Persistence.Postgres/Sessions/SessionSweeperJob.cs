using Meadowlark.Foundation.Jobs;
using Microsoft.EntityFrameworkCore;

namespace Meadowlark.Foundation.Persistence.Postgres.Sessions;

/// <summary>
/// Provides the scheduled job that removes <typeparamref name="TContext"/>'s expired sessions every
/// <see cref="SessionSettings.SweepInterval"/>.
/// </summary>
internal sealed class SessionSweeperJob<TContext> : IScheduledJob
    where TContext : DbContext
{
    private readonly TContext _context;
    private readonly TimeSpan _interval;
    private readonly TimeProvider _time;

    public SessionSweeperJob(TContext context, SessionSettings settings, TimeProvider time)
    {
        _context = context;
        _interval = settings.SweepInterval;
        _time = time;
    }

    public async Task<JobPass> RunPassAsync(CancellationToken cancellationToken)
    {
        var now = _time.GetUtcNow();
        var removed = await _context.Set<SessionRow>().Where(session => session.ExpiresAt <= now).ExecuteDeleteAsync(cancellationToken);
        return JobPass.After(_interval, removed == 0 ? null : $"{removed} expired sessions removed");
    }
}
