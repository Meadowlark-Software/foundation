namespace Meadowlark.Foundation.Actors.Nats.Tests;

/// <summary>Counts the pages that the printer with its key printed.</summary>
internal sealed partial class Meter : IProjection<PrinterEvent, MeterMessage, MeterState>
{
    public MeterState State { get; private set; } = new(0);

    public static IEnumerable<string> KeysOf(PrinterEvent given, EventInfo<string> info) => [info.Key];

    private void Handle(PrinterEvent given) => State = given switch
    {
        Printed printed => new MeterState(State.Pages + printed.Pages),
    };

    private int Handle(GetPages question) => State.Pages;
}
