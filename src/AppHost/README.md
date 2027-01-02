# Meadowlark.Foundation.AppHost

Adds a service's Postgres database, migration job, health probes, and client to an Aspire app host.

```csharp
var builder = DistributedApplication.CreateBuilder(args);

var database = builder.AddServiceDatabase(
    "orders", "../Persistence.Migrations.Host/Persistence.Migrations.Host.csproj");

var api = builder
    .AddDotnetProject("orders-api", "../Web.Api.Host/Web.Api.Host.csproj")
    .WithServiceDatabase(database)
    .WithHealthProbes()
    .WithClient("orders-client", "../../angular-app", "dist/orders-app/browser");

await builder.Build().RunAsync();
```

## Service database

`AddServiceDatabase` adds a Postgres server, its database, and a migration job that runs the given project. Services
connect as an application role that can change rows but not tables, with a generated password kept in the app host's
user secrets. `WithServiceDatabase` gives a service the role's connection string and starts it after the migrations.

`ServiceDatabaseOptions` changes the role or turns off the data volume. Change anything else through the builders on the
returned `ServiceDatabase`:

```csharp
database.Server.WithImageTag("18.6");
database.Migrations.WithEnvironment("DataProtection__Protection", "Certificate");
```

The server stays on Postgres 18 when you update Aspire. A new major version cannot open an existing volume, so moving to
one needs a dump and a restore; the remarks of `AddServiceDatabase` say how.

An app host that adds a role of its own, such as one that only reads, uses `ServiceDatabaseConventions` to follow the
same conventions.

## Health probes

`WithHealthProbes` gives a service an internal `health` endpoint, where `Meadowlark.Foundation.ServiceDefaults`' health
server listens, and probes its liveness and readiness. When published to Docker Compose, the service also gets a
healthcheck, so another service can wait for it. `HealthProbeOptions` sets the port it listens on when published.

```csharp
builder
    .AddDotnetProject("orders-worker", "../Jobs.Host/Jobs.Host.csproj")
    .WithHealthProbes(new HealthProbeOptions { PublishedPort = 9091 });
```

## Client

`WithClient` adds a JavaScript client that the service serves from its own origin. When the app host runs, it starts the
client's development server; when it publishes, it builds the client and copies it into the service's image, where
`Meadowlark.Foundation.Web` serves it. `ClientOptions` overrides the defaults, and `configureClient` adds any other
setting to the client. Settings chained after `WithClient` go to the service.

```csharp
api.WithClient(
    "orders-site",
    "../../frontend/web",
    "dist",
    configureClient: site => site.WithEnvironment("API_URL", api.GetEndpoint("http")));
```

An app host whose tests run without the development server must still call `WithClient` when it publishes:

```csharp
if (builder.ExecutionContext.IsPublishMode || !builder.Configuration.GetValue<bool>("Frontend:Skip"))
{
    api.WithClient("orders-site", "../../frontend/web", "dist", new ClientOptions { WaitsForService = false });
}
```

## Publishing

`WithAllowedHosts` sets the host names a published service answers for, which `Meadowlark.Foundation.Web` requires
outside Development. For a service published to Docker Compose, `PublishBehindComposeProxy` trusts the forwarded headers
of a proxy in the given network, and `WithCertificateDataProtection` encrypts the data protection keys with a
certificate file on the Docker host. Each method does nothing when the app host runs.

```csharp
var siteHost = builder.AddParameter("orders-allowed-hosts");

api
    .WithAllowedHosts(ReferenceExpression.Create($"{siteHost}"))
    .PublishBehindComposeProxy(ComposeProxyBuilderExtensions.DockerNetworks)
    .WithCertificateDataProtection();
```

## Docker Compose server

`AddComposeSite` publishes the app for a server that several sites share. Call it once the service exists. It does
nothing when the app host runs, so it needs no condition:

```csharp
builder.AddComposeSite("orders", api);

api.WithComposeMemoryLimit(512);
database.Migrations.WithComposeMemoryLimit(512);
database.Server.WithComposeMemoryLimit(1024);
```

The server's shared proxy sends the site's visitors to the service, which answers only for the host name in the
`site-host` parameter. Long-running services are restarted after a crash or a server restart, and every service logs to
the server's systemd journal. Every service's name must start with `orders-`. `WithComposeMemoryLimit` stops a container
from using up the memory that the server's other containers need, so give one to every service and job.

To use the host name in another setting, or to name its parameter, add the parameter yourself:

```csharp
var siteHost = builder.AddParameter("site-host");
builder.AddComposeSite("orders", api, siteHost);
```

The sections below cover [the shared proxy](#several-sites-on-one-server) and
[how a version reaches the server](#deploying-to-a-shared-server).

### A server with one site

`AddCaddyProxy` adds a Caddy reverse proxy of the app's own, which takes the server's ports 80 and 443. It serves the
site over HTTPS, gets and renews its certificate, and forwards requests to the service, which `AddCaddyProxy` configures
with `PublishBehindComposeProxy` and allows to answer for the site's host name. The calls that `AddComposeSite` makes
can also be made one by one:

```csharp
var compose = builder
    .AddDockerComposeEnvironment("orders-env")
    .WithDashboard(false)
    .WithServicesRestartedUnlessStopped()
    .WithJournaldLogging();

var proxyNetwork = builder.AddParameter(
    "proxy-network", ComposeProxyBuilderExtensions.DockerNetworks, publishValueAsDefault: true);
compose.AddCaddyProxy("orders-proxy", siteHost, api, proxyNetwork);
```

`WithDashboard(false)` leaves out the Aspire dashboard. If you keep it, it takes no port on the server unless you give it
one with `WithHostPort`, which Docker opens to the internet, past the server's firewall.

Point an `A` record at the server, and publish no `AAAA` record. The Compose network has IPv4 addresses only, so visitors
who arrive over IPv6 can all appear to have one address, and then share one rate limit.

### Commands on the server

The commands below run in the folder that holds the app's `docker-compose.yaml`, and read its settings from a file named
`.env` beside it. When Aspire fills in the settings for an environment, it writes them to a file such as
`.env.production`. Copy that one to the server as `.env`, or add `--env-file .env.production` after `docker compose` in
every command. Without the settings, image names and passwords are empty.

### Several sites on one server

`AddCaddyProxy` takes the server's ports 80 and 443. For several apps on one server, publish `AddSharedCaddyProxy` once,
from an app host of its own, and call `AddComposeSite` in each app:

```csharp
// The server's app host.
builder.AddDockerComposeEnvironment("server").WithDashboard(false).WithJournaldLogging().AddSharedCaddyProxy("caddy");

// Each app's app host.
builder.AddComposeSite("orders", api);
```

`AddCaddySite` does only the proxy's part of `AddComposeSite`, for an app host that makes its own Compose environment.

Start the proxy's Compose file first. An app's Compose file never changes the proxy, because whatever can do that can also
read every site's certificate. After an app's first `docker compose up`, add its site on the server, in the folder of the
proxy's Compose file. The proxy reaches the app by its container's name:

```bash
docker compose exec caddy sh -ec '
  printf "%s {\n\treverse_proxy %s {\n\t\tlb_try_duration 20s\n\t}\n}\n" orders.example.com orders-api:8080 > /sites/orders-api.caddy
  caddy reload --config /sites/Caddyfile --address unix//sites/admin.sock'
```

The proxy keeps the site through later deploys and its own restarts, and holds a request for up to 20 seconds while a
deploy replaces the service. If Caddy refuses the file, such as for a host name that another site has, delete it, as the
proxy would not start again with it. To remove a site, delete its file and run the same `caddy reload`.

Let no site's container mount the volume `caddy_sites`, which holds the socket that controls the proxy. The sites share a
network, and each trusts it for the visitor's address, so put only sites that you trust on one server.

### Deploying to a shared server

`AddComposeSite` adds a step, as `WithPackStep` does, that builds the site's images and packs them with its Compose file.
`aspire do pack-orders --environment production` writes `version.tar.gz` to the output folder. It asks for no parameter,
so it can run where no secret is: the server keeps the settings. Before it builds an image, it checks that the Compose
file keeps to its own site, and names every problem:

- Every service's name starts with `orders-`, and each has a memory limit and takes no port on the host.
- A service mounts only volumes of the site, and files in `/srv/orders/` that it can only read.
- The file and its services set nothing that could reach past the site, such as `privileged`, `network_mode`, `secrets`,
  or another site's network.
- At most one service is on the shared proxy's network, where the proxy can find it.

`aspire do check-orders` checks only that, as does `PublishedComposeFile` in `Meadowlark.Foundation.AppHost.Testing`, in
a test. The server must check the same, as it can be sent a file that was not packed this way.

On GitHub, the action in Foundation's repository runs the step and sends the version to the server over SSH. Name the
commit of a release, as the job has the key that deploys the site:

```yaml
jobs:
  deploy:
    runs-on: ubuntu-latest
    environment: production
    permissions:
      contents: read
    steps:
      - uses: actions/checkout@<commit>
      - uses: actions/setup-dotnet@<commit>
      - uses: Meadowlark-Software/foundation/actions/deploy-site@<commit>
        with:
          site: orders
          app-host: src/AppHost/AppHost.csproj
          host: ${{ secrets.DEPLOY_HOST }}
          key: ${{ secrets.DEPLOY_KEY }}
          known-hosts: ${{ secrets.DEPLOY_KNOWN_HOSTS }}
```

The server must let the user `deploy` in with that key, and run a command that deploys the version it reads. An
environment variable that the app host reads goes in the job's `env`.

`WithComposeSetting` gives a service a value that is changed on the server and outlasts a deploy, such as a switch:

```csharp
api.WithComposeSetting("Flags__Export", "FLAGS_EXPORT", defaultValue: "Enabled");
```

### Jobs

`PublishAsComposeJob` marks a resource that runs once and exits, so Docker does not restart it. `OnDeploy` runs it with
each `docker compose up`, after the migrations. `OnRequest` leaves it out of `up`, for a job started by hand or on a
schedule.

```csharp
catalogImport.PublishAsComposeJob(ComposeJobStart.OnDeploy);
priceUpdate.PublishAsComposeJob(ComposeJobStart.OnRequest);
```

After a deploy, `docker compose wait orders-import` exits with the job's exit code. Compose has no scheduler, so the
server keeps the schedule, such as in `/etc/cron.d`. Here `flock` skips a run while the last one continues, `timeout`
stops a run that hangs, and a failed run waits for the next one:

```cron
*/15 * * * * root cd /srv/orders && flock --nonblock /run/lock/orders-prices timeout 10m docker compose run --rm --no-deps orders-prices 2>&1 | logger -t orders-prices
```

If you copy the images to the server by hand, do not run `docker image prune -a` there. It deletes the image of a job
that is not running.

## Testing

`Meadowlark.Foundation.AppHost.Testing` builds a service's host in a test with the environment the app host's model
gives it, and publishes the app host's Compose file for a test to read.
