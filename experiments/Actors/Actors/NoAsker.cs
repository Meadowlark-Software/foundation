namespace Meadowlark.Foundation.Actors;

/// <summary>The reply channel of a request nobody waits on, as it was told or sent rather than asked.</summary>
internal sealed class NoAsker<TReply> : IReplyTo<TReply>
{
    public void Reply(TReply reply)
    {
        // Nobody asked.
    }
}
