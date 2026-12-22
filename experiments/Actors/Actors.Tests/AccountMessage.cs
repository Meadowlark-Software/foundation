namespace Meadowlark.Foundation.Actors.Tests;

public sealed record Deposit(decimal Amount);

public sealed record Withdraw(decimal Amount, IReplyTo<Withdrawal> ReplyTo);

public sealed record GetHistory(IReplyTo<IReadOnlyList<decimal>> ReplyTo);

/// <summary>Has the account pass the question on to another, which replies to the asker itself.</summary>
public sealed record WithdrawFrom(string Other, decimal Amount, IReplyTo<Withdrawal> ReplyTo);

public sealed record Break(string Reason);

/// <summary>Never answered.</summary>
public sealed record Ignore(IReplyTo<int> ReplyTo);

[WireProtocol("accounts")]
public union AccountMessage(Deposit, Withdraw, GetHistory, WithdrawFrom, Break, Ignore);

public sealed record Withdrawn(decimal Balance);

public sealed record InsufficientFunds(decimal Shortfall, string? Note);

public union Withdrawal(Withdrawn, InsufficientFunds);
