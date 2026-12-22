namespace Meadowlark.Foundation.Actors.Sample;

internal sealed partial class Account : IActor<AccountMessage>, IStateful<AccountState>
{
    private readonly string _node;

    public Account(string node)
    {
        _node = node;
    }

    public AccountState State { get; private set; } = new(0m);

    private void Handle(Deposit deposit) => State = new AccountState(State.Balance + deposit.Amount);

    private void Handle(GetBalance request) => request.ReplyTo.Reply(new Balance(State.Balance, _node));

    private void Handle(Withdraw withdraw)
    {
        if (withdraw.Amount > State.Balance)
        {
            withdraw.ReplyTo.Reply(new InsufficientFunds(withdraw.Amount - State.Balance));
            return;
        }

        State = new AccountState(State.Balance - withdraw.Amount);
        withdraw.ReplyTo.Reply(new Withdrawn(State.Balance));
    }
}
