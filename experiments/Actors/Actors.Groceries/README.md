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
dotnet run --project Actors.Groceries
```

Open `http://localhost:5080` and give any name. That works only in development, and only on the same computer. For your
phones, [host it](#hosting-it).

After a restart of the computer, start the container again with `podman start groceries-nats`.

## Hosting it

The app is one container. It needs a NATS server with JetStream, and a provider that people sign in through. Nobody gets
in but those that the setting `SignIn:OpenId:AllowedPeople` lists. This puts it on Azure Container Apps, which stops it
while nobody uses it. The first page after that takes some seconds.

1. **A server for the data.** Container Apps has no disk that suits NATS, so use a hosted server, such as
   [Synadia Cloud](https://www.synadia.com/cloud), whose free plan is enough. Create an account and a user there, and
   download the user's credentials file.

2. **Sign-in.** In the [Google Cloud console](https://console.cloud.google.com/auth/clients), create an OAuth client of
   the type "Web application". Keep its client ID and secret. While its consent screen is in testing, add each person as
   a test user.

3. **The image.** Push it to a registry that you are signed in to, here one of Azure's. Azure runs x64, whatever your
   computer is. From `experiments/Actors/`:

   ```bash
   az acr login --name <registry>
   ```

   ```bash
   dotnet publish Actors.Groceries --os linux --arch x64 -t:PublishContainer -p:PublishAot=false -p:ContainerRegistry=<registry>.azurecr.io -p:ContainerImageTag=1
   ```

   On Linux with an x64 processor and clang, leave out `-p:PublishAot=false` to get a native program, which starts
   sooner. It cannot be made on a Mac or Windows for Linux.

4. **The app.** `az` asks for the client secret and does not show it:

   ```bash
   az deployment group create --resource-group <group> --template-file Actors.Groceries/deploy/main.bicep \
     --query properties.outputs \
     --parameters image=<registry>.azurecr.io/groceries:1 registryUser=<user> registryPassword=<password> \
     people='["<your address>","<the other address>"]' clientId=<client ID> natsCredentials="$(cat <credentials file>)"
   ```

5. **The way back.** Add the `redirectUri` that this prints to the OAuth client's authorized redirect URIs. Then open
   the `address`.

For a new version, push another tag and repeat step 4 with it. The new version takes over at once, while the old one
still
runs. Once it has saved something, the old version may not be able to read it, so go forward, not back.

| Setting | What it is |
|---|---|
| `SignIn__OpenId__AllowedPeople__0`, `__1`, … | Who may use the app. An email address counts only if the provider says that it is verified. Someone may also be listed by the provider's own ID, which the log gives when it refuses them |
| `SignIn__OpenId__Authority`, `__ClientId`, `__ClientSecret` | The provider. One that does not say whether an address is verified, as Microsoft's does not, needs IDs in the list |
| `Nats__Url`, `Nats__Credentials` | The server, and the text of its credentials file |
| `Nats__MostBytes` | The most that the states, and each stream of events, may take. Synadia Cloud wants it |
| `AllowedHosts` | The names the app answers to |

A phone stays signed in for 90 days after it was last used, and a year at most. Signing out on one signs that person out
on all, so do that if a phone is lost. Someone taken off the list is out once the app restarts.

### Backing up

Nothing copies the data by itself. All of it is in two JetStream streams, `KV_groceries` and `groceries-trip-events`.
Copy
both with the `nats` command-line tool, as [its guide](https://docs.nats.io/learn/backup-recovery/stream-backup-restore)
says, while nobody uses the app. To restore them, stop the app and delete the two streams first, as a stream that exists
is not restored over. Keep the copy somewhere safe: the keys that sessions are signed with are in it. This has not been
tried yet, so try it once before you rely on it.

## How it works

| Actor | Key | Holds |
|---|---|---|
| `GroceryList` | The household | What to buy, and why each thing is on the list |
| `Week` | The date of its Monday | Its dinners. It sends the list what they need |
| `Cookbook` | The household | The meals |
| `Habits` | The household | How often each thing was bought: a projection of the trips that `GroceryList` publishes |

Each trip is kept for good, with who bought what and how much of it was wanted. Only the names are used so far.

`Actors.Web` runs the actors, keeps the sessions, and sends the page what changes. `Groceries.Serve` lists the actors,
for
the app and its tests alike.

A page follows the list, a week, and the cookbook over one connection, each with one call, such as `FollowGroceries`.
What a person does is a message with no reply: the page is told only that it was saved, and sees what came of it as it
follows. Until then it shows what the person did as done.

## What helped

- Sending a dinner's needs whole, in place of what it needed before, left one message for planning, changing, and taking
  off. The week and the list cannot come apart, whichever process ends in between.
- Following an actor is all that live updates take. What is added reaches a page in some 2 milliseconds. The actors know
  nothing of it, and hold only what they are about.
- An actor needs no node to send, so all four are made with nothing.
- `EventInfo` gave `Habits` both its key and when a thing was last bought, with nothing added to the event.
- The app was killed while a page was open and in use. It was back in a third of a second, and nothing was lost.
- Keeping sessions across restarts took one small actor, and no other store. It is in `Actors.Web` now.

## What got in the way

- With one name for its node, two versions of the app took it from each other during a deployment. Each container now
  has its own name.
- The free plan of a hosted server refuses a stream with no limit, and a stream with one drops its first events when it
  is full, which would make a projection wrong. `NatsActors.On` takes a limit now, and a full stream refuses
  more.
- The endpoints could be tested only with a node and a server. They need no more than `IActors` now, which the test kit
  is too.
- `Meadowlark.Foundation.Web` and `Web.SignIn` had no list of who may sign in, ended a session with the browser, and did
  not publish as native AOT. They do all of that now. They still remember who signed out in memory only, unless given a
  cache that lasts, which `AddActorSessions` gives them.
- With no list of people, `Web.SignIn` lets in everyone the provider knows. For this app that would be anyone with a
  Google account, so `SignIn.cs` takes a missing list for an empty one, with which the app does not start.
- At first, three actors each kept a version and those who wait for the next one, with a handler to use them. An actor
  cannot tell that one who asked has given up, so those had to be limited too. The library follows actors now, and all
  of it is gone.
- Once following came with no version, the page could not tell which of two views was newer, the reply to what a person
  did or what it followed. So it takes views from one place only.
- The app waited for its open pages before it stopped, and kept its node's name meanwhile, so it could not be started
  again. Each connection now ends when the app stops.
- Taking the versions and lists out of three states made what the app had saved unreadable. `IUpgradedFrom` came of
  that. The old forms were dropped before the app was first hosted, as nobody had data in them.
- A third of the app's code was not about groceries: starting and stopping a node, keeping sessions, and following
  actors
  from a page. `Actors.Web` came of that.
- Two versions that ran at once shared the actors, and the old one refused what the new one had added. The newest build
  has
  all of them now.
- Making a server for one household keep its data takes a second process, as no store that works on files is public.

## Not done

- A page that was closed does not open without a connection. That takes a service worker.
- Nothing copies the data anywhere else, nor from one server to another.
- It has not run on Azure or Synadia Cloud yet, nor with a real provider, only against local stand-ins.
- Amounts are kept as they were written, and not added up: `2 lb, 1 lb for Tacos`.
- Moving a dinner to another week, and planning anything but dinner.
- More than one household.
