namespace Meadowlark.Foundation.Actors.Web.Tests;

/// <summary>Counts visits, but throws at a bad one.</summary>
internal sealed partial class Visits : ISavedActor<VisitsMessage, VisitsState>
{
    public VisitsState State { get; private set; } = new(0);

    private void Handle(Visit visit) => State = visit.IsBad ? throw new InvalidOperationException("Bad visit.") : new VisitsState(State.Count + 1);

    private int Handle(GetVisits question) => State.Count;
}
