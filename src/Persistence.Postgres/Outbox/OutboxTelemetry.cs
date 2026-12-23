using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Meadowlark.Foundation.Persistence.Postgres.Outbox;

/// <summary>
/// Provides the outbox's metrics and traces, on the meter and the activity source named <see cref="Name"/>.
/// </summary>
/// <remarks>
/// The metrics count deliveries by outbox, event, and outcome, and record how long each event waited from being saved to
/// being delivered. Each delivery is a span.
/// </remarks>
internal sealed class OutboxTelemetry : IDisposable
{
    /// <summary>The name of the meter and of the activity source.</summary>
    public const string Name = "Meadowlark.Foundation.Persistence.Postgres";

    private readonly Counter<long> _deliveries;
    private readonly Histogram<double> _wait;

    /// <param name="meters">The host's meter factory, or <see langword="null"/> to create a meter directly, as in a bare container.</param>
    public OutboxTelemetry(IMeterFactory? meters = null)
    {
        var meter = meters?.Create(Name) ?? new Meter(Name);
        _deliveries = meter.CreateCounter<long>(
            "meadowlark.outbox.deliveries", "{event}", "Deliveries of outbox events, by outbox, event, and outcome: delivered, failed, or stuck.");
        _wait = meter.CreateHistogram<double>(
            "meadowlark.outbox.delivery.wait", "s", "How long each outbox event waited from being saved to being delivered.");
    }

    /// <summary>Gets the activity source.</summary>
    public ActivitySource Source { get; } = new(Name);

    /// <summary>
    /// Starts the span of a delivery of an event named <paramref name="type"/> from <paramref name="outbox"/>, which ends
    /// when it is disposed.
    /// </summary>
    public OutboxTrace Start(string outbox, string type)
    {
        var activity = Source.StartActivity($"deliver {type}");
        activity?.SetTag("outbox", outbox).SetTag("event", type);
        return new OutboxTrace(activity);
    }

    /// <summary>Records a successful delivery of an event named <paramref name="type"/> from <paramref name="outbox"/>.</summary>
    public void Delivered(string outbox, string type, TimeSpan waited)
    {
        var tags = Tags(outbox, type, "delivered");
        _deliveries.Add(1, tags);
        _wait.Record(waited.TotalSeconds, tags);
    }

    /// <summary>Records a failed delivery, and whether the event is now stuck.</summary>
    public void Failed(string outbox, string type, bool stuck) => _deliveries.Add(1, Tags(outbox, type, stuck ? "stuck" : "failed"));

    public void Dispose() => Source.Dispose();

    private static TagList Tags(string outbox, string type, string outcome) =>
        new() { { "outbox", outbox }, { "event", type }, { "outcome", outcome } };
}
