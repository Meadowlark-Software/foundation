namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>Something was put into a box.</summary>
/// <param name="Label">What the count is also kept by, or none if it is for nobody. "poison" cannot be counted.</param>
public sealed record Packed(int Count, string? Label);

/// <summary>A box was emptied.</summary>
public sealed record Emptied(int Count, string? Label);

[EventStream<string>("box-events")]
public union BoxEvent(Packed, Emptied);

/// <summary>Has a box pack something, or fail after that if it is 13.</summary>
public sealed record Pack(int Count, string? Label);

public sealed record GetPacked : IQuestion<int>;

[WireProtocol<string>("boxes")]
public union BoxMessage(Pack, GetPacked);

[WireProtocol<int>("strangers")]
public union StrangerMessage(Pack);

public sealed record BoxState(int Count);

public sealed record GetSum : IQuestion<int>;

[WireProtocol<string>("labels")]
public union LabelMessage(BoxEvent, GetSum);

public sealed record LabelState(int Sum, int Events);

public sealed record GetAlarms : IQuestion<int>;

[WireProtocol<string>("alarms")]
public union AlarmMessage(BoxEvent, GetAlarms);

public sealed record AlarmState(int Alarms);

[WireProtocol<string>("bells")]
public union BellMessage(BoxEvent);

public sealed record GetDay : IQuestion<DayState>;

[WireProtocol<string>("days")]
public union DayMessage(BoxEvent, GetDay);

public sealed record DayState(int Sum, string? LastBox, DateTimeOffset? LastAt);
