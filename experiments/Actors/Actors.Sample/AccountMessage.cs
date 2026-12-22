namespace Meadowlark.Foundation.Actors.Sample;

/// <param name="Name">Whose account it is.</param>
internal sealed record AccountId(string Name);

internal sealed record Deposit(decimal Amount);

internal sealed record Withdraw(decimal Amount) : IRequest<Withdrawal>;

/// <summary>Withdraws, and has the other account handle a deposit exactly once, whatever crashes.</summary>
internal sealed record Transfer(AccountId To, decimal Amount) : IRequest<Withdrawal>;

internal sealed record GetBalance : IQuestion<Balance>;

internal sealed record AccountState(decimal Balance);

[WireProtocol<AccountId>("accounts")]
internal union AccountMessage(Deposit, Withdraw, Transfer, GetBalance);

internal sealed record Withdrawn(decimal Left);

internal sealed record InsufficientFunds(decimal Shortfall);

internal union Withdrawal(Withdrawn, InsufficientFunds);

/// <param name="HeldBy">The node that answered, to show where the account lives.</param>
internal sealed record Balance(decimal Amount, string HeldBy);
