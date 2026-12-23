namespace Meadowlark.Foundation.Actors.Nats.Tests;

public sealed record Print(int Pages);

public sealed record GetPrinted : IQuestion<int>;

[WireProtocol<string>("printers")]
public union PrinterMessage(Print, GetPrinted);

public sealed record PrinterState(int Pages);

public sealed record Printed(int Pages);

[EventStream<string>("printer-events")]
public union PrinterEvent(Printed);

public sealed record GetPages : IQuestion<int>;

[Projection<string>("meters")]
public union MeterMessage(GetPages);

public sealed record MeterState(int Pages);
