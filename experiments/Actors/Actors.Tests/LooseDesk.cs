namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>A desk that keeps no state, so its replies go at once.</summary>
internal sealed partial class LooseDesk : IActor<DeskMessage>
{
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

    private static void Handle(AnswerKept answer)
    {
        // Not used.
    }
}
