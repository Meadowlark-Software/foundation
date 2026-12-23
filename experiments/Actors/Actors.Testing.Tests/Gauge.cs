namespace Meadowlark.Foundation.Actors.Testing.Tests;

/// <summary>Keeps when a spout was last poured from, neither of which the event says.</summary>
internal sealed partial class Gauge : IActor<GaugeMessage>, IStateful<GaugeState>, IProjection<SpoutEvent, string>
{
    public GaugeState State { get; private set; } = new(null, 0);

    public static IEnumerable<string> KeysOf(SpoutEvent given, EventInfo<string> info) => [info.Key];

    private void Handle(SpoutEvent given, EventInfo<string> info) => State = new GaugeState(info.PublishedAt, State.Times + 1);

    private GaugeState Handle(GetGauge request) => State;
}
