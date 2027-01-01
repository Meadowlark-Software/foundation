# Sites on one server add themselves to a shared Caddy through a volume

**Changed in part** by [the server adds sites to the shared Caddy](2027-01-01-server-adds-sites-to-the-shared-caddy.md): a
site no longer has a job that adds it, or the volume. The rest holds.

**Question.** `AddCaddyProxy` gives each app a Caddy of its own, which takes ports 80 and 443, so a server holds one site.
How can several apps, each published to its own Compose file, share one Caddy, so that each is deployed, updated, and
removed without editing or stopping the others?

**Options.**

1. **One Caddyfile kept by hand on the server.** Nothing to build, but each new site or changed name edits a file that
   every site depends on, and a mistake in it stops them all at the next restart.
2. **A Caddy that reads the containers' labels**, with the caddy-docker-proxy plugin. The least to write, but the
   container that the internet reaches gets Docker's socket, which is root on the server, and it is a third party's image.
3. **Caddy asks Docker's DNS for the host name it was sent**, with certificates on demand. No configuration at all, but
   the visitor's `Host` header then chooses what the proxy connects to, and Aspire's Compose types cannot give a service
   the network alias it needs.
4. **Traefik**, which watches a folder. A second proxy to know, configured differently from the one `AddCaddyProxy` adds.
5. **Each site writes its own file into a shared volume, and Caddy watches the volume** with `--watch`. Caddy's
   documentation keeps that flag for development, and the site's deploy never learns that its file was refused.
6. **Each site writes its own file into a shared volume and has Caddy reload.** A job in the site's Compose file does it
   on each deploy, through Caddy's admin socket in the same volume.

**Choice.** Option 6. `AddSharedCaddyProxy` adds the proxy to a Compose file of its own, which creates the network and
the volume `caddy_sites`. `AddCaddySite`, in each app, adds a job in place of a proxy, and joins the web service, and
nothing else, to that network. `AddCaddyProxy` is unchanged, and stays the simpler choice for a server with one site.

- **The job is `ComposeJobStart.OnDeploy`** and waits for the service to be healthy, as the proxy of `AddCaddyProxy` does.
  Its other command, `remove`, takes the site out.
- **Caddy accepts a change before it is kept.** The job reloads Caddy from a copy of every site's file with its own
  changed, and changes the volume only if Caddy took it. A host name that another site has, or one that is not valid,
  fails that site's job and changes nothing else. A lock makes two deploys take turns.
- **The admin API is a Unix socket in the volume**, which only the proxy and the jobs mount. On the network, any site's
  web service could have changed the proxy.
- **The network has a fixed range, `10.199.80.0/24`**, so a service trusts exactly it, not every Docker network as with
  `DockerNetworks`, and no app has a setting that must match the server's. It is outside the ranges Docker assigns from.
- **The proxy's file names its Compose project `caddy`.** Aspire's Compose types cannot name a network or a volume, and
  Compose puts the project's name before the one in the file, so this is what makes `caddy_sites` certain. Under another
  project name, a site's deploy stops because the network cannot be found.
- **The service gets its name as its container's name**, which is what the proxy connects to. On a shared network, two
  apps that each call their service `api` would otherwise share that DNS name, and visitors of one would reach the other.
  Docker refuses the second container instead.
- **The proxy has an app host of its own**, not a part in one of the sites', so no site's deploy can stop it.

**What it does not do.** The web services share the network, so one that is broken into can reach the others' ports and
forge their forwarded headers. A network for each site would prevent that, but the proxy would have to be changed and
started again for each new site. Aspire's Compose types cannot give the proxy a fixed address to trust alone.

**Tried** with Docker Compose 5.8.1 on Podman, with two sites whose service is an ASP.NET Core app that uses
`Meadowlark.Foundation.Web`: two first deploys at once; an update of one while the other answered every request; a host
name already taken and one that is not valid; a service that never became healthy; the proxy killed and started again;
and a removal. No test in CI runs the job's script.

**Revisit** if Aspire's Compose types gain names, aliases, and addresses for networks, if a site needs more than one line of Caddy's
configuration, or if a server's own network uses the range.
