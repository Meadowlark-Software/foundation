namespace Meadowlark.Foundation.Actors.Tests;

internal sealed partial class Vault : IActor<VaultMessage>, IStateful<VaultState>
{
    private readonly IActorNode _node;

    public Vault(IActorNode node)
    {
        _node = node;
    }

    public VaultState State { get; private set; } = new([]);

    private void Handle(Fill fill) => State = new VaultState([.. State.Received, fill.Coins]);

    private void Handle(Move move, IActorContext<VaultMessage> context)
    {
        State = new VaultState([.. State.Received, -move.Coins]);
        context.Send(_node.Get(VaultMessage.Kind, move.To), new Fill(move.Coins));
        if (move.ThenFail)
        {
            throw new InvalidOperationException("Failed after sending.");
        }
    }

    private void Handle(GetReceived request) => request.ReplyTo.Reply(State.Received);
}
