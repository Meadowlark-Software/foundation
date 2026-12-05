using Meadowlark.Foundation.Hosting;
using Microsoft.EntityFrameworkCore;

namespace Meadowlark.Foundation.Persistence.Postgres.Sessions;

/// <summary>
/// Removes the sessions of <typeparamref name="TContext"/> that have lapsed, once an hour. A lapsed session is refused
/// whether or not its row is still there, so the sweep only keeps the table small.
/// </summary>
internal sealed class SessionSweeperJob<TContext> : IScheduledJob
    where TContext : DbContext
{
    public static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    private readonly TContext _context;
    private readonly TimeProvider _time;

    public SessionSweeperJob(TContext context, TimeProvider time)
    {
        _context = context;
        _time = time;
    }

    public async Task<JobPass> RunPassAsync(CancellationToken cancellationToken)
    {
        var now = _time.GetUtcNow();
        var removed = await _context.Set<SessionRow>().Where(session => session.ExpiresAt <= now).ExecuteDeleteAsync(cancellationToken);
        return JobPass.After(Interval, removed == 0 ? null : $"{removed} lapsed sessions removed");
    }
}
