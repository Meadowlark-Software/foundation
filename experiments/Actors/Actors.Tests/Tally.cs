namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>Adds up, at once, slowly or later.</summary>
internal sealed partial class Tally : IActor<TallyMessage>, IStateful<TallyState>
{
    private readonly Func<Task> _slowly;
    private readonly Action<CommandId?> _adding;

    /// <param name="slowly">What <see cref="AddSlowly"/> waits for.</param>
    /// <param name="adding">Told which message each <see cref="Add"/> is.</param>
    public Tally(Func<Task> slowly, Action<CommandId?> adding)
    {
        _slowly = slowly;
        _adding = adding;
    }

    public TallyState State { get; private set; } = new(0);

    private int Handle(Add add, IActorContext<TallyMessage> context)
    {
        State = new TallyState(State.Total + add.Count);
        _adding(context.Command);
        return add.Count == 13 ? throw new InvalidOperationException("Thirteen is not added.") : State.Total;
    }

    private async ValueTask Handle(AddSlowly add)
    {
        await _slowly();
        State = new TallyState(State.Total + 1);
    }

    private int Handle(GetTally request) => State.Total;

    private static void Handle(AddIn later, IActorContext<TallyMessage> context)
    {
        context.Remind(new Add(later.Count), TimeSpan.FromMinutes(later.Minutes));
        if (later.ThenFail)
        {
            throw new InvalidOperationException("Failed after asking to be reminded.");
        }
    }

    private static void Handle(DoNotAdd not, IActorContext<TallyMessage> context) => context.CancelReminder(new Add(not.Count));
}
