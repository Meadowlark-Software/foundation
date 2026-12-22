namespace Meadowlark.Foundation.Actors.Sample;

internal sealed partial class Account : IActor<AccountMessage>
{
    private readonly string _node;
    private decimal _balance;

    public Account(string node)
    {
        _node = node;
    }

    private void Handle(Deposit deposit) => _balance += deposit.Amount;

    private void Handle(GetBalance request) => request.ReplyTo.Reply(new Balance(_balance, _node));

    private void Handle(Withdraw withdraw)
    {
        if (withdraw.Amount > _balance)
        {
            withdraw.ReplyTo.Reply(new InsufficientFunds(withdraw.Amount - _balance));
            return;
        }

        _balance -= withdraw.Amount;
        withdraw.ReplyTo.Reply(new Withdrawn(_balance));
    }
}
