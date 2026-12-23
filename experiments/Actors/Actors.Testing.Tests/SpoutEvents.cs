namespace Meadowlark.Foundation.Actors.Testing.Tests;

public sealed record Poured(string From, int Coins);

[EventStream<string>("spout-events")]
public union SpoutEvent(Poured);

public sealed record PourOut(int Coins);

[WireProtocol<string>("spouts")]
public union SpoutMessage(PourOut);

public sealed record SpoutState(int Coins);

public sealed record GetPoured : IQuestion<int>;

[WireProtocol<string>("floors")]
public union FloorMessage(SpoutEvent, GetPoured);

public sealed record FloorState(int Coins);

[WireProtocol<string>("sweepers")]
public union SweeperMessage(SpoutEvent);

public sealed record SweeperState(int Swept);

public sealed record GetGauge : IQuestion<GaugeState>;

[WireProtocol<string>("gauges")]
public union GaugeMessage(SpoutEvent, GetGauge);

public sealed record GaugeState(DateTimeOffset? LastAt, int Times);
