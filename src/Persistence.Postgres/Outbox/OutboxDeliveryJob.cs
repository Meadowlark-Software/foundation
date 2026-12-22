using Meadowlark.Foundation.Jobs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.Persistence.Postgres.Outbox;

/// <summary>
/// Provides the scheduled job that delivers <typeparamref name="TContext"/>'s due outbox events, oldest first, and
/// deletes each once handled.
/// </summary>
/// <remarks>
/// A failed event is retried with a growing wait until it has failed <see cref="OutboxSettings.MaxAttempts"/> times; it
/// is then kept as stuck and no longer retried.
/// </remarks>
internal sealed class OutboxDeliveryJob<TContext> : IScheduledJob
    where TContext : DbContext
{
    /// <summary>The maximum length of the error stored on a row; a longer message is truncated.</summary>
    public const int MaxErrorLength = 2000;

    private readonly TContext _context;
    private readonly IEnumerable<IOutboxRoute<TContext>> _routes;
    private readonly OutboxEvents<TContext> _events;
    private readonly OutboxSettings _settings;
    private readonly OutboxTelemetry _telemetry;
    private readonly TimeProvider _time;
    private readonly ILogger<OutboxDeliveryJob<TContext>> _logger;

    public OutboxDeliveryJob(
        TContext context,
        IEnumerable<IOutboxRoute<TContext>> routes,
        OutboxEvents<TContext> events,
        OutboxTelemetry telemetry,
        TimeProvider time,
        ILogger<OutboxDeliveryJob<TContext>> logger)
    {
        _context = context;
        _routes = routes;
        _events = events;
        _settings = events.Settings;
        _telemetry = telemetry;
        _time = time;
        _logger = logger;
    }

    /// <summary>
    /// Gets the wait after the given number of consecutive failures, doubling from <see cref="OutboxSettings.FirstRetry"/>
    /// up to <see cref="OutboxSettings.LongestRetry"/>.
    /// </summary>
    internal static TimeSpan RetryAfter(OutboxSettings settings, int failures)
    {
        var wait = settings.FirstRetry;
        for (var doubling = 1; doubling < failures && wait < settings.LongestRetry; doubling++)
        {
            wait *= 2;
        }

        return wait < settings.LongestRetry ? wait : settings.LongestRetry;
    }

    public async Task<JobPass> RunPassAsync(CancellationToken cancellationToken)
    {
        var now = _time.GetUtcNow();
        var due = await _context.Set<OutboxMessage>()
            .Where(message => message.NextAttemptAt <= now && message.Attempts < _settings.MaxAttempts)
            .OrderBy(message => message.Id)
            .Take(_settings.BatchSize)
            .ToListAsync(cancellationToken);

        var failed = 0;
        foreach (var message in due)
        {
            if (!await TryDeliverAsync(message, cancellationToken))
            {
                failed++;
            }
        }

        var summary = due.Count == 0 ? null : $"{due.Count - failed} delivered, {failed} failed";
        return due.Count == _settings.BatchSize ? JobPass.Again(summary) : JobPass.After(_settings.PollInterval, summary);
    }

    private async Task<bool> TryDeliverAsync(OutboxMessage message, CancellationToken cancellationToken)
    {
        using var trace = _telemetry.Start(_settings.JobName, message.Type);
        try
        {
            await RouteFor(message.Type).DeliverAsync(message.Payload, cancellationToken);
            _context.Remove(message);
            await _context.SaveChangesAsync(cancellationToken);
            _telemetry.Delivered(_settings.JobName, message.Type, _time.GetUtcNow() - message.CreatedAt);
            trace.Delivered();
            return true;
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            // The handler's half-done changes must not be saved with the failure.
            _context.ChangeTracker.Clear();
            _context.Attach(message);
            message.Attempts++;
            message.NextAttemptAt = _time.GetUtcNow() + RetryAfter(_settings, message.Attempts);
            var error = $"{exception.GetType().Name}: {exception.Message}";
            message.LastError = error.Length > MaxErrorLength ? error[..MaxErrorLength] : error;
            await _context.SaveChangesAsync(cancellationToken);
            var stuck = message.Attempts >= _settings.MaxAttempts;
            _telemetry.Failed(_settings.JobName, message.Type, stuck);
            trace.Failed(exception, stuck);
            if (stuck)
            {
                OutboxLog.Stuck(_logger, exception, message.Id, message.Type, message.Attempts);
            }
            else
            {
                OutboxLog.DeliveryFailed(_logger, exception, message.Id, message.Type, message.Attempts, message.NextAttemptAt);
            }

            return false;
        }
    }

    private IOutboxRoute<TContext> RouteFor(string type)
    {
        var eventType = _events.TypeNamed(type)
            ?? throw new InvalidOperationException($"No event type of {typeof(TContext).Name}'s outbox is named {type}.");
        return _routes.FirstOrDefault(route => route.EventType == eventType)
            ?? throw new InvalidOperationException($"No handler is added for {eventType.Name}.");
    }
}
