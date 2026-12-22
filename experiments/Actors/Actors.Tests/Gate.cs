namespace Meadowlark.Foundation.Actors.Tests;

internal sealed partial class Gate : IActor<GateMessage>
{
    private readonly List<IReplyTo<string>> _waiting = [];

    private void Handle(Pass pass, IReplyTo<string> replyTo) => _waiting.Add(replyTo);

    private async ValueTask<int> Handle(Open open)
    {
        await Task.Yield();
        foreach (var replyTo in _waiting)
        {
            replyTo.Reply("passed");
        }

        return _waiting.Count;
    }
}
