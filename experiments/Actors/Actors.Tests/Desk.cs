namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>Answers questions in each way an actor can, or fails to.</summary>
internal sealed partial class Desk : ISavedActor<DeskMessage, DeskState>
{
    [NotSaved]
    private readonly List<IReplyTo<string>> _kept = [];
    private readonly Func<string, IActorRef<DeskMessage>> _find;
    private readonly Task _wait;

    public Desk(Func<string, IActorRef<DeskMessage>> find, Task wait)
    {
        _find = find;
        _wait = wait;
    }

    public DeskState State { get; private set; } = new(0);

    private async ValueTask Handle(Question question, IReplyTo<string> replyTo)
    {
        State = new DeskState(State.Questions + 1);
        if (question.Way is Way.Reply or Way.ReplyThenThrow)
        {
            replyTo.Reply("answer");
        }

        if (question.Way is Way.Keep or Way.KeepThenThrow)
        {
            _kept.Add(replyTo);
        }

        if (question.Way is Way.WaitThenStop)
        {
            await _wait;
            throw new TimeoutException("The desk closes.");
        }

        ThrowIf(question.Way is Way.Throw or Way.ReplyThenThrow or Way.KeepThenThrow);
    }

    private void Handle(PassTo pass, IReplyTo<string> replyTo)
    {
        _find(pass.Other).ForwardQuestion(pass.Way, replyTo);
        ThrowIf(pass.ThenThrow);
    }

    private void Handle(Relay relay, IReplyTo<string> replyTo, ISavedContext<DeskMessage> context)
    {
#pragma warning disable ACT015 // What the other desk counts may stand: this is to test which failures an asker hears of.
        context.Run(replyTo, async stopping => "relayed " + (await _find(relay.Other).QuestionAsync(relay.Way, stopping)).Require());
#pragma warning restore ACT015
        ThrowIf(relay.ThenThrow);
    }

    private void Handle(AnswerKept answer, ISavedContext<DeskMessage> context)
    {
        foreach (var replyTo in _kept)
        {
            if (answer.Beside)
            {
                context.Run(replyTo, _ => Task.FromResult("late answer"));
            }
            else
            {
                replyTo.Reply("late answer");
            }
        }

        _kept.Clear();
        ThrowIf(answer.ThenThrow);
    }

    private static void ThrowIf(bool isAsked)
    {
        if (isAsked)
        {
            throw new InvalidOperationException("The desk was asked to fail.");
        }
    }
}
