namespace Meadowlark.Foundation.Actors.Testing.Tests;

public sealed record Poured(string From, int Coins);

[EventStream<string>("spout-events")]
public union SpoutEvent(Poured);

public sealed record PourOut(int Coins);

[WireProtocol<string>("spouts")]
public union SpoutMessage(PourOut);

public sealed record SpoutState(int Coins);

public sealed record GetPoured : IQuestion<int>;

[Projection<string>("floors")]
public union FloorMessage(GetPoured);

public sealed record FloorState(int Coins);

public sealed record GetSwept : IQuestion<int>;

[WireProtocol<string>("sweepers")]
public union SweeperMessage(GetSwept);

public sealed record SweeperState(int Swept);

public sealed record GetGauge : IQuestion<GaugeState>;

[Projection<string>("gauges")]
public union GaugeMessage(GetGauge);

public sealed record GaugeState(DateTimeOffset? LastAt, int Times);
