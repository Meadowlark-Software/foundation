namespace Meadowlark.Foundation.Actors.Tests;

internal sealed partial class Account : IActor<AccountMessage>
{
    private readonly List<decimal> _history = [];
    private readonly IActorNode _node;

    public Account(IActorNode node)
    {
        _node = node;
    }

    private static void Handle(Break it) => throw new InvalidOperationException(it.Reason);

    private static void Handle(Ignore it)
    {
        // Left unanswered, for a test of what the asker then sees.
    }

    private void Handle(Deposit deposit) => _history.Add(deposit.Amount);

    private void Handle(Withdraw withdraw)
    {
        var balance = _history.Sum();
        if (withdraw.Amount > balance)
        {
            withdraw.ReplyTo.Reply(new InsufficientFunds(withdraw.Amount - balance, null));
            return;
        }

        _history.Add(-withdraw.Amount);
        withdraw.ReplyTo.Reply(new Withdrawn(balance - withdraw.Amount));
    }

    private void Handle(GetHistory request) => request.ReplyTo.Reply([.. _history]);

    private void Handle(WithdrawFrom pass) => _node.Get(AccountMessage.Kind, pass.Other).Tell(new Withdraw(pass.Amount, pass.ReplyTo));
}
