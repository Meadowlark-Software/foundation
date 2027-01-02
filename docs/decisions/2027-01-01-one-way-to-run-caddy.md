# Every server uses the shared Caddy, and AddCaddyProxy is removed

**Question.** `AddCaddyProxy` gave an app a Caddy of its own. [The shared Caddy](2026-12-28-shared-caddy.md) kept it, as the
simpler choice for a server with one site. Every app runs on the shared server, so none uses it. Should it stay?

**Choice.** It is removed. A server with one site uses the shared proxy too. `PublishBehindComposeProxy` stays public, for an
app behind a proxy that this package does not add.

Keeping it was the alternative.

**Reason.** It was a second way to do one thing, with its own script, its own rules for when to start, and its own tests, and
it takes the ports that the shared proxy needs. A server that starts with one site can take a second without changing the
first.

**What it costs.** A server with one site has two Compose files, and its site is added to the proxy on the server, after the
first deploy.

**Revisit** if an app must run on a server where no second Compose file can be kept. The code is in this repository's
history, last at 0.34.0.
