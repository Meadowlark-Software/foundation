namespace Meadowlark.Foundation.Actors.Tests;

internal sealed partial class Vault : ISavedActor<VaultMessage, VaultState>
{
    public VaultState State { get; private set; } = new([]);

    private void Handle(Fill fill) => State = new VaultState([.. State.Received, fill.Coins]);

    private void Handle(Move move, ISavedContext<VaultMessage> context)
    {
        State = new VaultState([.. State.Received, -move.Coins]);
        context.To(VaultMessage.Kind, move.To).Fill(move.Coins);
        if (move.ThenFail)
        {
            throw new InvalidOperationException("Failed after sending.");
        }
    }

    private IReadOnlyList<int> Handle(GetReceived request) => State.Received;
}
