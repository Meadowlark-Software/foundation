using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Meadowlark.Foundation.Persistence.Postgres.Outbox;

/// <summary>
/// Provides the outbox metrics on the <see cref="MeterName"/> meter: deliveries by outbox, event, and outcome, and how
/// long each event waited from being saved to being delivered.
/// </summary>
internal sealed class OutboxMetrics
{
    /// <summary>The meter's name.</summary>
    public const string MeterName = "Meadowlark.Foundation.Persistence.Postgres";

    private readonly Counter<long> _deliveries;
    private readonly Histogram<double> _wait;

    /// <param name="meters">The host's meter factory, or <see langword="null"/> to create a meter directly, as in a bare container.</param>
    public OutboxMetrics(IMeterFactory? meters = null)
    {
        var meter = meters?.Create(MeterName) ?? new Meter(MeterName);
        _deliveries = meter.CreateCounter<long>(
            "meadowlark.outbox.deliveries", "{event}", "Deliveries of outbox events, by outbox, event and outcome: delivered, failed or stuck.");
        _wait = meter.CreateHistogram<double>(
            "meadowlark.outbox.delivery.wait", "s", "How long each outbox event waited from being saved to being delivered.");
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

    private static TagList Tags(string outbox, string type, string outcome) =>
        new() { { "outbox", outbox }, { "event", type }, { "outcome", outcome } };
}
