# Groceries

A shared grocery list and a week of dinners for one household, on the experimental actors. It is meant to be used, to
find out how they do outside a test.

- **List:** what to buy, by the part of the store it is in. Tap a thing once it is in the cart, and the other phone
  shows who has it. "Finish shopping" takes those off the list.
- **Week:** a dinner for each day. Planning a meal puts what it needs on the list, and taking it off the plan takes that
  off again, unless it is in a cart by then.
- **Meals:** those you make often, and what they need, one thing to a line, such as `2 lb ground beef`.

What was bought on two trips or more is offered under "You often buy". The app guesses where in the store a thing is,
and remembers it once you say. A phone that loses its connection keeps what you do and sends it later, as long as the
page stays open.

## Running it

NATS keeps the data, here in a volume named `groceries`, so it outlives the container:

```bash
podman run -d --name groceries-nats -p 127.0.0.1:4222:4222 -v groceries:/data nats:2.12.15-alpine -js -sd /data
```

Then, from `experiments/Actors/`:

```bash
dotnet run --project Actors.Groceries -- --urls http://0.0.0.0:5080
```

Open `http://<this computer's address>:5080` on each phone on the same network. Without `--urls`, only this computer can
open it. `--nats` gives another address for the server.

There is no sign-in: anyone on the network can read and change everything. Do not open it to the internet.

After a restart of the computer, start the container again with `podman start groceries-nats`.

## How it works

| Actor | Key | Holds |
|---|---|---|
| `GroceryList` | The household | What to buy, and why each thing is on the list |
| `Week` | The date of its Monday | Its dinners. It has the list hold what they need, with `Send` |
| `Cookbook` | The household | The meals |
| `Habits` | The household | How often each thing was bought: a projection of the trips that `GroceryList` publishes |

A page follows the list, a week, and the cookbook over one connection. For each, the server asks the actor for its next
change, as in `WhenGroceriesChange`, and the actor keeps the `Asker` in its state until there is one.

## What helped

- Sending a dinner's needs whole, in place of what it needed before, left one message for planning, changing, and taking
  off. The week and the list cannot come apart, whichever process ends in between.
- An `Asker` in the state was all that live updates took. A tick on one phone showed on the other in 16 milliseconds.
- `EventInfo` gave `Habits` both its key and when a thing was last bought, with nothing added to the event.
- The app was killed while a page was open and in use. It was back in a third of a second, and nothing was lost.

## What got in the way

- A protocol of more than six messages fails the build with `MF0013`, which takes a union's cases for the parameters of
  a constructor.
- `Version`, `Waiting`, and the handler that uses them are the same in three actors. Following an actor's state is
  common enough for a page that the library could offer it.
- An actor cannot tell that one who asked has given up, so those who wait pile up until the next change. `Waiters` keeps
  the last 20.
- The app waited for its open pages before it stopped, and kept its node's name meanwhile, so it could not be started
  again. Each connection now ends when the app stops.
- Making a server for one household keep its data takes a second process, as no store that works on files is public.

## Not done

- A page that was closed does not open without a connection. That takes a service worker, which browsers allow only over
  HTTPS.
- Amounts are kept as they were written, and not added up: `2 lb, 1 lb for Tacos`.
- Moving a dinner to another week, and planning anything but dinner.
- More than one household.
