# Shop

An order system on the experimental actors, written to find out where they help and where they get in the way.

An `Order` reserves its lines from each `Stock`, then has its `Payment` charge a service that is slow and fails one call
in five, then ships, or puts the stock back. Every step is a message sent with `context.To`, so a crash at any point
resumes there.

Each order publishes what became of it as an `OrderEvent`. `ItemSales` works out what was sold of each item from those,
and `Supplier` sends one more of an item for each order that sold any. Neither is known to the order.

```bash
podman run --rm -p 4222:4222 nats:2.12.15-alpine -js
```

Then, each in its own terminal, from `experiments/Actors/`:

```bash
dotnet run --project Actors.Shop shop-1
dotnet run --project Actors.Shop shop-2
dotnet run --project Actors.Shop customers
dotnet run --project Actors.Shop auditor
```

The shops find each other, so start as many as you like, stop some, and add others under any name.

`customers` places orders for 20 seconds, then checks that what was sold matches each item's stock, its sales, and
what its supplier sent. Kill and restart the shops while it runs. It expects a new server each time, as it stocks the
shelves once. Given `nats://localhost:4222 200` as well, it is 200 customers instead of 8.

Once they are done, `auditor` works all sales out again from the first event, while the shops still answer from theirs,
and compares the two. Give it the same number of customers.

An order that is done is forgotten after an hour, by a reminder to itself. Given the server and `75` as well, a shop
does so after 75 seconds. That must be longer than customers take to ask, as an order that is forgotten looks like one
not placed yet, and `WhenDone` then waits for it.

## What helped

- The first draft asked each stock and waited for the answers in its handler. Two rules reported it, and both were
  right.
- Retrying the payment took no code. `Payment` waits for the service in its handler; when that throws, the message was
  not handled, so it is delivered again.
- The finished shop needs no `[MayWait]`, `[NotSaved]` or plain `Tell` to get past a rule. Once each role had a context
  of its own, no actor needed the node either: an order needs only its ID and how long it is kept.
- `Stock` and `Payment` know nothing of orders: each replies to a request, and the reply comes to the order.
- Killing the nodes 42 times during 2,058 orders lost, oversold and stranded nothing. Nor did killing NATS, with its
  data on a volume, 7 times during 311 orders, or both at once.
- Nor did freezing a node for 80 seconds while another took its place, or stalling and cutting its connection.
- With 200 customers at once, two nodes and NATS on one Mac took 17,900 orders in 20 seconds, over half of them refused
  as the stock ran out, and 15,000 while the nodes were killed. All the stock was right.
- Of three shops, one killed for good, one stopped, and a fourth started meanwhile, in three runs: the others took all
  over, and customers were done 20 to 26 seconds after opening. The stock was right and each order was forgotten in
  time.
- With the events added, killing the shops 128 times during 6,197 orders, in nine runs, counted and restocked each sale
  once, and working the sales out again gave the same. So did killing one for good, freezing one for 24 seconds, and
  pausing NATS three times.
- Events cost the shop nothing that shows: 200 customers placed 17,800 orders in 20 seconds. Working them all out again
  took 2.4 seconds.
- `Supplier` was given an empty protocol and a state that nothing read, only to be an actor. `[Reaction]` took both
  away.
- `customers` asks for each item's sales once, after `CatchUpAsync` for each order says `CaughtUp`, and need not ask
  until it is right.
- `Order` took three lines to publish, and `ItemSales` and `Supplier` needed nothing changed in the others.
- `customers` waits for each order with one ask, `WhenDone`, which the order keeps in its state until it is done.

## What got in the way

All of these are fixed since:

- Nobody could wait for an order to be done. A reply channel could not be saved, so customers asked again and again.
  A handler can now take an `Asker<T>`, which can be.
- A message sent had no way to get an answer. `Stock` had to know the order's protocol to answer it, so the two depended
  on each other; each answer was one more message; and `Payment` kept a state that nothing read, only to be able to
  send. `HandleReply` took away three messages and that state.
- An actor's state grew with every actor that ever sent to it: 82 KB on each item after 1,000 orders, all written again
  on each save. Senders now say when they are done, so an item keeps only those of the last minute or so: some 14 KB at
  100 orders a minute, however many came before.
- With `[MayWait]`, the first draft compiled, and passed the test kit's ordinary run. But what an ask did to the other
  actor stood when the asker then failed, so one failed payment lost its stock for good. `ACT015` now reports it.
- `State = State with { Free = State.Free + Unreserve(order) }` silently lost what `Unreserve` did to `State`, as `with`
  had already copied the old one. Only a test found it; `ACT013` now does.
- The test kit took a failure that would be retried for a failed test, so a test of a payment service that fails had to
  take failures in a loop. A failure now counts only if the message goes on failing.
