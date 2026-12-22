namespace Meadowlark.Foundation.Actors.Sample;

internal sealed record Deposit(decimal Amount);

internal sealed record Withdraw(decimal Amount, IReplyTo<Withdrawal> ReplyTo);

internal sealed record GetBalance(IReplyTo<Balance> ReplyTo);

internal sealed record AccountState(decimal Balance);

[WireProtocol("accounts")]
internal union AccountMessage(Deposit, Withdraw, GetBalance);

internal sealed record Withdrawn(decimal Left);

internal sealed record InsufficientFunds(decimal Shortfall);

internal union Withdrawal(Withdrawn, InsufficientFunds);

/// <param name="HeldBy">The node that answered, to show where the account lives.</param>
internal sealed record Balance(decimal Amount, string HeldBy);
