namespace Meadowlark.Foundation.Actors.Tests;

public sealed record AccountId(int Number);

public sealed record Deposit(decimal Amount);

public sealed record Withdraw(decimal Amount) : IRequest<Withdrawal>;

public sealed record GetHistory : IQuestion<IReadOnlyList<decimal>>;

/// <summary>Has the account pass the question on to another, which replies to the asker itself.</summary>
public sealed record WithdrawFrom(AccountId Other, decimal Amount) : IRequest<Withdrawal>;

public sealed record Break(string Reason);

/// <summary>Never answered.</summary>
public sealed record Ignore : IRequest<int>;

[WireProtocol<AccountId>("accounts")]
public union AccountMessage(Deposit, Withdraw, GetHistory, WithdrawFrom, Break, Ignore);

public sealed record Withdrawn(decimal Balance);

public sealed record InsufficientFunds(decimal Shortfall, string? Note);

public union Withdrawal(Withdrawn, InsufficientFunds);
