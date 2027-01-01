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

The app runs on a rented server with Docker Compose, beside other sites. The
[server repository](https://github.com/Meadowlark-Software/server) looks after that server: it says how to prepare it,
and runs the Caddy that all its sites share. This says what is the app's own.

| Service | What it is | Memory limit |
|---|---|---|
| `groceries-app` | The page and its API. Only the server's Caddy reaches it | 512 MB |
| `groceries-nats` | NATS, which keeps the data in the volume `groceries_groceries-data`. Only the app reaches it | 256 MB |
| `groceries-site` | Has Caddy send the site's name to the app, then exits | |

[`Actors.Groceries.AppHost`](../Actors.Groceries.AppHost/Program.cs) writes the Compose file, and packs it with
the image.

### The first time

The server must be prepared, and its Caddy running. In these steps, `<server>` is its address, and `<site>` is the name
that you give the app, such as `groceries.example.com`.

1. **The name.** Point an `A` record for `<site>` at the server, and add no `AAAA` record.

2. **Sign-in.** In the [Google Cloud console](https://console.cloud.google.com/auth/clients), create an OAuth client of
   the type "Web application", with the redirect URI `https://<site>/signin-oidc`. Keep its client ID and secret in a
   password manager. While its consent screen is in testing, add each person as a test user.

3. **Pack the app**, on your computer, from `experiments/Actors/`:

   ```bash
   ../../actions/deploy-site/pack.sh groceries Actors.Groceries.AppHost/Actors.Groceries.AppHost.csproj ../../artifacts/groceries
   ```

4. **Send it.** The folder is for you alone to read:

   ```bash
   ssh ubuntu@<server> sudo install -d -m 0700 -o ubuntu -g ubuntu /srv/groceries
   ```

   ```bash
   ssh ubuntu@<server> tar -xz -C /srv/groceries < ../../artifacts/groceries/version.tar.gz
   ```

5. **Load the image**, on the server. The rest of the steps are there too:

   ```bash
   cd /srv/groceries && sudo docker load --input images.tar && rm images.tar
   ```

6. **Give the settings.** Start the file with the image's name, then add the [settings](#settings) below, one to a line,
   such as `SITE_HOST=groceries.example.com`:

   ```bash
   install -m 600 images.env .env.production && rm images.env && nano .env.production
   ```

7. **Start it:**

   ```bash
   sudo docker compose --env-file .env.production up -d
   ```

8. **Have the server look after it.** In the server repository, add `sites/groceries.conf` with the line
   `SITE_HOST_SETTING=SITE_HOST`, and send that folder to the server as its README says. Then, from your home folder:

   ```bash
   sudo server/add-site.sh groceries
   ```

9. **Open `https://<site>`**, and have both people sign in. Then [make a backup](#backing-up) and restore it, before the
   list holds anything you would miss.

### A new version

Pack it as in step 3, then send it to the server's `site-deploy`. That keeps the settings, starts the new version, and
says so if the site does not answer:

```bash
ssh ubuntu@<server> sudo site-deploy groceries < ../../artifacts/groceries/version.tar.gz
```

The page is away for some seconds, and Caddy has those who ask meanwhile wait. `site-deploy` makes no backup of this app
first, as it knows only Postgres, so make one yourself. Once a new version has saved something, the old one may not be
able to read it, so go forward, not back.

### Settings

They are in `/srv/groceries/.env.production` on the server. All of these must be there:

| Setting | What it is |
|---|---|
| `SITE_HOST` | The site's name |
| `GOOGLE_CLIENT_ID`, `GOOGLE_CLIENT_SECRET` | What Google gave you |
| `PERSON_1`, `PERSON_2` | Who may use the app, each by the email address of their Google account. Someone may also be listed by the ID that Google knows them by, which the log gives when it refuses them |
| `GROCERIES_APP_IMAGE` | The version that runs. `site-deploy` changes it |

After a change, repeat step 7. For a third person, add a setting in `Actors.Groceries.AppHost`. Read the log with
`sudo docker compose --env-file .env.production logs groceries-app`.

A phone stays signed in for 90 days after it was last used, and a year at most. Signing out on one signs that person out
on all, so do that if a phone is lost. Someone taken off the list is out once the app restarts.

### Backing up

**Nothing copies the data by itself.** The server's nightly backups are only of Postgres. All of the data is in one
volume, so a backup is a copy of its files while nothing writes to them. The app is away for some seconds. On the
server, in `/srv/groceries`:

```bash
sudo docker compose --env-file .env.production stop groceries-app groceries-nats
```

```bash
sudo docker run --rm -v groceries_groceries-data:/data:ro -v /srv/groceries/backups:/backups nats:2.12.15-alpine tar -czf /backups/groceries-$(date -u +%Y-%m-%d).tar.gz -C /data .
```

```bash
sudo docker compose --env-file .env.production up -d
```

Copy the file to somewhere other than the server, and keep it safe: the keys that sessions are signed with are in it, so
whoever has it can sign in as either of you.

To restore one, stop both services as above, then **replace all the data there is** with what is in the file, and start
them again:

```bash
sudo docker run --rm -v groceries_groceries-data:/data -v /srv/groceries/backups:/backups:ro nats:2.12.15-alpine sh -c 'rm -rf /data/* && tar -xzf /backups/<file> -C /data'
```

## How it works

| Actor | Key | Holds |
|---|---|---|
| `GroceryList` | The household | What to buy, and why each thing is on the list |
| `Week` | The date of its Monday | Its dinners. It sends the list what they need |
| `Cookbook` | The household | The meals |
| `Habits` | The household | How often each thing was bought: a projection of the trips that `GroceryList` publishes |

Each trip is kept for good, with who bought what and how much of it was wanted. Only the names are used so far.

`Actors.Web` runs the actors, keeps the sessions, and sends the page what changes. `Groceries.Serve` lists the actors,
for the app and its tests alike.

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
  is full, which would make a projection wrong. `NatsActors.On` takes a limit now, and a full stream refuses more.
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
  actors from a page. `Actors.Web` came of that.
- Two versions that ran at once shared the actors, and the old one refused what the new one had added. The newest build
  has all of them now.
- NATS says that something is saved before it is on the disk, which it writes every two minutes. That is right for a
  cluster, but on one server a loss of power would take what people were told is saved. The Compose file has it write at
  once.
- Making a server for one household keep its data takes a second process, as no store that works on files is public.

## Not done

- A page that was closed does not open without a connection. That takes a service worker.
- Nothing backs up the data by itself, as the server's backups are only of Postgres.
- It has not run on the real server yet, nor with a real provider. The steps above were tried on a stand-in for the
  server, all but signing in with Google.
- The server does not notice an app that runs but no longer answers, as the app has no health check.
- Amounts are kept as they were written, and not added up: `2 lb, 1 lb for Tacos`.
- Moving a dinner to another week, and planning anything but dinner.
- More than one household.
