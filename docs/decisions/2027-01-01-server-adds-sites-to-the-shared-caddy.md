# The server adds sites to the shared Caddy, not their deploys

**Question.** [Several sites share one Caddy](2026-12-28-shared-caddy.md), and a job in each site's Compose file added the
site through Caddy's admin socket, in a volume that the job mounted. Whoever could deploy one site could write such a job
to do anything else with the socket. On a copy of the server, a container with only that volume had Caddy serve its own
data folder, and read every site's private key. How is a site added without giving its deploys the proxy?

**Options.**

1. **Keep the job, and check its script on the server.** The server would compare it with the script of each version of
   this package that a site may use, and the image and its tag too. A mistake in the check gives away every site.
2. **Keep the volume without the socket**, and have Caddy watch the files. A site could still write another site's file,
   and Caddy's documentation keeps `--watch` for development.
3. **Have Caddy read the sites from Docker's labels.** The container that the internet reaches would get Docker's socket,
   which is root on the server.
4. **The server adds the site**, as root, after it has checked and started the deploy.

**Choice.** Option 4. `AddCaddySite` only joins the service to the network, names its container, and has it trust the
proxy and answer for the site. It takes no name, as there is no job to name.

- **The Compose file already says where the service is**: it is the one on the network `caddy_sites`, at its container's
  name and the port in `HTTP_PORTS`. Nothing was added to the file for the server to read.
- **The host name comes from the server's settings**, so a deploy cannot claim another site's.
- **The proxy's Compose file is unchanged**, so it need not be published or restarted. Its volume keeps the name
  `caddy_sites`, and the files of the sites that it serves.
- **The pack step refuses a service that mounts the volume**, so that is seen before the images are built. The server must
  refuse it too, because a deploy key can send a file that was not packed here.

The server repository has the command that adds a site and the check that refuses the volume. This package's README has the
same commands by hand, for a server without it.

**What it does not do.** The web services still share one network, as before.

**Revisit** if a site needs more of Caddy's configuration than where to send its visitors, or if the sites get a network
each, which the server could now join the proxy to as it adds a site.
