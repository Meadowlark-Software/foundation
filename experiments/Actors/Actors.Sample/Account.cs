namespace Meadowlark.Foundation.Actors.Sample;

internal sealed partial class Account : IActor<AccountMessage>, IStateful<AccountState>
{
    private readonly IActorNode _node;
    private readonly string _name;

    public Account(IActorNode node, string name)
    {
        _node = node;
        _name = name;
    }

    public AccountState State { get; private set; } = new(0m);

    private void Handle(Deposit deposit) => State = new AccountState(State.Balance + deposit.Amount);

    private Balance Handle(GetBalance request) => new(State.Balance, _name);

    private Withdrawal Handle(Withdraw withdraw)
    {
        if (withdraw.Amount > State.Balance)
        {
            return new InsufficientFunds(withdraw.Amount - State.Balance);
        }

        State = new AccountState(State.Balance - withdraw.Amount);
        return new Withdrawn(State.Balance);
    }

    private Withdrawal Handle(Transfer transfer, IActorContext<AccountMessage> context)
    {
        var withdrawal = Handle(new Withdraw(transfer.Amount));
        if (withdrawal is Withdrawn)
        {
            context.Send(_node.Get(AccountMessage.Kind, transfer.To), new Deposit(transfer.Amount));
        }

        return withdrawal;
    }
}
