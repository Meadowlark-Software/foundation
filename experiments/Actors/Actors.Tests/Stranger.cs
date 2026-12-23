namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>Publishes about boxes, though its own key is a number, as only code that turns the build's error off can.</summary>
internal sealed partial class Stranger : IActor<StrangerMessage>, IStateful<BoxState>
{
    public BoxState State { get; private set; } = new(0);

#pragma warning disable ACT019 // It is what this actor is for.
    private void Handle(Pack pack, IActorContext<StrangerMessage> context) => context.Publish(BoxEvent.Stream, new Packed(State.Count + pack.Count, pack.Label));
#pragma warning restore ACT019
}
