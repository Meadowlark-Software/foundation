namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>Asks another peer, which may be asking it.</summary>
internal sealed partial class Peer : IActor<PeerMessage>
{
    private readonly int _score;

    public Peer(int score)
    {
        _score = score;
    }

    private int Handle(GetScore request) => _score;

    private static void Handle(AddScoreOf add, IReplyTo<int> replyTo, IActorContext<PeerMessage> context) =>
        context.Run(async stopping => await add.Other.GetScoreAsync(stopping), score => new ScoreCame(score, replyTo));

    [MayWait]
    private async ValueTask<int> Handle(WaitForScoreOf wait, IActorContext<PeerMessage> context)
    {
        await Task.Run(() => wait.Both.SignalAndWait(context.Stopping), context.Stopping);
        return await wait.Other.GetScoreAsync(context.Stopping) is AskOutcome<int>.Replied other ? _score + other.Value : -1;
    }

    private void Handle(ScoreCame came) => came.Asker.Reply(_score + came.Score.Require());
}
