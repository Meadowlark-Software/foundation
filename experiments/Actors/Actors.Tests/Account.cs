namespace Meadowlark.Foundation.Actors.Tests;

internal sealed partial class Account : IActor<AccountMessage>
{
    [NotSaved]
    private readonly List<decimal> _history = [];
    private readonly IActorNode _node;

    public Account(IActorNode node)
    {
        _node = node;
    }

    private static void Handle(Break it) => throw new InvalidOperationException(it.Reason);

    private static void Handle(Ignore it, IReplyTo<int> replyTo)
    {
        // Left unanswered, for a test of what the asker then sees.
    }

    private void Handle(Deposit deposit) => _history.Add(deposit.Amount);

    private Withdrawal Handle(Withdraw withdraw)
    {
        var balance = _history.Sum();
        if (withdraw.Amount > balance)
        {
            return new InsufficientFunds(withdraw.Amount - balance, null);
        }

        _history.Add(-withdraw.Amount);
        return new Withdrawn(balance - withdraw.Amount);
    }

    private IReadOnlyList<decimal> Handle(GetHistory request) => [.. _history];

    private void Handle(WithdrawFrom pass, IReplyTo<Withdrawal> replyTo) =>
        _node.Get(AccountMessage.Kind, pass.Other).ForwardWithdraw(pass.Amount, replyTo);
}
