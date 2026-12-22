namespace Meadowlark.Foundation.Actors.Nats.Tests;

internal sealed partial class Tally : IActor<TallyMessage>, IStateful<TallyState>
{
    [NotSaved] // So that it outlasts the failure, which puts back the state.
    private bool _tried;

    public TallyState State { get; private set; } = new(0);

    private void Handle(Add add) => State = new TallyState(State.Total + add.Amount);

    private void Handle(AddOnSecondTry add)
    {
        if (!_tried)
        {
            _tried = true;
            throw new InvalidOperationException("The first try fails.");
        }

        State = new TallyState(State.Total + add.Amount);
    }

    private int Handle(GetTotal request) => State.Total;
}
