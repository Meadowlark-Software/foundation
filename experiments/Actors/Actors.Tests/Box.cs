namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>Counts what is put in it, and publishes that.</summary>
internal sealed partial class Box : IActor<BoxMessage>, IStateful<BoxState>
{
    private readonly string _name;

    public Box(string name)
    {
        _name = name;
    }

    public BoxState State { get; private set; } = new(0);

    private void Handle(Pack pack, IActorContext<BoxMessage> context)
    {
        State = new BoxState(State.Count + pack.Count);
        context.Publish(BoxEvent.Stream, _name, new Packed(pack.Count, pack.Label));
        if (pack.Count == 13)
        {
            throw new InvalidOperationException("Thirteen is not packed.");
        }
    }

    private int Handle(GetPacked request) => State.Count;
}
