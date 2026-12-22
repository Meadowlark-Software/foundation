namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>A desk that keeps no state, so its replies go at once.</summary>
internal sealed partial class LooseDesk : IActor<DeskMessage>
{
    private readonly Func<string, IActorRef<DeskMessage>> _find;

    public LooseDesk(Func<string, IActorRef<DeskMessage>> find)
    {
        _find = find;
    }

    private static void Handle(Question question, IReplyTo<string> replyTo)
    {
        if (question.Way is Way.ReplyThenThrow)
        {
            replyTo.Reply("answer");
        }

        throw new InvalidOperationException("The desk always fails.");
    }

    private static void Handle(PassTo pass, IReplyTo<string> replyTo)
    {
        // Not used.
    }

    private void Handle(Relay relay, IReplyTo<string> replyTo, IActorContext<DeskMessage> context)
    {
        context.Run(replyTo, async stopping => "relayed " + (await _find(relay.Other).QuestionAsync(relay.Way, stopping)).Require());
        throw new InvalidOperationException("The desk always fails.");
    }

    private static void Handle(AnswerKept answer)
    {
        // Not used.
    }
}
