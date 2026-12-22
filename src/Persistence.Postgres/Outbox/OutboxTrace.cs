using System.Diagnostics;

namespace Meadowlark.Foundation.Persistence.Postgres.Outbox;

/// <summary>Represents the span of one delivery of an outbox event.</summary>
internal sealed class OutboxTrace : IDisposable
{
    // Null when nothing listens to the source.
    private readonly Activity? _activity;

    public OutboxTrace(Activity? activity)
    {
        _activity = activity;
    }

    /// <summary>Records a successful delivery.</summary>
    public void Delivered() => _activity?.SetTag("outcome", "delivered");

    /// <summary>Records a failed delivery, and whether the event is now stuck.</summary>
    public void Failed(Exception exception, bool stuck) =>
        _activity?.SetTag("outcome", stuck ? "stuck" : "failed").SetStatus(ActivityStatusCode.Error, exception.Message).AddException(exception);

    public void Dispose() => _activity?.Dispose();
}
