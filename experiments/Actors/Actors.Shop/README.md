# Shop

An order system on the experimental actors, written to find out where they help and where they get in the way.

An `Order` reserves its lines from each `Stock`, then has its `Payment` charge a service that is slow and fails one call in
five, then ships, or puts the stock back. Every step is a message sent with `Send`, so a crash at any point resumes there.

```bash
podman run --rm -p 4222:4222 nats:2.12.15-alpine -js
```

Then, each in its own terminal, from `experiments/Actors/`:

```bash
dotnet run --project Actors.Shop shop-1
dotnet run --project Actors.Shop shop-2
dotnet run --project Actors.Shop customers
```

`customers` places orders for 20 seconds, then checks that what was sold matches each item's stock. Kill and restart the
shops while it runs. It expects a new server each time, as it stocks the shelves once.

## What helped

- The first draft asked each stock and waited for the answers in its handler. `ACT012` and `ACT007` both reported it, and
  both were right.
- Retrying the payment took no code. `Payment` waits for the service in its handler; when that throws, the message was
  not handled, so `Send` delivers it again.
- The finished shop needs no `[MayWait]`, `[NotSaved]` or plain `Tell` to get past a rule.
- Killing the nodes 17 times during 713 orders lost, oversold and stranded nothing.

## What got in the way

Worst first:

1. **An actor's state grows with every actor that ever sent to it.** Each order is a new sender to each stock, which
   keeps its last number for good: 82 bytes an order, 82 KB after 1,000, all written again on each save. At a NATS
   server's usual limit of 1 MB a message, an item could no longer be saved after some 12,000 orders.
2. **`[MayWait]` lets a serious mistake through.** With it, the first draft compiles, and passes the test kit's ordinary
   run. But what an ask did to the other actor stands when the asker then fails, so one failed payment lost its stock for
   good. An actor that keeps its state should ask only what changes nothing, and no rule says so.
3. **Changing `State` in a helper can be undone silently.** `State = State with { Free = State.Free + Unreserve(order) }`
   lost what `Unreserve` did to `State`, as `with` had already copied the old one. Only a test found it.
4. **`Send` has no way to get an answer.** `Stock` must know the order's protocol to answer it, so the two depend on each
   other, and each request needs its answers declared as messages on the other side.
5. **The test kit takes a failure that will be retried for a failed test.** A test of a payment service that fails must
   take failures in a loop until there are none.
6. **An actor must keep a state to use `Send`.** `Payment` has one that nothing reads.
7. **Nobody can wait for an order to be done.** A reply channel cannot be saved, so customers ask again and again.
