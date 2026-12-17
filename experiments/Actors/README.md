# Actors

An experiment: what a small actor system looks like with C# unions and a source generator.

Typed, in-process actors. An actor's protocol is a C# union of the messages it accepts, its dispatch is generated from
its `Handle` methods, and a failure is handled by the supervision strategy its parent chose.

```csharp
public sealed record Deposit(decimal Amount);
public sealed record GetBalance(IReplyTo<decimal> ReplyTo);
public union AccountMessage(Deposit, GetBalance);

[Actor]
public sealed partial class Account : IActor<AccountMessage>
{
    private decimal _balance;

    private void Handle(Deposit deposit) => _balance += deposit.Amount;

    private void Handle(GetBalance request) => request.ReplyTo.Reply(_balance);
}
```

```csharp
await using var system = new ChannelActorSystem(TimeProvider.System);
var account = system.Spawn("account-42", () => new Account());

account.Tell(new Deposit(10m));
var balance = await account.Ask<decimal>(reply => new GetBalance(reply), TimeSpan.FromSeconds(5), cancellationToken);
```

A case with no handler, or a handler for a type that is not a case, fails the build (`ACT001` to `ACT004`).
Handlers may be `static`.

## Messages

An actor handles one message at a time, in the order they arrived; while a handler awaits, the next message waits.
`Tell` returns `TellOutcome.MailboxFull` when the mailbox holds `SpawnOptions.MailboxCapacity` messages, and
`TellAsync` waits for room instead. A request carries an `IReplyTo<T>`, and `Ask` returns `AskOutcome<T>.TimedOut`
when no reply comes in time.

## Lifecycle and supervision

An actor's `OnSignal` is told when it has `Started`, `Restarted` after a failure, is `Stopping`, and when an actor it
watches has `Terminated`. Children spawned through `IActorContext<T>.Spawn` stop before their parent, and when it
restarts. When a handler throws, the `SupervisionStrategy` in the actor's `SpawnOptions` decides whether it resumes,
restarts with a new instance from its factory, stops, or stops and fails its parent.

## What was learned

- C# unions need no preview setting on the .NET 11 SDK, and Roslyn exposes them: `INamedTypeSymbol.IsUnion` and
  `UnionCaseTypes` give the generator the cases. A union compiles to a struct with a `[Union]` attribute, a
  constructor per case and a `Value`.
- A handler that reads no state trips CA1822, so the generator accepts static handlers.
- An ask that refused a full mailbox outright was wrong: with a timeout already given, it waits for room within it.

## Not done

- Escalation stops the failing child, then fails its parent; the child does not wait for the parent's decision.
- A failure in `OnSignal(Stopping)` only faults the task `StopAsync` and disposal wait on; nothing logs it.
- An ask is not answered early when the actor stops after taking it; it times out.
- No registration with a container, no telemetry, and no test kit.
