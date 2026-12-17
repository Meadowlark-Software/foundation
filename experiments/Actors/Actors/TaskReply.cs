namespace Meadowlark.Foundation.Actors;

/// <summary>A reply channel completed through a task.</summary>
internal sealed class TaskReply<TReply> : IReplyTo<TReply>
{
    private readonly TaskCompletionSource<TReply> _reply = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Task<TReply> Task => _reply.Task;

    public void Reply(TReply reply)
    {
        if (!_reply.TrySetResult(reply))
        {
            throw new InvalidOperationException($"A request can be replied to once, but was replied to again with '{reply}'.");
        }
    }
}
