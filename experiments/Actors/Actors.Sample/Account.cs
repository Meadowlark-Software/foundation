namespace Meadowlark.Foundation.Actors.Sample;

internal sealed partial class Account : ISavedActor<AccountMessage, AccountState>
{
    private readonly string _name;

    public Account(string name)
    {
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

    private Withdrawal Handle(Transfer transfer, ISavedContext<AccountMessage> context)
    {
        var withdrawal = Handle(new Withdraw(transfer.Amount));
        if (withdrawal is Withdrawn)
        {
            context.To(AccountMessage.Kind, transfer.To).Deposit(transfer.Amount);
        }

        return withdrawal;
    }
}
