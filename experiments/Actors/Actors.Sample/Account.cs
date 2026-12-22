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

    private void Handle(GetBalance request) => request.ReplyTo.Reply(new Balance(State.Balance, _name));

    private void Handle(Withdraw withdraw) => TryWithdraw(withdraw.Amount, withdraw.ReplyTo);

    private void Handle(Transfer transfer, IActorContext<AccountMessage> context)
    {
        if (TryWithdraw(transfer.Amount, transfer.ReplyTo))
        {
            context.Send(_node.Get(AccountMessage.Kind, transfer.To), new Deposit(transfer.Amount));
        }
    }

    private bool TryWithdraw(decimal amount, IReplyTo<Withdrawal> replyTo)
    {
        if (amount > State.Balance)
        {
            replyTo.Reply(new InsufficientFunds(amount - State.Balance));
            return false;
        }

        State = new AccountState(State.Balance - amount);
        replyTo.Reply(new Withdrawn(State.Balance));
        return true;
    }
}
