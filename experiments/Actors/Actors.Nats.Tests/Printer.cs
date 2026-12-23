namespace Meadowlark.Foundation.Actors.Nats.Tests;

internal sealed partial class Printer : ISavedActor<PrinterMessage, PrinterState>, IPublisher<PrinterEvent>
{
    public PrinterState State { get; private set; } = new(0);

    private void Handle(Print print, ISavedContext<PrinterMessage> context)
    {
        State = new PrinterState(State.Pages + print.Pages);
        context.Publish(new Printed(print.Pages));
    }

    private int Handle(GetPrinted question) => State.Pages;
}
