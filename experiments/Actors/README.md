# Actors

An experiment: what a small actor system looks like with C# unions, a source generator and no reflection.

An actor's protocol is a C# union of the messages it accepts. A generator writes its dispatch from its `Handle`
methods, a method per message on its address, and the JSON its messages cross between processes as.

```csharp
public sealed record Deposit(decimal Amount);
public sealed record GetBalance : IQuestion<decimal>;

public sealed record AccountId(string Name);

[WireProtocol<AccountId>("accounts")] // Only for actors that other processes use: their kind, and the type of its keys.
public union AccountMessage(Deposit, GetBalance);

public sealed record AccountState(decimal Balance);

public sealed partial class Account : ISavedActor<AccountMessage, AccountState>
{
    public AccountState State { get; private set; } = new(0m);

    private void Handle(Deposit deposit) => State = new AccountState(State.Balance + deposit.Amount);

    private decimal Handle(GetBalance request) => State.Balance;
}
```

A node serves the kind, and any process that has a node finds an account by its key:

```csharp
await using var node = new ActorNode(
    new ActorNodeOptions
    {
        Name = "bank-1",
        ActorFailed = (actor, error) => logger.LogError(error, "{Actor} failed", actor),
    },
    NatsActors.On(nats, "bank"),
    TimeProvider.System);
node.Serve(AccountMessage.Kind, id => new Account());
await node.StartAsync(cancellationToken);

var account = node.Get(AccountMessage.Kind, new AccountId("42"));
(await account.DepositAsync(10m, cancellationToken)).Require();
var balance = (await account.GetBalanceAsync(cancellationToken)).Require();
```

`DepositAsync` waits until the deposit is handled and saved. The other calls are longer, and say what they give up or
add, such as `account.Tell(new Deposit(10m))`, which may lose it.

## Which actor to write

What a class implements says what it is for, and its context has only what is safe there. The rest does not compile:

| Role | Interface | For | Its handlers may |
|---|---|---|---|
| Saved actor | `ISavedActor<TMessage, TState>` | One thing that has a state and rules, such as an order | Send, publish, remind, reply later, and give work to `Run` |
| Projection | `IProjection<TEvent, TMessage, TState>` | A view worked out from [events](#events) | Change its state, and answer questions |
| Reaction | `IReaction<TEvent>`, alone or on a saved actor | Something to do whenever an event happens | What a saved actor may |
| Worker | `IActor<TMessage>` | What is in memory only, such as a cache or a connection | Tell, schedule, spawn, watch, stop, and give work to `Run` |

What is in `State` is [saved](#saved-state). Anything else that an actor remembers is gone after a failure, a stop or a
move.

Only a worker can run without a node, in one process and under a name:

```csharp
await using var system = new ChannelActorSystem(
    TimeProvider.System,
    actorFailed: (actor, error) => logger.LogError(error, "{Actor} failed", actor));
var rates = system.Spawn("rates", () => new Rates(http));
```

`actorFailed` must be given, as it is the only place that hears of [every failure](#lifecycle-and-supervision). A node
throws at `Serve` if the actor needs an event log that it was not given, and at the first send if it was not started.

`NatsActors.On` gives what all the nodes of one application share: the way between them, the bucket of their states,
and the log of their events. Applications of other names share nothing. Give it `mostBytes` where the server's space is
limited, as some hosted servers require: the bucket and each stream may then take that much, and refuse more when full.
Another store or transport is given as an `ActorBackend`.

No two processes that run at once may have one `Name`, or the later takes it from the earlier. During a deployment the
old version still runs as the new one starts, so take the name from the container, as from its `HOSTNAME`.

What only asks and tells actors, such as an endpoint, needs no node: `IActors` has both `Get` methods.

A key is a record of one `string`, `Guid`, `int` or `long`, or one of those itself. With a record, another kind's key,
or any other text at hand, does not compile. `Kind.EncodeKey` and `DecodeKey` give the text it has in paths, the store
and subjects. Each key has one such text, so `042` is refused where `42` is meant, instead of being a second actor.

A case with no handler, a request whose handler does not return its reply, a handler for a type that is not a case, one
that nobody could wait for as it is `async void`, an `OnSignal` that would never be called, and a message or state that
would not cross or be saved whole all fail the build (`ACT001` to `ACT006`). A class that writes its own
`Receive` is left alone.

Some mistakes compile, and lose data or stall only when something crashes or is busy. These fail the build too. For an
actor that keeps its state, most catch only one that was given a node or an address to use directly, as its context has
no way to make them:

| Rule | Mistake | Instead |
|---|---|---|
| `ACT008` | A field or property that can change, but is not in the actor's `State`, in an actor that keeps one or is found by key | Move it into `State`, or mark it `[NotSaved]` |
| `ACT009` | Work given to `context.Run` that uses the actor, itself or through a method it calls, while its handlers run at the same time | Copy what it needs to a local first. Fields that never change, such as a client, are fine |
| `ACT012` | An actor that waits for another, by an ask, a delivery, `TellAsync`, or following it: if that one waits for it too, both stall until a timeout | Ask in work given to `context.Run`, which can also send the reply, or forward the request. Mark the method `[MayWait]` if the other never waits for this one, such as a child that waits for nobody |
| `ACT013` | `State = State with { Free = Release() }`, where `Release` sets `State` too: the old state was read first, so what `Release` did is overwritten | Call it first, and keep what it returns in a local |
| `ACT014` | The handler of an `IQuestion` that sets a field or property of the actor, tells another anything, publishes, stops, or sets a reminder or timer | Make it an `IRequest`, or mark a cache `[NotSaved]` |
| `ACT015` | An actor that keeps its state asks another an `IRequest`, or waits for it to handle a message: what that did stands, though the asker then fails and forgets it | `context.To`, or make the message an `IQuestion` if it only reads |
| `ACT016` | An actor sends an `IRequest`, but has no `HandleReply` for it, so nobody would notice a refusal | Declare it, empty if the reply does not matter |
| `ACT017` | A handler that, in one call, changes `State` and gives work to `Run`: a crash loses the work, and the state waits for it | Send a message to an actor that does the work in its handler, or have `OnSignal` run again what the state still waits for. Mark the method `[MayLose]` if the state does not wait for it |
| `ACT018` | A projection that has a message other than a question, takes a context, or uses the time, a random value, or a service: working it out again would lose that, do it twice, or come out otherwise. Or a reader whose events are also a case of its protocol, of one event in place of the stream's union, or with a `KeysOf` that is missing or wrong | Publish what it needs as an event, take an `EventInfo` for when it was published, or make it a reaction |
| `ACT019` | An actor that publishes events about something other than its own key, or that another class publishes too: events of two actors about one key have no order | Have the one actor whose key it is implement `IPublisher<TEvent>`, and send it a message |
| `ACT020` | A projection whose code works out its state in another way than when it was recorded: later events count the new way, and those before stay as they were | Serve it under another name too, with `As`, to work it all out again. Then, or if it comes out the same, delete its line in `ActorShapes.txt` |
| `ACT021` | An actor that keeps its state asks a projection, or a reaction, and may change by the answer, which lags behind the events | Ask the actor that publishes them, or mark the method `[MayLag]` if an old answer does no harm |
| `ACT022` | A task that nobody awaits and that uses what the actor may change, or an `async void` method: it goes on after the message counts as handled | Await it, or give it to `context.Run` |
| `ACT023` | An ask, a delivery, `TellAsync` or `CatchUpAsync` whose outcome is ignored, anywhere: none of them throws when it fails | Call `Require()` on it, look at it with a `switch`, or write `_ =` before it if it does not matter |

## In and out of process

`IActorRef<T>` is the same type for both, and its outcomes are those of the harder case, so code that uses an actor
does not change when the actor moves:

- **Who owns a key.** The nodes that serve its kind share the keys out by a hash, and [find each
  other](#nodes-that-come-and-go) in the store. A node given an `IActorPlacement` goes by that instead, which every node
  must have alike. `RendezvousPlacement` is one over a fixed list of nodes, and needs no store. Its actors never move,
  and a node refuses a message for a key that it gives to another.
- **How a message gets there.** To its own node it is passed by reference, with no JSON. To another it goes through the
  generated codec and `IActorTransport`.
- **When an actor starts.** At the first message to its key, on the node that owns it.
- **Where a reply goes.** To an object in one process, and to an address such as `bank-1/17` between them, so an actor
  can pass a request on and a third process answers the first asker.

| Call | In process | To another node |
|---|---|---|
| `DepositAsync(10m)`, for a message with no reply | Waits until it is handled and saved, or its handler fails | The same |
| `DeliverAsync` | The same, and with a `CommandId` it is handled once though it is given again | The same |
| `GetBalanceAsync()`, for a request | `Replied`, `NotAccepted`, `Failed` or `TimedOut` | The same |
| `TellAsync(new Deposit(10m))` | Waits for room in the mailbox | Waits for room there, or returns `Unreachable` |
| `Tell(new Deposit(10m))` | Refused at once if the mailbox is full | At most once: `Accepted` means sent. Losses this node or the owner sees are counted by `actors.messages.dropped` |

Messages from one sender to one actor keep their order. A remote `TellAsync` retries only when told the mailbox was
full, so it does not send twice. `Unreachable` after a node stops answering can still mean the message arrived.

Only primitives, enums, positional records, unions and `IReadOnlyList<T>` cross. An unknown, missing or
repeated property is refused, except that a missing one that may be null is null, so both sides must otherwise have the
same protocol. A union is an object named for its case:
`{"Deposit":{"amount":10}}`.

### Nodes that come and go

No node is given a list of the others. Each says in the store every five seconds that it runs, and what it serves, and
sees who else does:

- **One that starts** takes its share of the actors at once.
- **One with a new build** takes all the actors of the kinds it serves at once, and shares them only with others of that
  build. The old ones pass on what they are asked, until they stop.
- **One that stops in order** gives its own up at once.
- **One that crashes** is taken off about 25 seconds after it was last heard of, and the others take its actors over
  with what these had still to send or be reminded of. If it is started again sooner, nothing moves.

An address looks its actor's node up at each send, so whoever holds one notices nothing but a wait. Until a crashed node
is taken off, its actors are `Unreachable`; what an actor sends waits for them. A plain `Tell` during a move can be
lost, as ever.

For a moment two nodes may each run a copy of an actor. The store refuses the older one's save, so one that keeps its
state is as safe as with one copy. One that does not starts afresh wherever it moves.

A node that serves nothing, such as a client, takes part in the same way.

## Saved state

An `ISavedActor<TMessage, TState>` keeps its state, as the account above does, and its JSON is generated like a
message's. The state is a record whose constructor takes all that it holds. A value it would lose fails the
build.

Its node is given an `INodeStore`, which loads, saves and deletes states, marks actors with work to finish
(`IWorkMarks`) and holds the nodes' claims (`INodeClaims`). `NatsActorStore` is one, and keeps each actor under its path
in a NATS key-value bucket. The state is then:

- **Loaded** before the first message, on whichever node the actor starts.
- **Saved** before anyone is told of a change. A reply waits for the save, so nobody is told of what could be lost.
  While more messages wait, up to 5 ms of them share one save. If it fails, all of them have; if one handler fails, the
  others are saved without it.
- **Put back** to what was last saved when a handler throws, whatever the supervision strategy decides. The replies that
  handler made are dropped, and their askers are told `Failed`.
- **Never overwritten by a second copy.** A save names the revision it changed, and the store refuses it if that is no
  longer the latest. The actor's supervision is given an `ActorStateConflictException`, and the actor loads the newer
  state.

An actor whose state is what it started as again, with no message to send or remember, has its state deleted, at the
latest when it stops. So one that is done, such as an emptied cart, need only set `State` back.

An actor whose state cannot be read stops, leaves it as it is, and `ActorNodeOptions.ActorFailed` is told.

## Changing a state or message

What was saved must still be readable after its record changes, and so must a command or a message still to be sent. The
build keeps the shape of each kind and state in `ActorShapes.txt`, beside the project, one member to a line:

```text
record Bank.AccountState balance: decimal
state Bank.Account: Bank.AccountState
```

A change that can still read the old JSON is recorded by the next build, for the review to show: a new property that may
be null, a new case or enum value, or a record's new name. Any other fails the build (`ACT010`) at the line of the kind
or state it breaks, and deleting that line accepts it. A key's type is recorded too, as a state is found by its key. On
a build server nothing is recorded, and a file that is not up to date fails the build (`ACT011`).

### Upgrading a record

For any other change, keep the record as it was under a name of its own, and say how to make the new one from it:

```csharp
public sealed record AccountStateV1(decimal Balance);

public sealed record AccountState(long Cents) : IUpgradedFrom<AccountStateV1, AccountState>
{
    public static AccountState From(AccountStateV1 old) => new((long)(old.Balance * 100));
}
```

That works for any record in a saved state, an event or a message, however deep. Only the one that changed needs it, not
those that hold it. The JSON then says its version, as `{"$version":2,"cents":500}`, and JSON that says none is of the
first. The next change keeps this one as `AccountStateV2`, which is still upgraded from `AccountStateV1`.

The build compares each version with what was recorded for it, so one that was copied wrong, changed later or removed
fails it too. The error for a change says which record to keep, and under which name. A state is saved in its new form
when its actor next handles a message. Events stay as they were written, and are upgraded each time they are read, so
`From` must always make the same of the same.

Only records are upgraded, not unions: an event or message can be added, but one cannot be renamed or taken away. To
test an upgrade, give the test kit [old JSON](#testing).

A project takes part by importing `Actors.targets`. It checks that new code reads old JSON, not the reverse: a node
still running the old code refuses a property or case it does not know. So once a node has a new build of a kind's code,
[only nodes with that build](#nodes-that-come-and-go) have its actors, and a new version may start while the old one
still runs. To go back to an old version after the new one has saved something that is new does not work: change the
code
so that it reads both, and deploy that.

A build is told by the assemblies of the actor and its messages, and by that of the library. If a state or message has
records of yet another assembly, give the app's version as `ActorNodeOptions.Build`.

## Following an actor

A page that shows what an actor holds wants the answer to a question now, and each time it is another one:

```csharp
await foreach (var balance in account.FollowBalance(cancellationToken))
{
    Show(balance);
}
```

Each `IQuestion` of a kind gets such a method, named without its `Get`. The actor needs nothing for it: it keeps the
question, and answers once its saved state changes and the answer with it. That works for a projection as well, and for
an actor on any node.

- It goes on when the actor stops, moves or fails, and only the token ends it, or the end of the node that follows. An
  actor that does not answer is reported to `ActorFailed`.
- One who is slow gets the latest answer, not each of those between.
- If the actor's node is lost, it takes up to ten seconds more to notice, once another has the actor.
- An actor that is followed is not idle.
- An answer that changes though the actor does not, as with the time of day, is seen within some ten seconds.

## In a web app

`Actors.Web` runs the actors in an ASP.NET app:

```csharp
builder.AddNatsActors("bank", actors => actors.Serve(AccountMessage.Kind, id => new Account()));
builder.AddActorSessions();
```

- **`AddNatsActors`** starts the node before the app takes requests, and stops it after the last. It logs what actors
  throw, names the node after the computer or container, and registers `IActors` for the endpoints. The section `Nats`
  of
  the settings has the server's `Url`, and `Credentials` and `MostBytes` if the server wants them.
- **`AddActorSessions`** keeps the keys that sessions are signed with, and who signed out, in an actor, so both outlast
  a
  restart. The keys are not encrypted: whoever can read the store can sign in as anyone.
- **`LiveUpdates`** sends a page what actors answer, now and whenever it changes, for the browser's `EventSource`:

```csharp
app.MapGet("live/{id}", (string id) =>
    new LiveUpdates().Add("balance", actors.Get(AccountMessage.Kind, new AccountId(id)).FollowBalance));
```

For native AOT, the app's JSON context must have what is followed.

## Messages that must arrive

`Tell` can lose a message, and sends it even if the sender's save then fails. The context of an actor that keeps its
state gives an address that can do neither:

```csharp
private void Handle(Transfer transfer, ISavedContext<AccountMessage> context)
{
    State = new AccountState(State.Balance - transfer.Amount);
    context.To(AccountMessage.Kind, transfer.To).Deposit(transfer.Amount);
}
```

The deposit arrives if, and only if, the handler's own change is saved. The actor needs no node to send, only the kind
and the key.

The message is saved with the sender's state in one write. Its node then delivers it until the receiver has handled it,
waiting up to 30 seconds between attempts, or until a node comes or goes, and has the sender forget it. An actor with
unsent messages is marked in the store, so a node that starts or takes over finds those a crash left without reading
every state.

- Messages from one actor to another are handled in the order they were sent, and once each if the receiver keeps its
  state. Any other receiver may be given one twice.
- A receiver that always fails a message holds up later ones from that sender, but no others. `actors.sends.retried`
  counts the attempts that must be repeated.

If the message is a request, its reply comes back to the sender's `HandleReply`, which takes the request, the reply, and
if it likes the key of the actor that replied and the context:

```csharp
private void HandleReply(Reserve reserve, bool isReserved, Sku sku, ISavedContext<OrderMessage> context)
```

The receiver handles it like any other request and knows nothing of who sent it. The sender forgets the message and
saves what `HandleReply` did in one write, so each reply is handled once, however often either process ends in between.
If `HandleReply` throws, it is given the reply again.

### Replying later

A reply that takes other actors, or days, cannot be returned. The handler keeps who asked in its state instead, and
replies while it handles a later message:

```csharp
private void Handle(WhenDone request, Asker<OrderSummary> asker) =>
    State = State with { Waiting = [.. State.Waiting, asker] };

private void Finish(ISavedContext<OrderMessage> context)
{
    var waiting = State.Waiting;
    State = State with { Waiting = [] };
    foreach (var asker in waiting)
    {
        context.Reply(asker, State.Summary);
    }
}
```

`Waiting` is a list of `Asker<OrderSummary>`, which is saved like the rest of the state, so the actor may stop, crash or
move in between. The reply is sent as `context.To` sends a message: it goes only if the change is saved, and until it
arrives. It works the same for one who asked, on any node, and for an actor that sent the request, whose `HandleReply`
is given it once. One who asked waits only for its own timeout, and while its node runs. To hear of every change, and
not of one end, [follow the actor](#following-an-actor).

A handler that takes an `Asker<T>`, but neither replies nor puts it in the state, fails at once. So does one with an
`IReplyTo<T>` that was sent the request and does not reply, and `Run` with such a request's channel, or forwarding it,
as a crash would lose the reply.

### Reminders

`Remind` gives the actor a message later, such as to give up on an order nobody paid, or to forget one that is done:

```csharp
context.Remind(new Expire(), TimeSpan.FromDays(30));
```

It is saved with the change, so it outlives a crash and moves with the actor, which may stop in the meantime. It is
handled once, and given again if its handler fails. To remind with an equal message again puts it off, and
`CancelReminder` takes it back. A worker has `Schedule` instead, which keeps a timer in memory only.

### Messages that keep failing

A receiver that keeps failing to handle a message holds up those the same sender sent it later, which keeps their order.
After ten tries, about a minute, `ActorNodeOptions.ActorFailed` is told with a `MessageStuckException`, and the tries go
on. So it is with a message to a kind that no node serves.

A kind whose messages do not depend on their order can be served with `SetAsideAfter`: after so many failures the
message is saved beside the actor's state, those after it pass, and it is tried again each time the actor starts, such
as when the node restarts with a fix. A request whose sender handles the reply is never set aside.

Any node can list those that all actors of a kind have set aside, and try one again or drop it:

```csharp
var review = node.SetAside(StockMessage.Kind);
await foreach (var message in review.ListAsync(cancellationToken))
{
    var isHandled = await review.RetryAsync(message, cancellationToken); // Or DropAsync.
}
```

### Outside services

A handler that calls an outside service may call it again, as when a crash comes between the call and the save. Only the
service can tell that it is a repeat, so give it `context.Command`, which is the same each time one message is handled.

### A process that freezes

A node given a store claims its name there, and the last to claim it has it. One that was frozen, such as a virtual
machine that was paused, finds out that another has its name, or its actors, before it sends or handles anything more.
It then stops, and tells `ActorNodeOptions.Replaced`. What it was sending when it froze is too old by then, which a
receiver can tell and refuse, so the clocks of all nodes must agree within ten seconds or so.

## Events

A message tells one actor what to do. An event says what happened, to whoever wants to know, now or later. Which to use:

| You want to | Use |
|---|---|
| Have one actor do something | `context.To` |
| Say that something happened | `Publish`, from an `IPublisher` |
| Show or count what happened | A projection |
| Do something whenever it happens | A reaction |
| Decide something now | The actor that owns the data. A projection lags, so its answer may be old (`ACT021`) |

- Name an event for what happened, in the past tense: `OrderConfirmed`, not `ConfirmOrder`.
- Put all that a reader needs in the event, such as the price at the time. A reader that has to ask gets today's answer,
  and a projection cannot ask at all.
- An event is kept for good and cannot be taken back. To correct one, publish another that says what changed.

A stream keeps its events in order:

```csharp
public sealed record OrderConfirmed(IReadOnlyList<OrderLine> Lines, decimal Total);
public sealed record OrderCancelled(IReadOnlyList<OrderLine> Lines, string Why);

[EventStream<OrderId>("order-events")] // What each event is about.
public union OrderEvent(OrderConfirmed, OrderCancelled);
```

An actor that keeps its state says that it publishes them, and does so while it handles a message:

```csharp
public sealed partial class Order : ISavedActor<OrderMessage, OrderState>, IPublisher<OrderEvent>
{
    private void Handle(Confirm confirm, ISavedContext<OrderMessage> context)
    {
        State = State with { IsConfirmed = true };
        context.Publish(new OrderConfirmed(State.Lines, State.Total));
    }
}
```

The event is about the actor that publishes it, so it is given that actor's key. Only an actor found by an `OrderId` can
publish what is about one, and only one class in a project can publish a stream's events (`ACT019`), which keeps the
events about each order in the order they happened.

As with a message sent, the event is saved with the state and then added to the stream, once. A change that is not saved
publishes nothing, and one that is saved publishes for certain. A stream is not an actor, so sending to one does not
compile, and neither does publishing an event of another stream.

Whoever reads events is an actor too. Its protocol holds only what it is asked, so nobody can tell it an event, and it
says which events it reads:

```csharp
[Projection<Sku>("item-sales")]
public union ItemSalesMessage(GetSales);

public sealed partial class ItemSales : IProjection<OrderEvent, ItemSalesMessage, Sales>
{
    public Sales State { get; private set; } = new(0);

    // Which actors an event is for.
    public static IEnumerable<Sku> KeysOf(OrderEvent given) => given switch
    {
        OrderConfirmed confirmed => confirmed.Lines.Select(line => line.Sku),
        OrderCancelled => [],
    };

    private void Handle(OrderEvent given) => State = given switch { ... }; // The compiler asks for each event.

    private Sales Handle(GetSales request) => State;
}
```

```csharp
node.Serve(ItemSalesMessage.Kind, sku => new ItemSales());
```

A reaction that nobody tells or asks anything needs no protocol, and no state:

```csharp
[Reaction<Sku>("suppliers")]
public sealed partial class Supplier(Sku sku) : IReaction<OrderEvent>
{
    public static IEnumerable<Sku> KeysOf(OrderEvent given) =>
        given is OrderConfirmed confirmed ? confirmed.Lines.Select(line => line.Sku) : [];

    private void Handle(OrderEvent given, ISavedContext context) => context.To(StockMessage.Kind, sku).Restock(1);
}
```

| | Projection | Reaction |
|---|---|---|
| For | A view worked out from events | Something to do when an event happens |
| Starts | At the first event there ever was | At the end of the stream when its kind is first served |
| Must | Come out the same each time it is worked out | |
| May | Change its state, and answer questions | Do what a saved actor may, such as send or publish |

Either handles each event once, whether or not a reaction has a state. The node needs a log for events, which
`NatsActors.On` gives it: `NatsEventLog` keeps each stream in JetStream.

The key and the time of an event need not be in it. `KeysOf` and the handler may each take them after the event, as an
`EventInfo` of what the stream is about:

```csharp
// Sales per day.
public static IEnumerable<string> KeysOf(OrderEvent given, EventInfo<OrderId> info) => [DayOf(info.PublishedAt)];

private void Handle(OrderEvent given, EventInfo<OrderId> info) => State = State with { LastOrder = info.Key };
```

`PublishedAt` is when the order called `Publish`, though the event reached the stream later. It is kept with the event,
so it is the same at each reading.

A projection may be worked out again years later, on another machine. So it takes only its key, and `ACT018` reports one
that uses the time now, a random value or a service: the publisher puts that in the event instead.

A projection lags behind what it is worked out from, mostly by milliseconds. To show someone what they just did, ask it
after the actor that did it:

```csharp
var order = node.Get(OrderMessage.Kind, id);
(await order.PlaceAsync(lines, total, cancellationToken)).Require();
var sales = await node.Get(ItemSalesMessage.Kind, sku).GetSalesAsync(cancellationToken, after: order);
```

The answer then has every event that the order had saved by the time it was asked. If that takes longer than the
question's `timeout`, 5 seconds unless one is given, the outcome is `TimedOut`, and without `after` there is still the
older answer to show. If the projection is [held](#an-event-that-fails) at an event before, the outcome is `Failed`, at
once.

`CatchUpAsync` waits in the same way without a question: for the events of one actor, or for all that is published. Its
outcome is `CaughtUp`, `TimedOut`, `Held` if any key fails to handle an event, or, when no node serves the kind,
`NotServed`. `CountUnreadAsync` says how many events a kind is behind.

To work a projection out again, after a fix or with a new state, serve it under another name beside the old one, and
move the questions over once `CatchUpAsync`, given a `timeout` that is long enough, says `CaughtUp`:

```csharp
node.Serve(ItemSalesMessage.Kind.As("item-sales-2"), sku => new ItemSales());
```

A change to `KeysOf` or `Handle` applies only to events from then on, so it needs that too. The build notices one
(`ACT020`): `ActorShapes.txt` holds a sum of the code that each event goes through. Comments, layout and what answers
questions are no part of it, but a local's new name is, so it sometimes asks about a change that makes no difference.

One of the nodes that serve a kind reads for all of it, a page of up to 256 events at a time. It gives each actor its
events in order, different actors theirs at once, and then saves how far it is. Another node goes on from there if that
one stops.

`ActorShapes.txt` records a stream as it does a kind, so a change that cannot read the old events fails the build
(`ACT010`).

### An event that fails

No event is ever skipped, as a projection would then be wrong with nobody knowing. One that fails is given again until
it is handled:

- `ActorFailed` is told each time, with an `EventFailedException` that says which event it was, and holds what the
  handler threw.
- After three times, its key is held there, which `ActorFailed` is told too. Later events for that key wait, and all
  others are given theirs.
- Once it is handled, as after a node starts with a handler that is mended, the key is given what it missed, in order.
  Nobody has to do anything for that, and it survives a restart.

If more than 100 keys fail, it is not a few events that are wrong, but the handler or something it needs. The kind then
waits until fewer do. It also waits at an event that cannot be read, as nobody can tell who that is for.

An event that is to be ignored needs a handler that ignores it. That is reviewed as any change is, and does the same
when the projection is worked out again.

## Testing

`Actors.Testing` runs actors under conditions that are rare elsewhere, so an ordinary test also finds what an actor
would lose or do twice:

```csharp
await using var test = new ActorTest();
test.Serve(AccountMessage.Kind, id => new Account());

var (a, b) = (new AccountId("a"), new AccountId("b"));
(await test.Get(AccountMessage.Kind, a).TransferAsync(b, 10m, cancellationToken)).Require();
await test.SettleAsync(cancellationToken);

Assert.Equal(10m, (await test.Get(AccountMessage.Kind, b).GetBalanceAsync(cancellationToken)).Require());
```

`ActorTest` is an `IActors` and an `IActorHost` too. So an app's endpoints can be tested with it over HTTP, and the
method
that serves the app's actors serves them in the test as well.

- Each actor has a node of its own, so every message and reply crosses as JSON.
- An actor that keeps its state starts again after each message, unless it has work. What it keeps anywhere else is
  gone.
- Each message that an actor sent, given by a reminder that is due, or given a `CommandId`, is handled again after a
  save that is refused and after one whose answer is lost, and arrives once more when it is done. A handler that charges
  a card then charges it twice.
- The reply to a request that an actor sent is handled again after such saves too, so a `HandleReply` that sends an
  email sends it twice.

This happens the same way each time. `SettleAsync` waits until every message is handled, and throws what any handler
threw. A failure on a message or reply that is tried again, as by a service that is down for a moment, does not count if
it is then handled; it is tried up to ten times, at once, and whatever clock the test has. A test that expects a failure
takes it with `TakeFailuresAsync`. `FailNextSave` has one save fail. A message that is only told or asked is not lost or
repeated, and an actor's supervision is not asked about the failures the kit causes.

`SettleAsync` also waits until each event has reached all who read it, and each is handled again as a message is. Then
it works each projection out again from the first event, and fails the test if any comes out otherwise. That finds what
`ACT018` cannot see, such as the time read by another class.

`test.Publish` publishes an event by hand, to test a reader alone, and `test.Published` gives what was published.

`test.Restore` gives an actor a state, or a stream an event, as JSON that an earlier version wrote, to test an
[upgrade](#upgrading-a-record):

```csharp
test.Restore(AccountMessage.Kind, a, """{"balance":5}""");
Assert.Equal(500, (await test.Get(AccountMessage.Kind, a).GetBalanceAsync(cancellationToken)).Require());
```

## Message broker

`Actors.Nats` holds the three ways a broker is used, and an actor's protocol knows of neither:

- `NatsActorTransport` carries messages between nodes over core NATS, which stores nothing.
- `NatsEventLog` keeps [events](#events) in JetStream.
- `CommandInbox` gives actors durable commands from JetStream, and acknowledges each only once its actor has handled it:

```csharp
await using var inbox = await CommandInbox.StartAsync(nats, node, AccountMessage.Kind, commands, cancellationToken);
```

JetStream gives a command at least once. An actor that keeps its state handles it once, because the command's number is
saved with the state; any other actor's handler must be safe to run twice. What a handler does beside changing its
state and sending, such as calling another service, can still happen twice.

A command's subject is the prefix, a dot and `Kind.EncodeKey(key)`. One whose key or message cannot be read is given up
on; one whose handler fails is sent again, up to `MaxAttempts` times. Commands are given one at a time, which keeps
their order at the cost of throughput.

## Run the sample

It needs a NATS server with JetStream:

```bash
podman run --rm -p 4222:4222 nats:2.12.15-alpine -js
```

Then, each in its own terminal, from this folder:

```bash
dotnet run --project Actors.Sample bank-1
dotnet run --project Actors.Sample bank-2
dotnet run --project Actors.Sample client
```

`dotnet run --project Actors.Sample transfers` moves money between accounts at random for 20 seconds, then checks the
total. Kill and restart the banks while it runs.

[`Actors.Shop`](Actors.Shop/README.md) is a larger sample, an order system, and says what was hard about writing it.
[`Actors.Groceries`](Actors.Groceries/README.md) is an app to use at home, a grocery list and meal plan for the phone.
It is the example of a web app with sign-in that is hosted.

`dotnet publish Actors.Sample -c Release` makes one native executable of it, with no trimming or AOT warnings.

## Messages

An actor handles one message at a time, in the order they arrived; while a handler awaits, the next message waits. A
mailbox holds `SpawnOptions.MailboxCapacity` messages.

A message that has a reply says so by being an `IRequest<TReply>`, and its handler must return one, so no path can
forget to. Its `Async` method waits `ReplyTimeout`, five seconds unless set, or the `timeout` it is given, and so does
that of a message with no reply. The request itself is plain data: told or saved, it is handled the same, and its reply
goes nowhere. Sent by an actor, its reply comes to the sender's `HandleReply`.

A request that only reads is an `IQuestion<TReply>`, and the build holds its handler to that. It is always safe to ask
again, and it is all that an actor that keeps its state may ask of another.

A handler that cannot reply yet takes an `IReplyTo<TReply>` after the message instead, to pass on with the request, or
an `Asker<TReply>` to [keep in its state](#replying-later):

```csharp
private void Handle(Withdraw withdraw, IReplyTo<Withdrawal> replyTo) =>
    _vault.ForwardWithdraw(withdraw.Amount, replyTo);
```

An asker does not wait for a reply that cannot come:

- **`Failed`** when the handler throws or its save fails. The error itself goes to `ActorFailed` only. What
  the handler did outside the state may stand, and so may a save whose answer was lost, so asking again is not always
  safe.
- **`NotAccepted`** when the actor stops before it reaches the request, or the one it was passed on to does not take it.
  Nothing was done.
- **`TimedOut`** when nothing is known. The request may still be handled.

Once a handler has passed a request on, or work that will reply has started, the handler's own failure is not told, as
the other actor or the work now answers, or fails.

A handler that awaits something slow holds up the actor's other messages. `Run` does the work beside the actor instead,
and tells it the result as a message:

```csharp
private void Handle(Refresh refresh, IActorContext<AccountMessage> context) =>
    context.Run(stopping => _http.GetRatesAsync(stopping), rates => new RatesLoaded(rates));
```

That is also how an actor asks another, as the two may then ask each other at once. Given the reply channel, `Run`
replies with what the work returns:

```csharp
private void Handle(AddScoreOf add, IReplyTo<int> replyTo, IActorContext<PeerMessage> context) =>
    context.Run(replyTo, async stopping => _score + (await add.Other.GetScoreAsync(stopping)).Require());
```

If that work throws, or the actor stops first, the asker is told `Failed`. Have the result told as a message instead
where it must change the actor.

Work that throws is dealt with by the actor's supervision, unless `Run` is given a message to tell it as. For an actor
that keeps its state, the work starts once the message being handled is saved, and not at all if its handler fails. It
is cancelled when the actor stops, and lost if the process ends, so what must happen is a message sent.

## Tracing

Actors make spans under the `ActivitySource` and count under the `Meter` that are both named
`Meadowlark.Foundation.Actors`. A handler's span, such as `orders Place`, is the child of what sent its message, on any
node, and the trace is saved with a message sent, so it goes on after a crash. A failure sets the span's status.

## Lifecycle and supervision

An actor's `OnSignal` is told when it has `Started`, `Restarted` after a failure, is `Stopping`, and when an actor it
watches has `Terminated`. A worker's children, spawned through `IActorContext<T>.Spawn`, stop before their parent, and
when it restarts. Whatever an actor throws, in a handler, `OnSignal`, work or its factory, is told to `ActorFailed`,
once each time, and before anyone who asked hears of it. The actor then restarts, with a new instance from its factory
and the state it last saved, and goes on with the next message: one bad message costs only itself. An actor that fails
as it starts is started three more times in a minute, and then stopped, as it could only fail again.

A `SupervisionStrategy` in the actor's `SpawnOptions` decides otherwise: that it resumes, restarts so many times, stops,
or stops and fails its parent. If one that stops had accepted messages that nobody waits for, `ActorFailed` is told how
many are lost, with a `MessagesLostException`.

A factory must make a new actor each time. One that returns an actor it returned before is refused, as two keys would
share its state.

An actor served by a node stops when it has had nothing to do for `SpawnOptions.IdleTimeout`, and the next message to
its key starts it again. That is ten minutes for one that keeps its state. Any other never stops by default, as it would
forget what it holds. An actor with a timer, a child, work it gave `Run`, or a watch on or by another is not idle.

## What was learned

- C# unions need no preview setting on the .NET 11 SDK, and Roslyn exposes them: `INamedTypeSymbol.IsUnion` and
  `UnionCaseTypes` give the generator the cases. A union compiles to a struct with a `[Union]` attribute, a
  constructor per case and a `Value`.
- System.Text.Json writes a union but cannot read one whose cases are all objects, and one generator cannot see
  another's output, so generating a `JsonSerializerContext` would not have worked. Generating the codecs does, and it
  leaves nothing to register.
- An extension property can be static, so `AccountMessage.Kind` needs no partial union.
- Distribution fits behind one address type only if in-process sends admit the outcomes of remote ones. The reverse,
  making remote sends look local, would hide the losses.
- Replying before saving is the easy mistake: the asker acts on a change that a crash then undoes. Holding replies needs
  to follow the handler through its awaits (an `AsyncLocal`), and to be cut where a handler starts another actor.
- A reply channel inside the request looked natural, but let a handler forget it, and kept requests from being saved.
  Returning the reply is checked by the compiler, and is less to write.
- The analyzers judge what a line says, not what it means. `ACT008` cannot see a change inside an object of the actor's
  own, nor `ACT009` a list handed to work through a local, nor `ACT012` a wait inside another class the actor calls, nor
  `ACT013` an old state kept in a local, nor `ACT014` an item added to a list. An explicit way out (`Tell`,
  `[NotSaved]`, `[MayWait]`) keeps them strict without being fought.
- `[MayWait]` alone let an actor reserve stock, fail, and forget it had. Whether an ask is safe depends on what it does
  to the other actor, which only the message can say, and the other actor's build can check.
- A key's type belongs to the kind, not to each address, so an actor that is only told things stays an `IActorRef<T>`.
  Moving a message's `string` to a key record does change its JSON, which `ACT010` caught in this very project.
- A generator may not write files, but the build can take what it generated and do so. Recording safe changes without
  being asked makes the record free to keep, and the diff is where a person sees it.
- With transport, store and placement behind interfaces, a hostile test needs few hooks in the runtime: to start an
  actor again, to say which message a failure was on, and to try again without a wait. Giving each actor its own node
  made every hazard of distribution apply to every message.
- A reply channel belongs to one actor at a time. Giving each actor its own copy settled who may tell the asker of a
  failure: whoever holds the request now.
- Saving a command's number with the state is all that handling it once takes, given a store that checks revisions.
- Sending reliably needs no broker: the sender's saved state is the queue, and the receiver's is the record of what it
  has handled. What it does need is something to wake an actor that crashed with messages unsent.
- Handling a message once does not take remembering it for good, only until its sender has saved that it is done, and
  any repeat already sent has arrived. Only the sender knows when that is, so it has to say so.
- Skipping a message that keeps failing looks harmless, but a `Release` that overtakes its `Reserve` leaks stock. So
  waiting is the default, and what a library owes is to say that something is stuck.
- A reply to a sent message needs no message of its own: it fits in the confirmation that the message was handled, which
  must arrive anyway. The receiver keeps its last reply to each sender until that sender is done with it.
- Waiting for a long process needed no new kind of reply, only a way to write down who waits. What took the work was the
  test kit's lost save: a reply made while handling a later message can be lost just as a message can, so it had to
  become one.
- A frozen process is worse than a dead one: it still holds its name, its connection and what it was about to send. A
  check before sending is not enough, as it can freeze between the two, so the message carries its age as well.
- Breaking each new guard on purpose, to see a test fail, also found three that did nothing.
- An interface with a static member says what to write, but in one shape only. As a convention that the generator
  checks, `KeysOf` can take more when it needs to, as `Handle` does, and the message says what is wrong.
- Nodes can tell that another is gone without agreeing on the time: each watches whether the other's claim still
  changes, by its own clock, and one that was not looking itself says nothing. The one that is silent gives up first.
- Once a check on the way in and a save that names its revision are there, moving an actor is mostly letting go of what
  the old node still does for it. Delays that had grown while a node was down were what kept customers waiting after a
  move.
- An actor that moves can be saved once more by its old node, after the new one has read its state. Both nodes then did
  the right thing by themselves, and a message waited until the actor's next one. So the old node now tells the new one
  to read the state again. Every run of the shop had missed that; the tests found it once the whole machine was busy.
- Stopping an idle actor is a race with its next message. The mailbox decides both under one lock, and a replacement
  takes messages at once but starts only when the old actor is done, so none is lost and two never run together.
- Events needed little that was new. The outbox publishes them, a reader is an actor, and the number an actor saves for
  each command makes it handle an event once. A union can be a case of another, so a reader handles its events with one
  `switch` that the compiler checks.
- A reader need not save its place exactly: anything it gives again is skipped. That lets it save once a page.
- What makes a projection safe to work out again is all it must not do. Each of those is a rule a compiler can check.
- What a projection must not use is a list of names, and never complete. Working it out twice in a test and comparing
  needs no list, but misses what differs only on another day or machine. Each finds some of what the other cannot.
- An event published under another actor's key compiled and looked right. Taking the key away made that mistake
  impossible, and the call shorter.
- "Wait until the reader has read all there is" was not enough to see what one just did, as an event is published only
  after the reply that it is saved. So the wait has to name the actor that publishes.
- A stream drops a repeat by its ID for a while only, two minutes in JetStream. An outbox may repeat after hours, so the
  log looks at the last event about the key as well.
- An ask that refused a full mailbox outright was wrong: with a timeout already given, it waits for room within it.
- Giving an actor up after a few failures protects it from itself, but the messages it had accepted paid for that. Going
  on is the better default when the state is put back after each failure.
- A callback that may be left out is left out, and then failures are silent. Asking for it costs a line, once.
- A rule that refuses right code is worse than one that misses some: the way around it is often the mistake it was for.
  Following calls within a class, and telling branches apart, removed those that were met.

- One context for all actors held calls that were wrong for most of them, each with a rule or a check at run time to say
  so. A context per role made one rule needless and left others little to do. What a type does not have need not be
  explained either.
- An address that can only send let actors do without a node. Nothing is left in most of them but their key.
- Of two calls that look alike, the one that is quicker to write is the one that is used. So the safe one has the short
  name, and the one that may lose a message has to be spelled out.
- An event as a case of a protocol was elegant, and let anyone tell a projection something that never happened. Apart,
  each is simpler, and an actor's class says all that `Serve` needs.
- Three actors of the groceries kept a version and a list of who waits for the next one. The library can do without
  either: the hash of the last answer stands for the version, and the actor's own saves say when to compare.
- A test in which one side asks only after the change passed with the whole mechanism for waiting taken out. It showed
  when each guard was broken on purpose.
- The recorded shapes knew what each state was, so the build can check a record that claims to be an old one. Without
  that, a copy with a mistake in it would be found only by the data it cannot read.
- Data that the last version of the groceries really saved found what no check did: the library had changed JSON of its
  own, for how far a reader has come, and the app did not start.
- That new code reads old data is half of it. During a deployment both versions run, and share the actors, so for some
  seconds the new version was refused whenever the old one had the actor. Two builds of a real app showed it, in one try
  of three.
- What a saved number means is worth keeping when the way it is worked out changes. `last` is still the event up to
  which all is handled, so a build that knows nothing of held keys reads some events again, and skips none.

## Not done

- Outside a web app, a node does not choose its own name, so an app that gives a fixed one finds out only when it is
  deployed.
- An old version cannot be told from a new one, only which came later. One that is started again after the new one takes
  the actors back, and cannot read what the new one saved in a new form.
- While two versions run, one with the old code may fail to read the reply of an actor with the new code. The caller is
  told that it failed.
- `ActorShapes.txt` does not record the JSON that the library itself writes around a state or message, so nothing but a
  test notices a change to that.
- An old version of a record cannot be dropped once nothing is saved in it, as nothing knows when that is.
- No check runs `From`. One that throws, or loses something, is found by a test with old JSON, or by the actor that
  cannot start.

- A worker's tells go at once, whatever becomes of its handler. So do those of a saved actor that was given a node or an
  address.
- An actor that keeps its state has no children, timers or watches. One that needs them has to have a worker.
- One who follows an actor on a node that froze, and was not replaced, waits until it is.
- Each change to an actor has it answer the question of each who follows it, though only those whose answer changed are
  told. With thousands of followers of one actor, that would need sharing.
- An actor forgets a sender a minute after hearing that its messages are done. A process killed just before saying so
  leaves its number for good.
- An actor remembers every `CommandId` source it is given, as only an actor that sends says when one is done: keep to a
  few sources.
- A reply kept for one who asked is lost if the asker's node ends, and the asker must ask again.
- An actor that keeps no state may handle a message again whatever its age, and so may a frozen node's handler that was
  running: only its save is refused, not what it called.
- A node that was replaced, but never frozen, answers questions from its old state for a few seconds more, or as long as
  its store does not answer.
- Without a store, a node cannot find out that it was replaced.
- If a node freezes in a handler, and is replaced, and its save is still accepted when it wakes up, what that handler
  sent waits until the actor's next message, or until a node comes or goes.
- A state is saved whole. Messages share a save only while others wait: with 1,000 customers the shop wrote 12% less
  than when each had its own, and was no faster.
- An actor that saves no state loses it when it stops, restarts or moves.
- A node that crashed leaves its actors `Unreachable` for some 25 seconds, and moves are by number of keys, not by load.
- A node cut off from the store, but not from the others, goes on receiving, though it can save nothing. An actor that
  keeps no state may then run twice until it is back.
- A reminder is given by the clock of its actor's node, and each is a timer in memory there, however far off it is.
- An idle actor's fields outside its `State` are lost when it stops, and work a handler started without `Run` or
  awaiting it does not keep it from stopping. A worker's `Self` stops working then too: others should find it by its
  key.
- Watching works within a process only, and an `IActorRef<T>` cannot cross: send the key.
- Nodes trust each other: there is no authentication beyond the broker's.
- Escalation stops the failing child, then fails its parent; the child does not wait for the parent's decision.
- A handler that always fails is told of each time, with no limit, so `ActorFailed` may be called often.
- A factory whose return type is only an interface, as when it chooses between two classes, hides what they need.
  `Serve` refuses one for a projection. For another actor, a missing event log is then told to `ActorFailed` at the
  first message.
- An asker still times out if its `IReplyTo<TReply>` itself was kept by an actor that then stopped or restarted, or was
  forgotten, or if the request was passed on to a node that is down, as that is not known to be lost.
- `ACT019` sees one project. If classes in two projects publish the same events, those about one key have no order, and
  a repeat of one may be added twice if the other published in between and more than two minutes have passed.
- `ACT009` and `ACT022` follow the methods of one class, not those of another. `ACT022` sees a task that is dropped at
  once, not one kept in a local or field and never awaited.
- `ACT017` is quiet about a handler if `OnSignal` starts any work, not only the same.
- `ACT016` misses a request sent as its protocol's union. Nothing reports an `IReplyTo<T>` that a path leaves out: its
  asker times out, or is told `Failed` if it was sent the request.
- Within one process a message is not copied, so a list in it that its sender changes later changes for the receiver.
- A state may not hold a `DateTime`, a `DateOnly` or a dictionary.
- Nothing notices that a project does not import `Actors.targets`, and then `ACT010`, `ACT011` and `ACT020` never fire.
- No store, transport or event log that works in memory is public, so trying it out across nodes takes NATS or the test
  kit.
- `ACT018` does not see into the other classes a projection calls, and the test kit finds only what differs within a
  test.
- `ACT020` does not see a change in another class that a projection calls, nor whether it was in fact served again.
- `ACT021` sees who asks a projection, not what becomes of the answer. Code outside an actor can still ask one and then
  tell an actor what to do by it.
- `CatchUpAsync` looks at the store every 10 milliseconds, and waits for all of a kind's actors, not only the one
  that is asked next.
- An event that cannot be read holds up its whole kind.
- A key that is held reads all events since the one it is held at when it goes on, those for others among them. After a
  long time, that is slow.
- No page or call lists the keys that are held. `ActorFailed` is told of each, and `CountUnreadAsync` counts from the
  first of them.
- One node reads all of a kind's events, so a kind handles no more than that node can give.
- Nothing removes the states of a projection served under a name no longer used, nor old events.
- `PublishedAt` is by the publisher's node's clock, so it may go back a little in a stream, or when an actor moves.
- A trace ends where an event is published.
- Never run on separate machines. The network between nodes was stalled and cut on one, by a proxy.
