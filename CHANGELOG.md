# Changelog

Every package that this repository publishes to nuget.org and npmjs.com shares one version. Each release lists the
packages that changed under their own headings; a package that is not listed was released unchanged. Each entry starts
with **Added**, **Changed**, **Fixed**, **Removed**, or **Upgrading**. An **Upgrading** entry says what to change when
you upgrade. An **Added** entry ends with what it **replaces** if a service is likely to have written that by hand, so
that you can remove it. **Unreleased** lists the changes waiting for a release.

## Unreleased

## 0.35.0 (2027-01-02)

### Every package

- **Changed** Every package is at 0.35.0, because several refuse what they accepted before; the changes are below.

### Meadowlark.Foundation.AppHost

- **Added** `AddComposeSite` publishes an app as one of several sites on a server, in one call: the Compose environment
  without the dashboard, the pack step, restarts, logging to the journal, the `site-host` parameter, and the shared proxy.
  It does nothing when the app host runs. **Replaces** the calls to `AddDockerComposeEnvironment`, `WithDashboard(false)`,
  `WithPackStep`, `WithServicesRestartedUnlessStopped`, `WithJournaldLogging`, and `AddCaddySite`, and the condition around
  them.

- **Removed** `AddCaddyProxy`, which gave an app a Caddy of its own. No app used it, and it could not run beside the shared
  proxy.
- **Upgrading** Publish `AddSharedCaddyProxy` from an app host of its own, even for one site, and call `AddComposeSite` in
  the app. Then add the site to the proxy on the server, as the README says.

### Meadowlark.Foundation.AppHost.Testing

- **Added** `PublishedComposeFile` publishes an app host in a test, and gives the text of its Compose file and of each
  service. Given the site's name, it also makes the pack step's checks. It keeps no password in the home folder.
  **Replaces** a test's own publish to a temporary folder, its `IDeploymentStateManager`, its search for each service in the
  file, and its checks of memory limits, ports, and service names.

### Meadowlark.Foundation.Architecture

- **Changed** `DependencyTableCheck` fails a project that references a package or a framework when its row in the dependency
  table says "no package".
- **Removed** `PackageFreeCheck`, whose list of projects had to be kept equal to the table by hand.
- **Upgrading** Write "no package" in the row of each project that was given to `PackageFreeCheck`, and delete that test. A
  project whose row already says so is now checked.

### Meadowlark.Foundation.DataProtection

- **Changed** A host does not start with a key in the `DataProtection` section that nothing reads, such as a misspelled
  `PreviousCertificates`. Before, it was ignored, so the keys that the old certificate encrypted could not be read.
- **Added** `KeyProtectionWay.OptionalSettings` names the settings that a way reads and does not require.
- **Upgrading** Remove any other setting from the `DataProtection` section. Name each optional setting of a
  `KeyProtectionWay` of your own in `OptionalSettings`.

### Meadowlark.Foundation.Hosting

- **Fixed** `AddSettings`, `SettingsReader`, and `SettingsCheck.RejectUnknownKeys` report a list or dictionary that is a
  single value, such as `Cors__AllowedOrigins=https://orders.example.com`. Before, they ignored it, so the setting had no
  effect. This applies to the settings of every package, such as `ForwardedHeaders`.
- **Upgrading** Give each value of a list its index, such as `Cors__AllowedOrigins__0`. An app with such a setting no
  longer starts, and names it. An empty value is still an empty list.
- **Added** `PlainSettings.Read` binds and checks a section in one call, as `SettingsReader.Read` does, in an app published
  with trimming or native AOT. **Replaces** the calls to `PlainSettings.Bind`, `SettingsCheck.RejectUnknownKeys`, `Check`,
  and `SettingsCheck.ThrowIfAny`.

### Meadowlark.Foundation.Jobs

- **Fixed** A timing in the `Jobs` section must be written with a colon, such as `00:00:30`. Before, `30` was read as 30
  days, so a job that failed waited that long to run again.
- **Upgrading** Write a timing in days as `30.00:00:00`.
- **Removed** `JobOnBoard`, which only `MapJobBoard` used.
- **Upgrading** Use `JobStatus`, which `IJobBoard.Snapshot` returns, or a record of the app's own.
- **Changed** A host does not start with a key in the `Jobs` section that no job reads, such as a misspelled
  `RetryAfterFailure`. Before, it was ignored, so the job kept its own timing. `Jobs:Off` no longer has a message of its own.
- **Upgrading** Remove any other setting from the `Jobs` section. The message names each one.

### Meadowlark.Foundation.Processes

- **Fixed** `IMemoryReader` is an `IDisposable`, so `using var reader = target.OpenReader(target.Executable);` compiles.
  **Replaces** a `try` and `finally` that calls `Dispose`.
- **Upgrading** Build again. A class that implements `IMemoryReader.Dispose` explicitly implements `IDisposable.Dispose`
  instead.
- **Removed** `ReadableRanges`, a set of address ranges that no reader or app used.
- **Upgrading** Copy the class into the app that needs it. It is last at 0.34.0.
- **Changed** Every search returns `SearchResult<THit>`, and every scan of one region returns `ScanResult<THit>`. The text
  of a search for pointers or children counts `hit(s)`, as that of a search for bytes does.
- **Removed** `MemorySearchResult`, `PointerSearchResult`, `ChildSearchResult`, `ChunkScanResult`, `ValueScanResult`, and
  `ChildScanResult`, which those two replace. `SearchResultText`, and the comparison operators and `CompareTo` of `PointerHit`,
  `ChildHit`, `ValueOffset`, and `ChildOffset`, which only the package used.
- **Upgrading** Write `SearchResult<nint>` for `MemorySearchResult`, `SearchResult<PointerHit>` for `PointerSearchResult`,
  and `SearchResult<ChildHit>` for `ChildSearchResult`. Their members have the same names. Write `ScanResult<long>` for
  `ChunkScanResult`, and its `Hits` for `Offsets`.

### Meadowlark.Foundation.Processes.Windows

- **Changed** The searches of the Windows reader return the `SearchResult<THit>` of `Meadowlark.Foundation.Processes`.

### Meadowlark.Foundation.Templates

- **Changed** A new repository can be deployed to a server that several sites share. Its app host calls `AddComposeSite`,
  limits each service's memory, and takes the sign-in provider's settings as parameters. It has a `deploy.yml` workflow,
  a test of its Compose file, and a README that describes the first deploy. The parameter `<product>-allowed-hosts` is now
  `site-host`.
- **Changed** In a new repository, the dependency table alone says that a slice's contracts reference no package, so the test
  that searched for the contracts projects is gone.

### Meadowlark.Foundation.Web

- **Fixed** Request validation checks the values of a dictionary, and names each field by its key, such as
  `prices[Tea].amount`. Before, it skipped them, so a request that broke their rules reached the endpoint.
- **Upgrading** In an app published with trimming or native AOT, add `[JsonSerializable]` to a JSON context for a
  dictionary that an endpoint takes, if its values have properties. The app does not start without it, and names the type.
- **Removed** `ForwardedHeaders:TrustAnyProxy`, which let any sender say who a visitor was. No deployment set it.
- **Upgrading** List the proxy in `ForwardedHeaders:KnownProxies` or `KnownNetworks`. An app or a test that still sets
  `TrustAnyProxy` does not start.
- **Changed** `ISignInLimit.AdmitAsync` takes an optional function that answers a request over the limit in place of the 429.
- **Upgrading** A class that implements `ISignInLimit` adds the parameter.
- **Removed** `MapJobBoard`. No app used it. The package no longer references `Meadowlark.Foundation.Jobs`.
- **Upgrading** Map an endpoint that returns `IJobBoard.Snapshot()`, and give it `RequireRole`, because a failure contains an
  exception's message. An app that got `Meadowlark.Foundation.Jobs` through this package references it itself.

### Meadowlark.Foundation.Web.SignIn

- **Fixed** A person who signs in too often, or whose provider cannot be reached, comes back to where they were with the
  sign-in marked as failed, as for any other failure. Before, the browser showed them the JSON of a 429 or a 500. A request
  that a script makes still gets those.

### @meadowlark-software/angular

- **Changed** The guards open the route when the session cannot be loaded, such as on a 503, so its page shows its own
  failures. Before, the navigation failed, which left the page blank when it was the app's first.
- **Upgrading** Set `whenUnavailable: 'fail'` in `provideSession` to keep what the guards did. An app that sets
  `whenUnavailable` is unaffected.
- **Fixed** The session works in Safari 17 and in Chrome and Firefox before 126, which have no `URL.parse`. Every request
  that failed with 401 there failed with a `TypeError` instead, and did not send the user to sign in.
- **Fixed** A request that fails with 401 on the sign-in page keeps the place to return to. Before, the sign-in page itself
  became that place, so signing in led back to it.
- **Fixed** `debouncedRequest` sends an input of `null` that follows `undefined`, and is idle again after the reverse.
- **Removed** `JobOnBoard`, the type of what `MapJobBoard` returned.
- **Upgrading** Declare the type that the app's endpoint returns.
- **Added** `provideFakeSession` in the testing entry point signs a user in or out with no request. The guards, `hasRole`, and
  `details` read it as they do in the app. **Replaces** `provideSession` in a test, and the test's own answer to
  `/api/session`.
- **Added** `provideFakeNavigation` in the testing entry point records the full page loads, such as one to a sign-in
  provider. **Replaces** a test's own `BrowserNavigation`.

### @meadowlark-software/angular-config

- **Changed** ESLint refuses `URL.parse`, which is newer than the browsers that Angular targets.
- **Upgrading** Call `new URL` in a `try` instead.

### @meadowlark-software/schematics

- **Changed** The specs of a new client sign a user in with `provideFakeSession`, and check a sign-in through the provider
  with `provideFakeNavigation`.

## 0.34.0 (2027-01-01)

### Every package

- **Changed** Every package is at 0.34.0, because support for Azure is removed, `Meadowlark.Foundation.AppHost` changes
  `AddCaddySite` and refuses more Compose files, and `Meadowlark.Foundation.Http` changes its total timeout; the changes
  are below.

### Meadowlark.Foundation.AppHost

- **Removed** `Meadowlark.Foundation.AppHost.Azure` is no longer published, so an app host publishes only to Docker
  Compose.
- **Upgrading** Remove the package, and publish to a Compose environment. Call `AddServiceDatabase` instead of
  `AddAzureServiceDatabase`, `PublishBehindComposeProxy` or a Caddy proxy instead of `PublishBehindContainerAppsIngress`,
  `WithCertificateDataProtection` instead of `WithKeyVaultDataProtection`, and `WithAllowedHosts` instead of
  `WithAzureAllowedHosts`. An app that is deployed on Azure can stay on 0.33.0.
- **Removed** `PublishTarget`, which was public only for that package.
- **Changed** `AddCaddySite` no longer adds a job that adds the site to the shared proxy, and no longer takes a name for
  it. The job mounted the socket that controls the proxy, so whoever could deploy one site could read every site's
  certificate and take every site's visitors. The server adds the site to the proxy instead.
- **Changed** The step `check-<site>` of `WithPackStep` refuses what the server refuses, before the images are built: a
  service that mounts the shared proxy's volume, or a file outside `/srv/<site>/` or that it can write; a setting that
  could reach past the site, such as `privileged`, `network_mode`, or `secrets`; a log driver other than `journald`; a
  network or volume that is not the site's own; and more than one service, or one that cannot be found, on the shared
  proxy's network.
- **Upgrading** Remove the first argument of `AddCaddySite`, such as `"orders-site"`. It returns the Compose environment, not
  the job. A site that the proxy serves already stays served. Add a new one on the server, as the README says, and refuse
  any Compose file there that mounts the volume `caddy_sites`. Remove the job's container with
  `docker compose up --remove-orphans`. The proxy's own Compose file is unchanged.

### Meadowlark.Foundation.DataProtection

- **Removed** `Meadowlark.Foundation.DataProtection.Azure`, with its `AzureKeyVault` way, is no longer published.
- **Upgrading** Call `SharedDataProtection.FromConfiguration` instead of `AzureKeyVaultProtection.FromConfiguration`, and set
  `DataProtection:Protection` to `Certificate`. Keys that were encrypted with a Key Vault key cannot be read after that, so
  people sign in again, and other values that the keys protect, such as stored tokens, are lost.

### Meadowlark.Foundation.Http

- **Changed** A request that takes longer than `SourceClientOptions.Timeout` throws `HttpRequestException` instead of
  `TaskCanceledException`, so a cancellation always means that the caller asked for it. **Replaces** a `catch` that tells a
  timeout from a cancellation by looking at the caller's token.
- **Changed** `SourceClientOptions.Timeout` also limits a body that the caller streams, which had no limit, so a source that
  stalled partway could hold a request forever.
- **Upgrading** For a client that streams large files, such as with `GetStreamAsync`, set a `Timeout` longer than the
  download can take. The default is 2 minutes. `HttpClient.Timeout` is no longer set from it.

### Meadowlark.Foundation.Templates

- **Changed** A new repository encrypts its data protection keys with a certificate only, and does not reference
  `Meadowlark.Foundation.DataProtection.Azure`.

## 0.33.0 (2027-01-01)

### Every package

- **Changed** Every package is at 0.33.0, because `Meadowlark.Foundation.AppHost` changes the Compose file that it
  publishes; the change is below.

### Meadowlark.Foundation.AppHost

- **Added** `WithPackStep` adds the step `pack-<site>`, which builds a site's images and packs them with its Compose file
  into `version.tar.gz`, for a server that several sites share. It needs no value of a parameter. Before it builds, it
  checks that every service has the site's prefix, a memory limit, and no port on the host. **Replaces** a script or a
  workflow step that gives Aspire stand-in values, then runs `docker save` and `tar`.
- **Added** `WithComposeSetting` gives a service an environment variable from a line that only the server's settings file
  has, with a default. **Replaces** a `${NAME:-default}` that `PublishAsDockerComposeService` writes.
- **Fixed** A service behind `AddCaddyProxy` or `AddCaddySite` no longer exposes a port that is a setting, such as
  `${ORDERS_API_PORT}`. Aspire added it for a launch profile's `https` endpoint, and nothing listened there.
- **Upgrading** Publish again, then remove such a line from the server's settings file, and the code that took the port out
  of the Compose file, if you have either.

### @meadowlark-software/schematics

- **Changed** A new client takes angular-eslint 22.9.0 and typescript-eslint 8.77.0.

### @meadowlark-software/typescript-config

- **Changed** Depends on `globals` 17.15.1.

## 0.32.0 (2026-12-30)

### Every package

- **Changed** Every package is at 0.32.0, because the proxies of `Meadowlark.Foundation.AppHost` change what they do by
  default; the change is below.

### Meadowlark.Foundation.AppHost

- **Fixed** A site stays up while a deploy replaces its service. The proxies of `AddCaddyProxy` and `AddCaddySite` hold a
  request that they cannot forward, and try again for up to 20 seconds before they answer 502. Before, they answered 502
  at once until the new container answered.
- **Upgrading** Publish and deploy each app again. A service that is down now takes 20 seconds to be answered 502, so give a
  monitor that visits the site a longer timeout, or expect it to report a timeout. A `GET` request whose connection breaks
  before the answer is sent to the service again, several times a second if it keeps breaking.

## 0.31.0 (2026-12-30)

### Every package

- **Changed** Every package is at 0.31.0, because several change what they do by default; the changes are below.

### Meadowlark.Foundation.AppHost

- **Fixed** The proxies that `AddCaddyProxy` and `AddSharedCaddyProxy` add no longer log the path, the headers, or the
  visitor's address of a request that they cannot forward. Before, while a service was down, their logs held any secret in
  a path, such as the token of a calendar feed. They still log the site, the method, and the reason.
- **Upgrading** Publish and start the proxy again. If your proxy's log has held such secrets, delete the log or replace the
  secrets.
- **Fixed** The Aspire dashboard takes no port on the host beside a proxy that `AddCaddyProxy`, `AddSharedCaddyProxy`, or
  `AddCaddySite` adds. Before, Docker opened a random one to the internet unless the app host called
  `WithDashboard(false)`.
- **Upgrading** To open the dashboard on the server, give it a port with `WithDashboard(dashboard =>
  dashboard.WithHostPort(18888))`, which Docker opens past the server's firewall.
- **Changed** The proxy that `AddCaddyProxy` adds reads its settings from a file that its entrypoint writes, and its
  command holds the site's host name and the service's address. Before, its command was `caddy reverse-proxy`.
- **Upgrading** If you change the proxy's `Command` with `PublishAsDockerComposeService`, change its `Entrypoint` too.

### Meadowlark.Foundation.Http

- **Added** `SourceClientOptions.MaxResponseBytes` limits a response's body to 32 MB by default. Reading past it throws
  `HttpRequestException`, for a body that the caller streams too. Before, a source could send without end.
- **Changed** A source client connects only to public addresses, for redirects too, unless
  `SourceClientOptions.AllowsPrivateAddresses` is set. Before, a redirect, or a link read from a source, could reach any
  service on the application's own network.
- **Upgrading** Set `AllowsPrivateAddresses` for a source on a private network, for a test that serves one on the same
  machine, or if requests go through an HTTP proxy on a private network.
- **Upgrading** If a source sends more than 32 MB, such as an archive, set a higher `MaxResponseBytes`.

### Meadowlark.Foundation.Persistence.Postgres

- **Fixed** A session that `AddPostgresSessions` stores can be read only from its own row. Before, someone who could write
  to the table could copy another person's session into their own and be signed in as them.
- **Upgrading** Every stored session ends once, when the new version starts, and people sign in again.

### Meadowlark.Foundation.Web

- **Added** `ISignInLimit` counts a sign-in request that no endpoint answers against the limit of
  `RateLimits:SignInPermitsPerMinute`, such as one that an authentication handler answers before the rate limits run.

### Meadowlark.Foundation.Web.SignIn

- **Fixed** Returning from the provider is limited to `RateLimits:SignInPermitsPerMinute` times a minute for each address,
  10 by default, and is answered 429 after that. Before, one started sign-in could be returned from without end, and each
  return called the provider and wrote to the log.
- **Upgrading** If many people sign in from one address, such as an office, raise `RateLimits:SignInPermitsPerMinute`. It
  already limited how many could start to sign in.

## 0.30.0 (2026-12-29)

### Every package

- **Changed** Every package is at 0.30.0, because the proxies of `Meadowlark.Foundation.AppHost` run a newer version of
  Caddy; the changes are below.

### Meadowlark.Foundation.AppHost

- **Added** `WithComposeMemoryLimit` limits the memory of a resource published to Docker Compose, so one app cannot use up
  the memory of a server that others share. It does nothing on Azure.
- **Changed** The proxies that `AddCaddyProxy` and `AddSharedCaddyProxy` add, and the job that `AddCaddySite` adds, run
  Caddy 2.11. Before, they ran 2.10, which no longer gets security fixes. A tag that the app host sets with
  `WithImageTag` is kept.
- **Upgrading** If you set the Caddy tag to `2.11` yourself, you can remove that line.
- **Fixed** A service behind `AddCaddyProxy` or `AddCaddySite` takes no port on the server when it calls
  `WithExternalHttpEndpoints`. Before, Docker opened a random port for it, past the server's firewall, so visitors could
  reach the service without the proxy.
- **Upgrading** If something other than the proxy uses that port, add it with `PublishAsDockerComposeService`, which is
  kept, such as `service.Ports.Add("127.0.0.1:5000:8080")`.
- **Fixed** The README says how the commands on a server get the app's settings: name the file `.env`, or add
  `--env-file` to each command. Before, its commands ran with empty settings beside a file such as `.env.production`.

### Meadowlark.Foundation.DataProtection

- **Fixed** `IDataProtectionKeyStock.Fill`, which the Postgres migration job calls, throws an `InvalidOperationException`
  when unexpired keys in the store cannot be decrypted and no active key can be. Before, it counted them by their dates
  and succeeded, and the services started with no key that they could use. If an active key can be decrypted, it logs a
  warning, and the others do not count toward the year of keys.
- **Upgrading** If the migration job now fails with this message, restore the certificate or vault key that encrypted the
  keys, such as in `DataProtection:PreviousCertificates`. If you do not need what the keys protected, delete them from the
  store instead.
- **Upgrading** The process that stores the keys now decrypts them too. If you gave its identity a Key Vault role of your
  own that can only wrap, allow it to unwrap. The role that `WithKeyVaultDataProtection` assigns allows both.

### Meadowlark.Foundation.DataProtection.Azure

- **Changed** The docs of `AzureKeyVaultProtection.Way` say that the process that stores the keys needs permission to
  unwrap as well as wrap.

## 0.29.0 (2026-12-29)

### Every package

- **Changed** Every package is at 0.29.0, because the server that `AddServiceDatabase` of `Meadowlark.Foundation.AppHost`
  adds runs a version of Postgres that the package sets, and `FileFormat.Parse` of `Meadowlark.Foundation.FileFormats`
  returns the problems in a file instead of throwing an exception; the changes are below.

### Meadowlark.Foundation.AppHost

- **Added** `AddSharedCaddyProxy` and `AddCaddySite`, for several apps on one server, each published to its own Docker
  Compose file, behind one Caddy proxy. Each app adds, updates, and removes its own site while the proxy serves the others.
  `AddCaddyProxy` is unchanged, for a server with one site. To move an app from it, publish `AddSharedCaddyProxy` from an
  app host of its own and call `AddCaddySite` instead; the shared proxy gets new certificates.
- **Added** `PublishAsComposeJob`, for a resource that runs once and exits when it is published to Docker Compose.
  `ComposeJobStart.OnDeploy` runs it with each `docker compose up`, and `ComposeJobStart.OnRequest` only with
  `docker compose run`, by hand or from the server's cron. Without it, `WithServicesRestartedUnlessStopped` has Docker
  start such a resource again forever, unless another service waits for it to complete.
- **Changed** The server that `AddServiceDatabase` adds runs Postgres 18.7, a version that this package sets. Before, it
  ran the version that Aspire's package named, 18.6 in Aspire 17.0.2, so an update of Aspire could have moved it to a
  major version that cannot open an existing volume. A tag that the app host sets with `Server.WithImageTag` is kept.
- **Upgrading** Nothing to change: Postgres 18.7 opens a volume that 18.6 wrote. If you set a tag of Postgres 17 or
  earlier with `Server.WithImageTag`, the volume is not mounted where that version keeps its data; the remarks of
  `AddServiceDatabase` say what to call instead.

### Meadowlark.Foundation.Architecture

- **Added** `CommittedSecretsCheck` fails when a file that git would commit holds what looks like a secret, such as a
  private key, an API key, or a database password for another host. It names the file, the line, and the kind of secret,
  never its text. It needs git, and tests that run in a repository. It can replace a test of your own that searches the
  files `git ls-files` lists.

### Meadowlark.Foundation.DataProtection

- **Added** A project that references this package directly, with implicit usings on, calls registration methods such as
  `AddDataProtectionKeyStock` with no `using`. To turn that off, remove the `Using` item
  `Meadowlark.Foundation.DataProtection.DependencyInjection`.

### Meadowlark.Foundation.FileFormats

- **Changed** `IFileFormat<T>.Parse` returns a `FileReading<T>`, which is `Read`, with the value, or `Refused`, with a
  message that lists every problem. It no longer throws `InvalidDataException` for a problem in the file, and `T` is no
  longer covariant.
- **Added** `FileReading<T>.OrThrow` returns the value, or throws an `InvalidDataException` with that message. Use it for
  a file whose mistake is a bug, such as one the application ships.
- **Upgrading** Where you catch `InvalidDataException` to show its message, switch on what `Parse` returns instead. Add
  `.OrThrow()` to every other call, which then behaves as before.

### Meadowlark.Foundation.Hosting

- **Added** A project that references this package directly, with implicit usings on, calls registration methods such as
  `AddSettings` with no `using`. To turn that off, remove the `Using` item
  `Meadowlark.Foundation.Hosting.DependencyInjection`.

### Meadowlark.Foundation.Http

- **Added** A project that references this package directly, with implicit usings on, calls registration methods such as
  `AddSourceClient` with no `using`. To turn that off, remove the `Using` item
  `Meadowlark.Foundation.Http.DependencyInjection`.

### Meadowlark.Foundation.Jobs

- **Added** A project that references this package directly, with implicit usings on, calls registration methods such as
  `AddScheduledJob` with no `using`. To turn that off, remove the `Using` item
  `Meadowlark.Foundation.Jobs.DependencyInjection`.

### Meadowlark.Foundation.Persistence.Postgres

- **Added** A project that references this package directly, with implicit usings on, calls registration methods such as
  `AddPostgresContext` with no `using`. To turn that off, remove the `Using` item
  `Meadowlark.Foundation.Persistence.Postgres.DependencyInjection`.

### Meadowlark.Foundation.Platform

- **Added** A project that references this package directly, with implicit usings on, calls registration methods such as
  `AddPlatformServices` with no `using`. To turn that off, remove the `Using` item
  `Meadowlark.Foundation.Platform.DependencyInjection`.

### Meadowlark.Foundation.Processes.Windows

- **Added** A project that references this package directly, with implicit usings on, calls registration methods such as
  `AddWindowsProcessServices` with no `using`. To turn that off, remove the `Using` items
  `Meadowlark.Foundation.Processes.Windows.DependencyInjection` and
  `Meadowlark.Foundation.Processes.Windows.Input.DependencyInjection`.

### Meadowlark.Foundation.ServiceDefaults

- **Added** A project that references this package directly, with implicit usings on, calls registration methods such as
  `AddServiceDefaults` with no `using`. To turn that off, remove the `Using` item
  `Meadowlark.Foundation.ServiceDefaults.DependencyInjection`.

### Meadowlark.Foundation.Templates

- **Added** A new repository's architecture tests run `CommittedSecretsCheck`. Run `git init` before the first
  `dotnet test`, if the repository is not in git yet.
- **Changed** The hosts and the persistence projects of a new repository have no `using` for the registration methods of
  a package that they reference directly.

### Meadowlark.Foundation.Web

- **Added** A project that references this package directly, with implicit usings on, calls registration methods such as
  `AddWebDefaults` with no `using`. To turn that off, remove the `Using` item
  `Meadowlark.Foundation.Web.DependencyInjection`.

### Meadowlark.Foundation.Web.SignIn

- **Added** A project that references this package directly, with implicit usings on, calls registration methods such as
  `AddOpenIdSignIn` with no `using`. To turn that off, remove the `Using` item
  `Meadowlark.Foundation.Web.SignIn.DependencyInjection`.

## 0.28.0 (2026-12-28)

### Every package

- **Changed** Every package is at 0.28.0, because the request spans of `Meadowlark.Foundation.ServiceDefaults` write
  `url.query` without its leading `?`, and the server that `AddServiceDatabase` of `Meadowlark.Foundation.AppHost` adds
  creates the database when published to Docker Compose; the changes are below.

### @meadowlark-software/schematics

- **Changed** A new client takes Angular 22.3.4 and Angular CLI 22.3.2.

### Meadowlark.Foundation.AppHost

- **Changed** Depends on `Aspire.Hosting` and its integrations 17.0.2.
- **Fixed** Published to Docker Compose, the server that `AddServiceDatabase` adds creates the service's database on its
  first start, from `POSTGRES_DB`. Before, nothing created it, so the migration job stopped on an empty volume. A
  `POSTGRES_DB` that the app host sets is kept.
- **Upgrading** If you set `POSTGRES_DB` to the database's name yourself, you can remove that line. If a script in the
  server's `/docker-entrypoint-initdb.d` creates the database, remove that statement, because the database then exists.

### Meadowlark.Foundation.AppHost.Azure

- **Changed** Depends on `Aspire.Hosting` and its Azure integrations 17.0.2.

### Meadowlark.Foundation.AppHost.Testing

- **Changed** Depends on `Aspire.Hosting.Testing` 17.0.2.

### Meadowlark.Foundation.ServiceDefaults

- **Changed** Depends on OpenTelemetry 1.22.0. The `url.query` attribute of a request's span no longer starts with `?`, such
  as `a=Redacted` in place of `?a=Redacted`.
- **Upgrading** If a trace query or an alert matches the leading `?` of `url.query`, remove it.

### Meadowlark.Foundation.Templates

- **Changed** A new repository takes Aspire 17.0.2.

## 0.27.0 (2026-12-28)

### Every package

- **Changed** Every package is at 0.27.0, because `WithClient` of `Meadowlark.Foundation.AppHost` no longer deploys a client
  that has its own Dockerfile; the changes are below.

### Meadowlark.Foundation.AppHost

- **Fixed** `WithClient` no longer deploys the client as an app of its own when `ClientOptions.PublishDockerfile` is set.
  The image only holds files, so that app exited at once, and `WithRevisionCheck` waited for it. The client's files are
  still copied into the service's image.
- **Upgrading** If you set `PublishDockerfile` and have deployed to Azure Container Apps, delete the container app named
  after the client by hand once you have deployed again. A deployment does not delete an app that it no longer declares.
- **Upgrading** If you set `HasEntrypoint` to `false` on the client's `DockerfileBuildAnnotation` yourself, you can remove
  that line.

### Meadowlark.Foundation.AppHost.Azure

- **Added** `WithFloodShutOff` makes `aspire publish` write a Bicep template that stops a service's container app when it
  sends too much data or takes too many requests in six hours. It can also warn an action group at lower limits. You
  apply the template by hand; `docs/flood-shut-off.md` in the repository says how, and how to start the app again.

## 0.26.0 (2026-12-26)

### Every package

- **Changed** Every package is at 0.26.0, because two warnings of `Meadowlark.Foundation.Web` no longer name the request's
  path; the changes are below.

### Meadowlark.Foundation.ServiceDefaults

- **Changed** The docs of `ServiceDefaultSettings.SecretPaths` list everything that keeps such a path out of the console
  and other log providers. Besides the level of `Microsoft.AspNetCore`, leave `IncludeScopes` off.

### Meadowlark.Foundation.Web

- **Fixed** The warnings for a refused cross-site request and for a 503 from an unavailable dependency no longer write a
  secret in the request's path, such as a private feed's token, to every log provider. The 503's names the route instead,
  such as `/api/calendar/{token}`. The cross-site refusal's names neither, because it comes before routing.
- **Upgrading** If a log query or an alert reads `Path` from either warning, read `Route` from the 503's, and the
  `RequestPath` scope that ASP.NET Core adds from the cross-site refusal's.

## 0.25.0 (2026-12-26)

### Every package

- **Changed** Every package is at 0.25.0, because a load reloaded in an effect no longer makes the effect depend on the
  signals its request reads; the changes are below.

### @meadowlark-software/angular

- **Added** `loadable`, `pagedLoadable`, `action`, and `debouncedRequest` accept a request that returns a promise.
- **Added** `reloadOnChange` loads a value whenever its argument changes.
- **Added** `clipboardCopy` copies text to the clipboard and says whether it succeeded.
- **Added** `focusHeadingOnNavigation` moves the focus to each new page's heading, so that a screen reader announces the
  page.
- **Changed** `reload`, `loadMore`, and an action's `run` can be called in an effect. The effect no longer runs again when
  a signal that the request reads changes, or when the action ends.
- **Upgrading** If an effect that calls `reload` relied on a signal that only the request reads, read that signal in the
  effect, or pass it as the argument with `reloadOnChange`.

### @meadowlark-software/schematics

- **Added** A new client moves the focus to each new page's heading.

### Meadowlark.Foundation.AppHost.Azure

- **Added** `WithRevisionCheck` makes `aspire deploy` fail if a container app's new revision does not start. Without it,
  the deployment succeeds and the old revision keeps serving. **Replaces** a script that waits for the new revisions to
  start.
- **Added** `RunContainerAppJobOnDeploy` runs a Container Apps job on each deployment and waits for it to succeed.
  **Replaces** a script that starts the job after a deployment.

### Meadowlark.Foundation.ServiceDefaults

- **Added** `ServiceDefaultSettings.SecretPaths` hides the secret part of a path, such as a private feed's token, in
  exported logs and traces. **Replaces** a filter or processor of your own that does the same.

## 0.24.0 (2026-12-25)

### Every package

- **Changed** Every package is at 0.24.0, because `meadowlark-messages` and the schematics write different output on
  Windows; the changes are below.

### @meadowlark-software/angular-config

- **Fixed** On Windows, `meadowlark-messages` prints paths with forward slashes, such as `src/app/page.ts`, as it does on
  other systems.

### @meadowlark-software/schematics

- **Fixed** On Windows, `ng-new` and `slice` write files with LF line endings. They used to write CRLF, which the client's
  own `npm run check` rejects.

### Meadowlark.Foundation.Persistence.Postgres.Testing

- **Changed** The test server is ready sooner, because it is asked every 100 milliseconds whether it has started instead of
  every second. Each test's database is also copied faster.
- **Upgrading** The server's image must be Postgres 15 or later.

### Meadowlark.Foundation.Processes

- **Changed** Searches are faster. In 8 MiB of code, `BytePattern.FindFirst` and `ModuleScanner` take less than a tenth
  of the time. The pointer and child searches of `ChunkedScan` and `RegionSearch` also take less time.
- **Added** `LoadedModule.WithBuildReadOnDemand` creates a module whose `Build` is read the first time it is needed.
- **Changed** `ModuleScanner` reads every chunk into one buffer with `IMemoryReader.Read`, instead of a new array for each
  with `ReadBytes`.
- **Upgrading** An `IMemoryReader` of your own that you give to `ModuleScanner`, such as a test double, must implement
  `Read(nint, Span<byte>)`. A test double that sets up only `ReadBytes` no longer supplies the bytes. A mocking library
  usually cannot fill a span, so write that double by hand.

### Meadowlark.Foundation.Processes.Windows

- **Changed** A read asks Windows about its region only if it fails, to name the reason, instead of before it starts. Asking
  about a large region took much longer than reading from it. Small reads outside a pass take about half the time, or a small
  fraction of it in a region of hundreds of megabytes, and searches and read passes are faster too. A failed read makes one
  more system call, and takes longer.
- **Changed** Within a read pass, `IsMapped` reads the address's page, which later reads reuse, and asks Windows only if that
  fails. This is much faster in a large region. It is slower for an address that is not mapped, and for checking many pages
  of a small region without reading them.
- **Changed** `IMemoryReadCounter` counts fewer queries, because a read that succeeds makes none.
- **Changed** A read that crosses more than 256 regions succeeds if all of them are readable. It used to fail.
- **Changed** A read pass no longer allocates memory for each region it reads from.
- **Changed** Opening a process no longer reads each module's file version. `LoadedModule.Build` reads it when you first get
  it, so opening takes about a third of the time.
- **Upgrading** If a target's files can be replaced while it runs, such as by an updater, get each `Build` you need right after
  you open the process. Read later, it can be the new file's version, or `null` if the file is gone.
- **Changed** `ReadPointer` allocates nothing unless it fails, and within a read pass takes about a quarter of the time.

### Meadowlark.Foundation.Templates

- **Changed** A new repository's test projects turn off dynamic profile-guided optimization and concurrent garbage
  collection, so that short test runs use less processor time.

## 0.23.0 (2026-12-23)

### Every package

- **Changed** Every package is at 0.23.0, because `Meadowlark.Foundation.Processes` no longer exposes the helpers its
  searches divide their work with; the changes are below.

### Meadowlark.Foundation.Build

- **Fixed** `MF0013` no longer counts a union's cases as constructor parameters, so a union can have more than six cases. A
  constructor in the union's body still counts.
- **Changed** `MF0001` also checks the name of a union, which it used to skip.
- **Upgrading** Rename each union `MF0001` now reports, such as `IOMessage` to `IoMessage`.

### Meadowlark.Foundation.Hosting

- **Added** `PlainSettings.Bind` and `SettingsCheck.RejectUnknownKeys<TSettings>` read and check settings in an app published
  with trimming or native AOT, for a record of single values and lists of text.
- **Changed** `AddSettings` and `SettingsReader` are also marked as unavailable with native AOT, which only an app
  published that way is told.
- **Changed** `SettingsCheck.Problems` returns a copy of the problems recorded so far. A list read earlier used to grow as
  later checks ran.
- **Upgrading** Read `SettingsCheck.Problems` after the last check, not before.

### Meadowlark.Foundation.Jobs

- **Added** The package works in an app published with native AOT.

### Meadowlark.Foundation.Platform

- **Changed** `JsonDefaults.Options` is marked as unavailable with trimming and native AOT, which only an app published that
  way is told. `JsonDefaults.Apply` works there.

### Meadowlark.Foundation.Processes

- **Removed** `ScanMerge`, `ScanRun`, `ScanRunPart`, `ScanSchedule`, and `ScanShare`, which only the package's own
  searches used.
- **Upgrading** Search with the methods of `RegionSearch`, which divide the work between workers and merge the hits.

### Meadowlark.Foundation.Processes.Windows

- **Fixed** Within a read pass, `IsMapped` reuses the regions already found readable, as reads do. It used to ask Windows
  every time.

### Meadowlark.Foundation.Web

- **Added** An app that uses minimal APIs can be published with native AOT. The README says what the app must do. An
  endpoint that takes a type whose validation rules may be missing stops the start.
- **Changed** `MapApi` and `ValidateRequests` do not check a parameter, property, or type marked `[SkipValidation]`. The mark
  used to be ignored.
- **Changed** A setting with a value of the wrong kind, such as text for a number, stops the start with a shorter message,
  which names its key.
- **Upgrading** Remove `[SkipValidation]` from what `MapApi` must check.
- **Added** `SignInSettings.IsPersistent` keeps the session's cookie after the browser closes, until the session ends. The
  default is still to end the session with the browser.
- **Changed** The warning logged at startup when sign-outs are kept in the process also says that a restart forgets them.

### Meadowlark.Foundation.Web.SignIn

- **Added** The package works in an app published with native AOT.
- **Added** `OpenIdSignInSettings.AllowedPeople` lists who may sign in, by verified email address or by the provider's
  `sub`. It is checked at sign-in and on each request, so a person taken off it loses their sessions when the app restarts.
  Without it, everyone the provider signs in is still let in.
- **Fixed** A person whose sign-in fails in an event, such as one `AllowedPeople` or the service's own `OnTokenValidated`
  refuses, returns to the path they started from. The browser used to go to `/`.

## 0.22.0 (2026-12-22)

### Every package

- **Changed** Every package is at 0.22.0, because the OpenAPI document has new paths for controllers mapped on a route
  group; the additions and fixes are below.

### @meadowlark-software/angular

- **Changed** A failure is worded one way everywhere, by reason: `provideFailureWords`, `pageLoad`, and the new `words`
  option of `action` take the same table. The app's words now apply to loads too, so a page words only what it says
  differently.
- **Changed** `action` and `pageLoad` throw when they are created if a failure would show nothing. A failed action with no
  words used to show no message.
- **Changed** `PagedLoadable.state` is a `LoadState` that stays ready with the rows while a later page loads or fails, so
  `pageLoad` works with it. `moreFailure` holds a later page's failure.
- **Changed** `RequestState` is a `LoadState` or `idle`; its `working` is now `loading`.
- **Added** `injectFailureWords` returns the words as a function, which `serverErrorsOf` takes to word a failure that names
  no field.
- **Removed** `PageState`, `LoadFailureWords`, `describeFailure`, `describeLoadFailure`, and `FAILURE_WORDS`.
- **Upgrading** In `action`, rename `done` to `onDone`, and replace `failed: (failure) => text` with
  `words: { failed: () => text }`, or with `onFailed` if it returned `null`. Pass `provideFailureWords` a table with a
  `failed` entry instead of a function. Read `problem()` instead of `failure()` from `pageLoad`; it is `null`, not an empty
  string, when there is none. Replace a debounced request's `'working'` with `'loading'`. For a paged load, read
  `moreFailure()` for a failure after the first page. Each of these fails to compile until it is changed, except a paged
  load's.
- **Added** `Session.signInFailed` is `true` when the browser has just come back from the provider without signing in, so
  the sign-in page can say so. It needs `Meadowlark.Foundation.Web.SignIn` 0.22.0.
- **Fixed** `pagedLoadable` loads the first page again when the API refuses a cursor as `badCursor`. It used to send the
  same cursor on every retry.
- **Fixed** A polling `loadable` waits as long as a failed load's `Retry-After` says, if that is longer than `everyMs`.
- **Changed** The TSDoc, README, and error messages are shorter and clearer.

### @meadowlark-software/angular-config

- **Changed** The README, lint messages, and help text of `meadowlark-messages` are shorter and clearer.

### @meadowlark-software/schematics

- **Changed** A new client words failures with `provideFailureWords`, and a slice's page keeps its list when the next page
  fails to load.
- **Added** A new client shows the signed-in user's name and a button that signs them out, and its sign-in page says when
  signing in through the provider failed.
- **Changed** The README, error messages, and comments in the generated files are shorter and clearer.

### @meadowlark-software/typescript-config

- **Changed** The README and lint messages are shorter and clearer.

### Meadowlark.Foundation.AppHost

- **Changed** `AddCaddyProxy` sets the service's `AllowedHosts` to the site's host name, unless `WithAllowedHosts` sets
  others. The published service used to refuse to start until the name was given twice.
- **Fixed** An app host no longer gets warning NU1903. The package brings in `YamlDotNet` 18.1.2 instead of the 18.1.0
  that `Aspire.Hosting` requires, which has a high-severity advisory (GHSA-r5w3-c3gf-w53h).
  `Meadowlark.Foundation.AppHost.Azure`, which depends on this package, gets the fix too.
- **Changed** The XML docs, README, and exception messages are shorter and clearer.

### Meadowlark.Foundation.AppHost.Azure

- **Changed** `WithAzureAllowedHosts` includes each name given to `WithCustomDomain`, so it need not be repeated.
- **Changed** The XML docs, README, and exception messages are shorter and clearer.

### Meadowlark.Foundation.AppHost.Testing

- **Added** `ProjectHost.BuildPublishedAsync` builds the app host's model as published, finds the resource by name, and
  builds its host, in one call. `ProjectHostOptions.AppHostArguments` holds the app host's own arguments.
- **Added** `ProjectHostOptions.DeploymentValues` holds the values that the deployment sets and the app host does not.
- **Fixed** A test project no longer gets warning NU1903. The package brings in `YamlDotNet` 18.1.2 instead of the
  vulnerable 18.1.0 that `Aspire.Hosting` requires.
- **Changed** The XML docs, README, and exception messages are shorter and clearer.

### Meadowlark.Foundation.Architecture

- **Added** `ArchitectureAssert`, from `Meadowlark.Foundation.Architecture.Xunit`. It works with any test framework, and
  throws an `ArchitectureCheckFailedException`.
- **Changed** Each check reads the disk and allows no exceptions unless told otherwise. The file system is now the last
  argument, and `RegistrationCheck` takes its composers after its exceptions.
- **Removed** `Meadowlark.Foundation.Architecture.Xunit` is no longer published.
- **Upgrading** Reference this package instead of `Meadowlark.Foundation.Architecture.Xunit`, and remove
  `using Meadowlark.Foundation.Architecture.Xunit;`.
- **Upgrading** Remove the file system from the start of each check's arguments, and `[]` where a check has no
  exceptions: `new SolutionCheck(RepositoryRoot.Path, "Concerts.slnx")`. Name the `composers` argument of a
  `RegistrationCheck` that has one.
- **Changed** The XML docs, README, and violation messages are shorter and clearer.

### Meadowlark.Foundation.Build

- **Fixed** The message for each banned member of `Environment` names the member of `IEnvironment` to use, or says what to
  do when there is none, such as for `SetEnvironmentVariable`.
- **Changed** The constructor that the `MF0008` code fix writes has the summary "Initializes a new instance of the `T`
  class."
- **Changed** The README and analyzer messages are shorter and clearer.

### Meadowlark.Foundation.Commands

- **Changed** The XML docs and README are shorter and clearer.

### Meadowlark.Foundation.DataProtection

- **Changed** The XML docs, README, exception messages, and log messages are shorter and clearer. Log placeholders are
  unchanged.
- **Fixed** The documentation says to keep a rotated certificate for up to 15 months, not a year at most, because keys
  can last longer than a year.

### Meadowlark.Foundation.DataProtection.Azure

- **Changed** The XML docs, README, and exception messages are shorter and clearer.

### Meadowlark.Foundation.FileFormats

- **Changed** The XML docs, README, and exception messages are shorter and clearer.

### Meadowlark.Foundation.Hosting

- **Changed** The XML docs, README, and exception messages are shorter and clearer.

### Meadowlark.Foundation.Http

- **Changed** The XML docs, README, and exception messages are shorter and clearer.

### Meadowlark.Foundation.Jobs

- **Removed** `JobSettings.Off`. `Jobs:<name>:Enabled` is the one setting that disables a job.
- **Upgrading** Replace each `Jobs:Off:0=<name>` with `Jobs:<name>:Enabled=false`. A host that still has `Jobs:Off` does
  not start, and names the setting to use.
- **Changed** The XML docs, README, exception messages, and log messages are shorter and clearer. Log placeholders are
  unchanged.

### Meadowlark.Foundation.Persistence.Postgres

- **Changed** The XML docs, README, exception messages, and log messages are shorter and clearer. Log placeholders are
  unchanged.
- **Fixed** The documentation no longer says that a migration job whose role check fails changes nothing; the migrations
  have already run by then.

### Meadowlark.Foundation.Persistence.Postgres.Testing

- **Added** `MigratedDatabase` runs a service's own migration job on a test's database, and says what the application
  role may do there.
- **Changed** `TestDatabase<TContext>` is now an abstract class that takes the service's own registration, so a test's
  tables have the service's names. The tables come from the context's migrations, or from its model if it has none, and
  are created once for each derived class.
- **Added** `TestDatabase<TContext>.CreateScopeAsync` creates a scope of the services the registration adds.
- **Removed** `TestDatabase<TContext>.SnakeCaseNames`. The registration sets the names.
- **Upgrading** Derive a class for each context, such as
  `internal sealed class OrdersDatabase() : TestDatabase<OrdersContext>((builder, database) => builder.AddOrdersPersistence(database));`,
  and use it in place of `TestDatabase<OrdersContext>`. If the registration names a `MigrationsAssembly`, reference the
  project that builds it from the test project.
- **Changed** The XML docs, README, and exception messages are shorter and clearer.

### Meadowlark.Foundation.Platform

- **Added** `IEnvironment` has `ProcessPath`, `Is64BitOperatingSystem`, `OsVersion`, `MachineName`, `UserName`, and
  `UserDomainName`, which `Meadowlark.Foundation.Build` bans on `Environment`.
- **Upgrading** Add these properties to your own implementations of `IEnvironment`, if you have any.
- **Changed** The XML docs, README, and exception messages are shorter and clearer.

### Meadowlark.Foundation.Platform.Testing

- **Added** `InMemoryEnvironment` reports the new properties of `IEnvironment` from `InMemoryEnvironmentOptions`.
- **Changed** The XML docs, README, and exception messages are shorter and clearer.

### Meadowlark.Foundation.Processes

- **Changed** The XML docs, README, and exception messages are shorter and clearer.
- **Fixed** `RegionSearch`, and the `IMemoryReader` searches that use it, no longer skip the end of the regions while
  reporting `StoppedAtBudget` as `false`. The bytes that consecutive chunks share counted toward the budget, so a search
  could stop before its last chunks, even with the default budget. `BytesScanned` includes those shared bytes, so it can
  be greater than the budget.
- **Fixed** `ChunkedScan.FindChildren` and `RegionSearch.FindChild` find a child whose start and pointer are on either
  side of the point where the next chunk begins. Such a child was missed.

### Meadowlark.Foundation.Processes.Windows

- **Changed** `PatchedInputComposer.Open` returns only the session, which closes the target process once it has restored
  every patch.
- **Upgrading** Replace `var (writable, session) = composer.Open(...)` with `using var session = composer.Open(...)`, and
  remove the code that disposes the process.
- **Changed** The XML docs, README, and exception messages are shorter and clearer.
- **Fixed** An elevated process now enables `SeDebugPrivilege` when Windows denies it access to a target. The request
  left out the flag that enables the privilege, so the privilege could stay disabled while the note said it was enabled.
- **Fixed** Disposing a `PatchedInputSession` restores every patch it can, even if one fails, and then
  throws the first failure. A restore that failed can be tried again: `RemotePatch.Restored` is `true` only once the
  original bytes are written back.
- **Fixed** `IRemotePatcher.Apply` writes the original bytes back if its write fails partway.
- **Fixed** A session checks an export that `user32.dll` forwards to another module against that module's image, not
  `user32.dll`'s.
- **Fixed** `FindWindow`'s messages name the process ID instead of the type of its handle.

### Meadowlark.Foundation.ServiceDefaults

- **Changed** The XML docs, README, and exception messages are shorter and clearer.

### Meadowlark.Foundation.Templates

- **Added** `scripts/add-slice.sh` in a new repository adds a slice, with its calls in the hosts, its endpoints in the
  API document, and its page in the client.
- **Added** A new repository's architecture tests fail when the API does not map a slice's endpoints.
- **Fixed** A new repository's architecture tests build the API first. Run on their own, they used to check the document of
  an earlier build, and so pass on an API that had changed.
- **Changed** A new repository's host tests and a new slice's repository tests use `ProjectHost.BuildPublishedAsync` and
  `TestDatabase`, in place of code of their own.
- **Changed** The README, and the comments and documentation in the generated files, are shorter and clearer.

### Meadowlark.Foundation.Web

- **Fixed** The OpenAPI document gives a controller mapped on a route group, such as with `app.MapApi().MapControllers()`,
  the path it answers on. It used to leave out the group's prefix, such as `/api`.
- **Upgrading** If you map controllers on a route group, update the kept OpenAPI document and regenerate the client's
  types. Remove a convention that only added the prefix to controllers' routes, and map them with
  `app.MapApi().MapControllers()`.
- **Changed** The XML docs, README, exception messages, and log messages are shorter and clearer. Log placeholders are
  unchanged.
- **Fixed** The README no longer says that HTTPS is required; the app sends HSTS and marks its cookies `Secure`.

### Meadowlark.Foundation.Web.SignIn

- **Added** When a sign-in through the provider fails or is canceled, the browser returns with a cookie,
  `sign-in-failed`, that lasts a minute and that `Session.signInFailed` in `@meadowlark-software/angular` reads.
- **Changed** The XML docs, README, exception messages, and log messages are shorter and clearer. Log placeholders are
  unchanged.

### Meadowlark.Foundation.Web.Testing

- **Changed** The XML docs, README, and exception messages are shorter and clearer.

## 0.21.0 (2026-12-21)

### Every package

- **Changed** Every package is at 0.21.0, because `IPersonSignOuts` moved, `IPersonSessions` is gone, the session's
  OpenAPI tag is now `Session`, jobs and the outbox are traced, the paging types moved to
  `Meadowlark.Foundation.Platform`, and `WithClient` returns the service's builder; the additions and fixes are below.

### Meadowlark.Foundation.AppHost

- **Changed** `WithClient` returns the service's builder, not the client's, so settings chained after it go to the
  service, which is deployed, and takes the client's own settings in `configureClient`.
- **Upgrading** Move what you set on the builder `WithClient` returned, or read from it, into `configureClient`, such as
  `configureClient: client => client.WithEnvironment("API_URL", api.GetEndpoint("http"))`. Look for settings chained
  after the call: most still compile, and now go to the service.

### Meadowlark.Foundation.AppHost.Testing

- **Added** `ProjectHost.BuildAsync` checks that the host can make every service it registers, and names each it cannot:
  one whose dependency is not registered, or a singleton that depends on a scoped service. **Replaces** a test that
  builds the host with `ValidateOnBuild` and `ValidateScopes`.
- **Upgrading** Fix the registrations a `ProjectHost` test now names; they fail where the host runs, when first needed.
  Remove a test of your own that only builds a host with `ValidateOnBuild` and `ValidateScopes`, once a `ProjectHost`
  test covers that host.

### Meadowlark.Foundation.Hosting

- **Added** `IPersonSignOuts`, which was in `Meadowlark.Foundation.Web`, so the package that keeps the sessions can end
  them.

### Meadowlark.Foundation.Http

- **Added** The package: `AddSourceClient` registers a typed client for a third-party source, with a `User-Agent` that
  names a contact, retries of a source's own failures but never of a 4xx or a request that changes something, and
  timeouts. **Replaces** `AddStandardResilienceHandler`, which retries 408 and 429, a retry policy of your own, and a
  `User-Agent` set where the client is registered.

### Meadowlark.Foundation.Jobs

- **Added** Each pass of a scheduled job, and the run of a run-once job, is a span on the `Meadowlark.Foundation.Jobs`
  activity source, so what the job does, such as its database commands, is one trace. A failure is on the span.
  **Replaces** an `ActivitySource` of a job's own, and its `AddSource`.

### Meadowlark.Foundation.Persistence.Postgres

- **Changed** `Page` and `PageRequest` are in `Meadowlark.Foundation.Platform`, and `OkOrBadCursor` is in
  `Meadowlark.Foundation.Web`, so a service and its endpoints can page without this package.
- **Upgrading** Add `using Meadowlark.Foundation.Platform;` where `Page` or `PageRequest` is used, and
  `using Meadowlark.Foundation.Web;`, with that package, where `OkOrBadCursor` is.
- **Added** Each delivery of an outbox event is a span on the `Meadowlark.Foundation.Persistence.Postgres` activity
  source, within the span of the delivery job's pass.
- **Changed** `AddPostgresSessions` registers `IPersonSignOuts`, which deletes the person's sessions. Signing out then
  ends all of them on every instance, with no shared `IDistributedCache`, and no request reads one.
- **Removed** `IPersonSessions`, whose work `IPersonSignOuts` now does.
- **Upgrading** Replace `IPersonSessions.EndAllAsync` with `IPersonSignOuts.SignOutEverywhereAsync`, which returns no
  count and does not join the caller's transaction: call it after saving what bars the person.
- **Upgrading** Remove a shared `IDistributedCache` that was registered only for sign-outs, if the sessions are kept
  with `AddPostgresSessions`. Empty the `sessions` table as you upgrade if you had one, which signs everyone out: a
  session that only the cache refused, and that no browser has used since, would otherwise stand again until it lapses.

### Meadowlark.Foundation.Platform

- **Added** `Page` and `PageRequest`, which were in `Meadowlark.Foundation.Persistence.Postgres`.

### Meadowlark.Foundation.Platform.Testing

- **Added** `RecordedResponses`, an `HttpMessageHandler` that answers a client with recorded responses and keeps its
  requests. **Replaces** a stub `HttpMessageHandler` of your own.

### Meadowlark.Foundation.ServiceDefaults

- **Changed** `AddServiceDefaults` traces the Foundation packages' activity sources, as it already exported their
  meters.
- **Upgrading** Remove a span of your own that only wraps a whole job pass, or keep it as a child of the new one.

### Meadowlark.Foundation.Templates

- **Changed** A new repository's list of notes is read a page at a time, by keyset, where it was cut off at 100. Its
  services project references `Meadowlark.Foundation.Platform`.
- **Added** A new repository's `test/AppHost.Tests` builds the API and the migration job with what the app host gives each
  when published, so a setting either refuses, or a service it cannot make, fails a test and not the deployment.
- **Changed** A new repository's OpenAPI document is titled for the product, such as `Wren API`, and is fit for
  generated clients.
- **Changed** A new repository's `ApiDocumentTests` writes a changed document over the committed one as it fails, with
  `KeptOpenApiDocument.AssertBuiltAsync`.
- **Fixed** A new repository signs a person out on every instance of the API, and no longer warns as it starts that it
  does not.
- **Fixed** A new repository's app host gives the published API its `AllowedHosts`, without which the API refuses to
  start, and, on Docker Compose, the certificate for its data protection keys. Both went to the client, which is not
  deployed.
- **Upgrading** A repository made from the template needs no edit for this: `WithClient` now returns the API's builder,
  so the settings after it in `src/AppHost/Program.cs` reach the API. Give the deployment a value for the allowed hosts
  and, on Docker Compose, for the certificate's file and password, if it has none.

### Meadowlark.Foundation.Web

- **Added** `OkOrBadCursor`, which was in `Meadowlark.Foundation.Persistence.Postgres`.
- **Fixed** The OpenAPI document tags the session's endpoints `Session`, not with the name of the app's assembly.
- **Upgrading** Write a kept OpenAPI document again, and generate the client's types from it, if it has the session.
- **Changed** Signing out calls the service's `IPersonSignOuts`, whichever is registered, and only the package's own
  keeps a record in the `IDistributedCache`.
- **Upgrading** Add `using Meadowlark.Foundation.Hosting;` where `IPersonSignOuts` is used. An implementation of your
  own must itself end the person's sessions, as they are no longer also recorded in the cache.

### Meadowlark.Foundation.Web.Testing

- **Added** `KeptOpenApiDocument.AssertBuiltAsync` checks the document an API's build wrote against the kept one, for a
  test with no host. **Replaces** a test that compares the two files itself.

### @meadowlark-software/schematics

- **Changed** A slice's page lists its items a page at a time, with a button for more, as the API the template makes now
  answers. Generate a slice's page only against an API whose list is a page.

## 0.20.0 (2026-12-21)

### Every package

- **Changed** Every package is at 0.20.0, because `MapJobBoard`'s OpenAPI schema is now named `JobOnBoard`; the
  additions and fixes are below.

### @meadowlark-software/angular

- **Fixed** `ThemeService` reads the page's background color for the `theme-color` meta elements once the page has
  loaded, so Firefox no longer warns of a flash of unstyled content when the app starts.
- **Added** `relativeTime` and the `ago` pipe take options: always numeric, the largest unit, rounding, only past or
  only future times, and the words for now and for a missing time, or the app's own words for each count;
  `provideRelativeTime` sets them for every `ago` pipe. `relativeTime` also takes an ISO 8601 string or nothing.
- **Added** `loadable`'s `poll` option loads the value again every period, pausing while the tab is hidden, without
  showing loading each time. **Replaces** an `interval` or `setInterval` that reloads a page's data.
- **Added** `pageLoad`, `pageStateOf`, `pageStopOf`, `describeFailure` and `describeLoadFailure` show a load as a page
  does, in the page's own `LoadFailureWords`; `debouncedRequest` sends a request that follows a signal; `bodyOf` reads a
  failure's body through a type guard.
- **Added** `SortHeaderComponent`, a table heading that sorts by its column with `aria-sort`. **Replaces** a heading
  whose button and `aria-sort` each table sets.
- **Added** `keepInAddress`, `openedWith` and `wholeNumberOf` keep a page's choices in the address's query.
- **Added** `readStored` and `writeStored` read and write browser storage that may be blocked or full. **Replaces** a
  `try` around `localStorage`.
- **Added** `@meadowlark-software/angular/testing` has `domOf`, `textOf`, `wordsOf` and `keydown`.
- **Fixed** A sign-in started from the sign-in page returns to the place that page was to return to, not to the sign-in
  page.

### @meadowlark-software/angular-config

- **Added** The `meadowlark-messages` command checks and changes a client's Paraglide messages: `check` fails on
  template text that is not a message, a component whose `m` object lists other messages than its template uses, and
  a key outside the file its name starts with; `templates` rewrites those `m` objects; `set`, `remove` and `unused`
  change and list messages in every language at once. `--allow`, `--components` and `--project` fit it to a client.
  `@angular/compiler` is a new peer dependency.

### @meadowlark-software/schematics

- **Added** The client's `check` runs `meadowlark-messages check`, and `npm start` recompiles the messages as they
  change.
- **Changed** Each component gives its template only the messages it uses, so each page's chunk carries only its own
  text.

### Meadowlark.Foundation.AppHost

- **Added** `AddCaddyProxy` adds Caddy to a Docker Compose environment, serving the site's name over HTTPS with a
  certificate it renews itself, in front of a service that trusts its forwarded headers.
- **Added** `WithServicesRestartedUnlessStopped` and `WithJournaldLogging` set a Compose file's services to restart
  until stopped, except one-off jobs, and to log to the server's systemd journal.

### Meadowlark.Foundation.AppHost.Azure

- **Added** `WithCustomDomain` binds a host name of the service's own to its container app, first alone and then, once
  Azure has issued it, with a managed certificate.

### Meadowlark.Foundation.Jobs

- **Added** `StepTimer.Create` makes an `IStepTimer` without a container, such as in a unit test.
- **Added** `JobOnBoard`, the entry `MapJobBoard` serves, is public, and `JobOnBoard.Of` makes one from a `JobStatus`, so
  a worker can send its board to the process that serves it.

### Meadowlark.Foundation.Persistence.Postgres

- **Added** `PostgresContext.FromConfiguration` reads a context's `ConnectionStringName` and `MigrationsAssembly` from
  the `Persistence` section, beside the migration job's `ApplicationRole`, so a service needs no settings record of its
  own for it.

### Meadowlark.Foundation.Persistence.Postgres.Testing

- **Added** `PostgresTestServer` and `PostgresServerFixture` give the server five minutes to start, or the limit a new
  constructor takes, then remove the container and throw a `TimeoutException` that names the image, says to check that
  Docker or Podman is running, and says how to raise the limit. A first pull of a large image over a slow link that
  used to be waited for now fails after five minutes.
- **Added** `PostgresServerFixture.Current` is the assembly's running fixture, for a test that cannot take it through a
  constructor, such as one that makes its database in a field initializer.
- **Added** `TestDatabase<TContext>` is a test's own database for an EF context, configured as `AddPostgresContext`
  configures it, with its tables created when the first context is asked for, and contexts with an interceptor.
  **Replaces** a fixture that creates a database for each test and calls `EnsureCreated`.
- **Added** `TestSerializableWork.Instance` is the `ISerializableWork` that `AddPostgresServices` registers, for a store
  a test builds by hand.
- **Changed** The package depends on `Meadowlark.Foundation.Persistence.Postgres` and the ASP.NET Core framework.

### Meadowlark.Foundation.Web

- **Added** `AddPersonRoles<TRoles>(PersonRolesCaching)` keeps the roles a costly `IPersonRoles` answers, shares a call
  among requests for the same person, serves recent roles while a new answer is late, and answers 503 with a
  `Retry-After` when no recent roles are known. **Replaces** a cache in front of the roles.
- **Changed** `MapJobBoard` returns `JobOnBoard`, with the same JSON as before.
- **Upgrading** `MapJobBoard`'s OpenAPI schema is now named `JobOnBoard` (was `JobAnswer`), so a client generating types
  from it renames that type; the JSON is unchanged.

### Meadowlark.Foundation.Web.Testing

- **Added** `ApiSiteOptions.Controllers` hosts the given controllers under the API's prefix, and `Map` is optional.
- **Added** `LoopbackSiteOptions.TestSignIn` and `LoopbackSite.ClientSignedInAsAsync` sign a client in to the service's
  own session as whoever the test says. **Replaces** an `AuthenticationHandler` that only tests register.
- **Added** `TestPeople.SignedIn` builds a signed-in principal with the claims Foundation's sign-in gives, for unit tests
  of controllers and handlers.

## 0.19.0 (2026-12-16)

### Every package

- **Changed** Every package is at 0.19.0, because a held key in `Meadowlark.Foundation.Processes.Windows` now stays
  down through a key pressed with it.

### @meadowlark-software/angular

- **Changed** Documentation comments follow TSDoc conventions, with every parameter and return value documented, and the
  README and package description are shorter.

### @meadowlark-software/angular-config

- **Changed** Shorter README, package description and doc comments.

### @meadowlark-software/schematics

- **Changed** Shorter README, package description and doc comments.

### @meadowlark-software/typescript-config

- **Changed** Shorter README, package description and doc comments.

### Meadowlark.Foundation.AppHost

- **Changed** XML documentation follows .NET conventions, with every parameter and return value documented, and the
  README and package description are shorter.

### Meadowlark.Foundation.AppHost.Azure

- **Changed** XML documentation follows .NET conventions, with every parameter and return value documented, and the
  README and package description are shorter.

### Meadowlark.Foundation.AppHost.Testing

- **Changed** XML documentation follows .NET conventions, with every parameter and return value documented, and the
  README and package description are shorter.

### Meadowlark.Foundation.Architecture

- **Changed** XML documentation follows .NET conventions, with every parameter and return value documented, and the
  README and package description are shorter.

### Meadowlark.Foundation.Architecture.Xunit

- **Changed** XML documentation follows .NET conventions, with every parameter and return value documented, and the
  README and package description are shorter.

### Meadowlark.Foundation.Build

- **Changed** Shorter README and package description.

### Meadowlark.Foundation.Commands

- **Changed** XML documentation follows .NET conventions, with every parameter and return value documented, and the
  README and package description are shorter.

### Meadowlark.Foundation.DataProtection

- **Changed** XML documentation follows .NET conventions, with every parameter and return value documented, and the
  README and package description are shorter.

### Meadowlark.Foundation.DataProtection.Azure

- **Changed** XML documentation follows .NET conventions, with every parameter and return value documented, and the
  README and package description are shorter.

### Meadowlark.Foundation.FileFormats

- **Changed** XML documentation follows .NET conventions, with every parameter and return value documented, and the
  README and package description are shorter.

### Meadowlark.Foundation.Hosting

- **Changed** XML documentation follows .NET conventions, with every parameter and return value documented, and the
  README and package description are shorter.

### Meadowlark.Foundation.Jobs

- **Changed** XML documentation follows .NET conventions, with every parameter and return value documented, and the
  README and package description are shorter.

### Meadowlark.Foundation.Persistence.Postgres

- **Changed** XML documentation follows .NET conventions, with every parameter and return value documented, and the
  README and package description are shorter.

### Meadowlark.Foundation.Persistence.Postgres.Testing

- **Changed** XML documentation follows .NET conventions, with every parameter and return value documented, and the
  README and package description are shorter.

### Meadowlark.Foundation.Platform

- **Changed** XML documentation follows .NET conventions, with every parameter and return value documented, and the
  README and package description are shorter.

### Meadowlark.Foundation.Platform.Testing

- **Changed** XML documentation follows .NET conventions, with every parameter and return value documented, and the
  README and package description are shorter.

### Meadowlark.Foundation.Processes

- **Changed** XML documentation follows .NET conventions, with every parameter and return value documented, and the
  README and package description are shorter.

### Meadowlark.Foundation.Processes.Windows

- **Changed** XML documentation follows .NET conventions, with every parameter and return value documented, and the
  README and package description are shorter.
- **Fixed** The patched keyboard reports every held key at once, so a modifier held around a pressed key, such as
  Shift through `IInputSurface.Press(key, PointerModifiers.Shift)`, stays down through it. Before, pressing the key
  replaced the modifier and the target read the bare key.
- **Added** `EntryStubs.HoldKeyState(IReadOnlyList<int>)` builds a `GetKeyState` stub that reports up to
  `EntryStubs.MaxHeldKeys` keys held.
- **Fixed** `EntryStubs.IsStubbed` recognizes a `GetKeyState` stub in a head read at `SignatureLength`, so one left by a
  killed session is repaired like the others.

### Meadowlark.Foundation.ServiceDefaults

- **Changed** XML documentation follows .NET conventions, with every parameter and return value documented, and the
  README and package description are shorter.

### Meadowlark.Foundation.Templates

- **Changed** Shorter README and package description.

### Meadowlark.Foundation.Web

- **Changed** XML documentation follows .NET conventions, with every parameter and return value documented, and the
  README and package description are shorter.

### Meadowlark.Foundation.Web.SignIn

- **Changed** XML documentation follows .NET conventions, with every parameter and return value documented, and the
  README and package description are shorter.

### Meadowlark.Foundation.Web.Testing

- **Changed** XML documentation follows .NET conventions, with every parameter and return value documented, and the
  README and package description are shorter.

## 0.18.0 (2026-12-14)

### Every package

- **Changed** Every package is at 0.18.0, which the new members of `IEnvironment` in `Meadowlark.Foundation.Platform`
  and `IWindow` in `Meadowlark.Foundation.Processes` need.

### @meadowlark-software/angular

- **Changed** At 0.18.0 with every other package; nothing else changed.

### @meadowlark-software/angular-config

- **Changed** At 0.18.0 with every other package; nothing else changed.

### @meadowlark-software/schematics

- **Changed** At 0.18.0 with every other package; nothing else changed.

### @meadowlark-software/typescript-config

- **Changed** At 0.18.0 with every other package; nothing else changed.

### Meadowlark.Foundation.Platform

- **Added** `IEnvironment.BaseDirectory`, the directory the application's own files are in, which `ProcessEnvironment`
  takes from `AppContext.BaseDirectory`.
- **Upgrading** Add `BaseDirectory` to your own implementations of `IEnvironment`, if you have any.

### Meadowlark.Foundation.Platform.Testing

- **Added** `InMemoryEnvironment` reports the `BaseDirectory` given in `InMemoryEnvironmentOptions`: `/app/` unless set,
  or `C:\App\` on Windows.
- **Added** `InMemoryConsole.Transcript`, everything written to standard output and standard error in the order it was
  written, so a test can check that an error comes after the step it belongs to.

### Meadowlark.Foundation.Processes

- **Added** `IWindow.IsMinimized`, and `IWindow.Place`, which moves and sizes a window without activating it or changing
  its order among the others. With `ignoreSizeLimits` the window is not asked first, so it can be put back to a size
  larger than the screen it is on.
- **Upgrading** Add `IsMinimized` and `Place` to your own implementations of `IWindow`, such as test doubles.
- **Changed** A pass begun with `IReadPasses.BeginPass` inside another joins it, and the pass ends when every scope is
  disposed. Before, the inner one made the outer one forget what it had read, then ended it.
- **Upgrading** Dispose every scope `BeginPass` returns: the next pass no longer ends one left open, which goes on
  answering from what it read. Where a read must see fresh memory, make it when no pass is under way.

### Meadowlark.Foundation.Processes.Windows

- **Added** `IsMinimized` and `Place`, on the window that `ITargetProcess.FindWindow` returns.
- **Changed** The reader's passes nest the same way, and disposing a scope twice counts once.

## 0.17.0 (2026-12-14)

### Every package

- **Changed** Every package is at 0.17.0, which the new `IFileSystem` in `Meadowlark.Foundation.Platform`, and the move
  of its file formats to `Meadowlark.Foundation.FileFormats`, need.

### @meadowlark-software/angular

- **Changed** At 0.17.0 with every other package; nothing else changed.

### @meadowlark-software/angular-config

- **Changed** At 0.17.0 with every other package; nothing else changed.

### @meadowlark-software/schematics

- **Changed** At 0.17.0 with every other package; nothing else changed.

### @meadowlark-software/typescript-config

- **Changed** At 0.17.0 with every other package; nothing else changed.

### Meadowlark.Foundation.FileFormats

- **Added** The package, which holds what `Meadowlark.Foundation.Platform` had in its `Configuration` namespace: a
  strict reader of the versioned JSON files a person writes. It reads them, and says what is wrong with them, as before.

### Meadowlark.Foundation.Platform

- **Changed** `IFileSystem` has two halves, `Files` (`IFileManipulation`) and `Directories` (`IDirectoryManipulation`),
  in place of its own methods. The container still registers only `IFileSystem`.
- **Added** Synchronous `Files.ReadBytes`, `WriteText` and `WriteBytes`; `Files.ReadLines`, which reads a line at a time,
  and `ReadLinesAsync`; and `Directories.GetParent`.
- **Changed** `Files.Delete` does nothing when the file's directory is missing, where `DeleteFile` threw.
- **Changed** `Files.OpenRead` opens a file that is open for writing, and one opened with `Files.OpenWrite` can be read
  before it is closed.
- **Fixed** Listings include hidden files and directories, such as those whose names start with a dot. They were left
  out on disk, but not by `InMemoryFileSystem`.
- **Removed** `CopyFile`, `GetLength` and `ReadAllBytesAsync`, and listing directories by pattern or recursively.
- **Upgrading** Replace each call on `IFileSystem` or `PhysicalFileSystem`:

  | Before | Now |
  | --- | --- |
  | `FileExists`, `DeleteFile`, `MoveFile` | `Files.Exists`, `Files.Delete`, `Files.Move` |
  | `GetLastWriteTime` | `Files.LastWriteUtc` |
  | `OpenRead`, `Create` | `Files.OpenRead`, `Files.OpenWrite` |
  | `ReadAllTextAsync`, `WriteAllTextAsync` | `Files.ReadTextAsync`, `Files.WriteTextAsync` |
  | `ReadAllText`, `ReadAllLines` | `Files.ReadText`, `Files.ReadLines` |
  | `ReadAllBytesAsync`, `WriteAllBytesAsync` | `Files.ReadBytes`, `Files.WriteBytesAsync` |
  | `DirectoryExists`, `CreateDirectory`, `DeleteDirectory` | `Directories.Exists`, `Directories.Create`, `Directories.Delete` |
  | `GetFiles(path, pattern, recursive: false)` | `Directories.EnumerateFiles(path, pattern)` |
  | `GetFiles(path, pattern, recursive: true)` | `Directories.EnumerateFilesRecursively(path, pattern)` |
  | `GetDirectories(path, "*", recursive: false)` | `Directories.EnumerateDirectories(path)` |
- **Upgrading** Where a listing should not see hidden entries, such as `.git` in a recursive one, filter them out.
- **Removed** The `Meadowlark.Foundation.Platform.Configuration` namespace, which is now the package
  `Meadowlark.Foundation.FileFormats`.
- **Upgrading** Where code reads files with `ConfigFormat` or `FormatPolicy`, reference the package
  `Meadowlark.Foundation.FileFormats`, replace `using Meadowlark.Foundation.Platform.Configuration` with
  `using Meadowlark.Foundation.FileFormats`, and rename:

  | Before | Now |
  | --- | --- |
  | `ConfigFormat`, `IConfigFormat` | `FileFormat`, `IFileFormat` |
  | `ConfigProblems` | `FileProblems` |
  | `ConfigWord` | `FileWord` |
  | `FormatPolicy` | `FormatPolicy`, unchanged |

### Meadowlark.Foundation.Platform.Testing

- **Changed** `InMemoryFileSystem` has the same two halves, and a stream from `Files.OpenWrite` stores what it holds when
  flushed, not only when disposed.

### Meadowlark.Foundation.Processes

- **Fixed** `ScanMerge.Ordered` reads `parts` once. It read them twice, so a sequence that can be read only once lost its
  hits without an error.

### Meadowlark.Foundation.Processes.Windows

- **Fixed** `PatchedInputSession.Applied` can no longer be cast to the array every session shares, and changed through it.

### Meadowlark.Foundation.Templates

- **Changed** A new repository's architecture tests call the new `IFileSystem`.

## 0.16.0 (2026-12-13)

### Every package

- **Changed** Every package is at 0.16.0, which the changes to `Meadowlark.Foundation.Commands` and
  `Meadowlark.Foundation.Hosting` and the stricter check in `Meadowlark.Foundation.Architecture` need.

### @meadowlark-software/angular

- **Fixed** An `action` whose request ends without a value, or throws before it returns, is no longer left running, which
  ignored every later run; a `loadable` whose request throws loads again when asked. A throw is a failure like any other.

### @meadowlark-software/angular-config

- **Changed** At 0.16.0 with every other package; nothing else changed.

### @meadowlark-software/schematics

- **Changed** At 0.16.0 with every other package; nothing else changed.

### @meadowlark-software/typescript-config

- **Changed** At 0.16.0 with every other package; nothing else changed.

### Meadowlark.Foundation.AppHost.Azure

- **Changed** `PublishBehindContainerAppsIngress()`, which trusts the forwarded headers of whatever reaches the service,
  is `PublishBehindContainerAppsIngressTrustingAnyProxy()`, so an app host says so where it does. It sets what it did.
  `PublishBehindContainerAppsIngress(ingressNetwork)`, which trusts only that network, keeps its name.
- **Changed** With `AddAzureServiceDatabase`, the services and the migration job check the database server's certificate,
  with `SSL Mode=VerifyFull`: it must name the server's host and chain to a root the container trusts. The connection
  was encrypted, but to whatever answered.
- **Upgrading** Call `PublishBehindContainerAppsIngressTrustingAnyProxy()` where only the ingress can reach the service.
  With a virtual network, or other apps that call it directly, pass `ContainerAppsBuilderExtensions.IngressNetwork` to
  `PublishBehindContainerAppsIngress` instead.
- **Upgrading** Deploy to a test environment first, for the certificate check. The images must trust the roots Azure's
  servers use: take a current .NET image, and install `ca-certificates` in one of your own. Where the certificate cannot
  be checked, the migration job fails and the deploy stops before it changes a service.

### Meadowlark.Foundation.Architecture

- **Changed** `RegistrationCheck` reports a singleton or scoped type registered by type for two services, such as its own
  class and its interface: the container makes an instance for each, and state one keeps the other never sees.
- **Upgrading** Register a type it reports once by its own type, and forward each interface to it with
  `Forward<TService, TImplementation>()` from `Meadowlark.Foundation.Platform`.

### Meadowlark.Foundation.Commands

- **Changed** Depends on `Microsoft.Extensions.DependencyInjection` 11.0.1.
- **Changed** `CommandRunner.RunAsync` and `CommandContext` take the `IConsole` of `Meadowlark.Foundation.Platform`, which
  the package now depends on, so a command can also read its input and tell whether its output is redirected.
- **Removed** `OutputContext`.
- **Upgrading** Pass `new ProcessConsole()` to `RunAsync` in place of `new OutputContext(Console.Out, Console.Error)`, and
  `InMemoryConsole` from `Meadowlark.Foundation.Platform.Testing` in a test. A command writes to `context.Console` in
  place of `context.Output`, and a service takes `IConsole` in place of `OutputContext`.

### Meadowlark.Foundation.Hosting

- **Changed** Depends on `Microsoft.Extensions.Configuration.Binder` and `.Json` 11.0.1.
- **Changed** The package now holds only what every host agrees on: its settings, `PersonKey()` and `ApiDocumentBuild`.
- **Removed** Scheduled jobs, run-once jobs, their board and lock, and step timings, which are in the new
  `Meadowlark.Foundation.Jobs`.
- **Upgrading** A service with jobs or step timings adds `Meadowlark.Foundation.Jobs`, uses the namespaces
  `Meadowlark.Foundation.Jobs` and `Meadowlark.Foundation.Jobs.DependencyInjection` for them, and calls
  `AddJobsServices` in place of `AddHostingServices`. The `Jobs` configuration section is the same.

### Meadowlark.Foundation.Jobs

- **Added** A new package: the scheduled jobs, run-once jobs and step timings that were in `Meadowlark.Foundation.Hosting`.
- **Upgrading** The meter that counts job passes is `Meadowlark.Foundation.Jobs`, where it was
  `Meadowlark.Foundation.Hosting`, and the log categories of the jobs' hosts changed with the namespace: update a dashboard,
  alert or log filter that names either. The metrics' own names are the same, and `AddServiceDefaults` exports them as before.

### Meadowlark.Foundation.Persistence.Postgres

- **Changed** Depends on `Meadowlark.Foundation.Jobs`, whose `IJobLock` `AddPostgresJobLock` registers.
- **Fixed** `ToPageAsync` no longer throws, which an API answers 500, for a cursor changed by hand: text with a null
  character gives null, as any other bad cursor does, and a time with an offset is read as the same moment in UTC. A
  `DateTime` that does not fit its column, such as one with no zone, gives null too.
- **Added** `OkOrBadCursor` answers a request with the page `ToPageAsync` read, each row turned into the API's own shape,
  or 400 with the code `badCursor` when it gave null, which each endpoint had to answer itself.

### Meadowlark.Foundation.Persistence.Postgres.Testing

- **Changed** The documentation's example runs `postgres:18.7`; a service names its own image, so nothing changes for it.

### Meadowlark.Foundation.Platform

- **Changed** `ConfigProblems.Require` is `AddUnless`, since it takes a whole problem, such as `is not a currency`, where
  `SettingsCheck.Require` in `Meadowlark.Foundation.Hosting` takes what the value must be, such as `at least 5`.
- **Upgrading** Call `problems.AddUnless(...)` in place of `problems.Require(...)`, with the same arguments.

### Meadowlark.Foundation.Processes.Windows

- **Fixed** `AddWindowsInputServices` registers one `SendInputKeyboard`, which `IKeyboard` resolves to, where it made two.
- **Fixed** Opening a process that refuses access reports "access is denied", and what to do about it, when this process
  could not get `SeDebugPrivilege`, rather than that the target may have exited.

### Meadowlark.Foundation.Templates

- **Changed** The shared rules in `docs/agents/` are those of the documents repository's commit `2e90cac`: a creation
  delegate may be registered with a lambda, and an instance may come from one or from a composer, as `RegistrationCheck`
  accepts since 0.15.0.
- **Changed** A new repository takes the .NET 11.0.1 packages and `dotnet-ef`, whose release fixes security faults in
  .NET, `xunit.v3` 4.0.4 and `setup-node` 7.2.0, and its tests run on `postgres:18.7`.
- **Changed** A new repository needs the .NET SDK 11.0.101 or later, which has those fixes too.

### Meadowlark.Foundation.Web

- **Changed** Depends on `Microsoft.AspNetCore.OpenApi` 11.0.1.
- **Fixed** `IPersonSignOuts` is the instance sessions are checked against, where `AddCookieSignIn` made two.
- **Fixed** Signing in always starts a session with a new key when sessions are kept in a store, such as by
  `AddPostgresSessions`, and ends the one the request carried. An app that called `HttpContext.SignInAsync` without
  signing out first gave the new person the old session's key, which a cookie copied beforehand still opened. An app
  that signs the same person in again, to change what their session holds, now changes its key too.
- **Changed** Depends on `Meadowlark.Foundation.Jobs`, whose board `MapJobBoard` maps.
- **Changed** The types of a person's session are in the namespace `Meadowlark.Foundation.Web.Sessions`: `SignInSettings`,
  `SessionSignInAttribute`, `ISessionSignIn`, `ISessionDetails`, `IPersonCheck`, `IPersonRoles`, `IPersonSignOuts` and
  `PersonRolesUnavailableException`.
- **Changed** `AddWebDefaults` and `AddCookieSignIn` say so when they are called twice, where the app failed to start with
  ASP.NET's own error, such as `Scheme already exists: Cookies`.
- **Changed** An app that calls `AddWebDefaults` and takes none of its steps, as when `UseWebDefaults` was forgotten,
  refuses to start, where it answered every request with no cross-site guard, security headers or rate limits.
- **Changed** Outside development, an app with `AddCookieSignIn` or `AddOpenIdSignIn` refuses to start unless it says
  where the data protection keys that open its sessions are kept. ASP.NET otherwise picks a place, which in a container
  goes with it: a restart signed everyone out, and one instance refused another's sessions.
- **Upgrading** Add `using Meadowlark.Foundation.Web.Sessions;` to a file that names one of them. The registration calls,
  such as `AddCookieSignIn` and `AddPersonRoles`, stay in `Meadowlark.Foundation.Web.DependencyInjection`.
- **Upgrading** If the app refuses to start because no step was taken, call `app.UseWebDefaults()` before mapping its
  endpoints. A test site that calls `AddWebDefaults` needs it too.
- **Upgrading** If the app refuses to start because no place is named for the keys, keep them in its database with
  `AddPostgresDataProtection`, or call `builder.Services.AddDataProtection().PersistKeysToFileSystem(directory)` with a
  directory that outlasts a deploy. Naming the directory ASP.NET used so far keeps everyone signed in.

### Meadowlark.Foundation.Web.SignIn

- **Changed** Depends on `Microsoft.AspNetCore.Authentication.OpenIdConnect` 11.0.1.
- **Changed** Built against the types in `Meadowlark.Foundation.Web.Sessions`; nothing a service calls changed.
- **Fixed** Signing in through the provider ends a session the browser already held, as every sign-in now does with
  `Meadowlark.Foundation.Web`, so a cookie copied beforehand does not open the new one.

### Meadowlark.Foundation.Web.Testing

- **Changed** Built against the types in `Meadowlark.Foundation.Web.Sessions`; nothing a test calls changed.
- **Changed** A `LoopbackSite` or `ApiSite` keeps its data protection keys to itself, for as long as it runs, where it
  used those in the home directory of whoever ran the tests.
- **Upgrading** A test that takes a session from one site to another gives both the same keys, such as one
  `EphemeralDataProtectionProvider` registered as `IDataProtectionProvider`.

## 0.15.0 (2026-12-13)

### Every package

- **Changed** Every package is at 0.15.0, for the stricter list of exceptions in `Meadowlark.Foundation.Architecture`.

### Meadowlark.Foundation.Architecture

- **Added** `RegistrationCheck` takes the composers of a library: types whose job is to construct others. Each behavior
  type a composer constructs counts as registered.
- **Changed** `RegistrationCheck` accepts a delegate registered with a lambda, since a delegate has no implementation
  type to register. What the delegate returns counts as registered, and so does a behavior type that a registered type's
  public method returns by its own class.
- **Upgrading** Remove the exceptions `RegistrationCheck` now reports as no longer breaking the rule.

### Meadowlark.Foundation.Platform

- **Added** `ConfigFormat` reads a JSON file a person writes, such as a price list, and refuses it with every problem
  it has: an unknown, missing, null, blank or mistyped member, a version this build does not read, and the rules the
  format adds. `FormatPolicy` says which versions a format reads.

## 0.14.0 (2026-12-12)

### Every package

- **Changed** Every package is at 0.14.0, which `Meadowlark.Foundation.Platform`'s new `IEnvironment` members need.

### Meadowlark.Foundation.Commands

- **Added** A new package: command-line tools built from `ICommandDefinition`s, each with its own arguments, options,
  sub-commands and services, run by `CommandRunner`.

### Meadowlark.Foundation.Platform

- **Added** `IEnvironment` reports the process's `ProcessId`, `ProcessorCount` and `Is64BitProcess`, which
  `Meadowlark.Foundation.Build` already banned reading from `Environment` directly.
- **Upgrading** An `IEnvironment` of your own implements the three properties.

### Meadowlark.Foundation.Platform.Testing

- **Added** `InMemoryEnvironmentOptions` sets `ProcessId`, `ProcessorCount` and `Is64BitProcess`. Unless set, they are
  1, 1 and true on every machine.

### Meadowlark.Foundation.Processes

- **Added** A new package: interfaces for reading another process's memory and sending it keyboard and mouse input, with
  byte patterns, module scans and region searches that need no operating system.

### Meadowlark.Foundation.Processes.Windows

- **Added** A new package that implements them on 64-bit Windows. `AddWindowsProcessServices` registers the reader, and
  `AddWindowsInputServices` input that is injected, posted to a window, or posted with the target's cursor and key-state
  functions patched while a session lasts.

## 0.13.0 (2026-12-11)

### Every package

- **Changed** Every package is at 0.13.0, which the change to controllers in `Meadowlark.Foundation.Web` needs.

### Meadowlark.Foundation.Platform

- **Changed** `JsonDefaults.Apply` takes how an enum's names are written, such as `JsonNamingPolicy.CamelCase`.

### Meadowlark.Foundation.Web

- **Added** `WebDefaults.EnumNaming` sets how the API writes and reads an enum's names, such as
  `JsonNamingPolicy.CamelCase` for `"pending"`.
- **Fixed** Controllers read and write JSON as minimal endpoints do: enums by name, numbers only as numbers, and a
  body that leaves out a constructor parameter refused. The API's document already said so.
- **Upgrading** A service with controllers now answers with an enum's name where it gave its number, and refuses a
  number sent as a string: check its clients, and drop its own `AddJsonOptions` for the same settings. Replace an enum
  converter registered ahead of `AddWebDefaults` with `EnumNaming`.

## 0.12.0 (2026-12-11)

### Every package

- **Changed** Every package is at 0.12.0, which `Meadowlark.Foundation.Platform`'s new `IConsole` members need.

### @meadowlark-software/typescript-config

- **Changed** A spec may pass a fake for a class it cannot build, such as `{} as ActivatedRouteSnapshot`:
  `no-unsafe-class-instance-assignment` is off in specs.

### Meadowlark.Foundation.Architecture

- **Fixed** The checks skip a project in a folder whose name starts with a dot, such as an agent's worktree under
  `.claude/worktrees`, which duplicated every project.
- **Fixed** `RegistrationCheck` takes a record that implements an interface for data, not a behavior type to register.

### Meadowlark.Foundation.Build

- **Added** Size ceilings: `meadowlark_type_lines_ceiling`, `meadowlark_methods_ceiling`,
  `meadowlark_constructor_parameters_ceiling` and `meadowlark_method_lines_ceiling` let one file's code past a limit up
  to the ceiling, and `MF0015` reports a ceiling above the file's largest value, so the debt only shrinks.
- **Added** `meadowlark_rule_citation_pattern` and `meadowlark_document_citation_pattern` add a repository's own
  citation forms, as regular expressions, to `MF0005` and `MF0010`.
- **Added** A code fix for `MF0008`, which takes a class's primary constructor parameters through an ordinary
  constructor into fields, moving the initializers that read them, in every part of a partial class.
- **Changed** `MF0006`'s code fix wraps a named call that runs past the line's width one argument to a line.
- **Fixed** `MF0002` skips a class with a BenchmarkDotNet `[Benchmark]` method, which BenchmarkDotNet derives from.
- **Changed** CA1000 only suggests: a static factory on a generic result type, such as `Outcome<T>.Refuse`, is a
  pattern the rules use.

### Meadowlark.Foundation.Platform

- **Added** `JsonDefaults.Options` and `JsonDefaults.Apply`: the JSON settings `Meadowlark.Foundation.Web` reads and
  writes bodies with, for a data file the repository keeps.
- **Added** `IConsole.IsOutputRedirected`, `IsErrorRedirected` and `IsInputRedirected`.
- **Changed** `ProcessConsole` writes a redirected output or error as UTF-8 without a byte order mark, flushing every
  write, where .NET used the console's code page.
- **Upgrading** An `IConsole` of your own implements the three properties.

### Meadowlark.Foundation.Platform.Testing

- **Added** `RepositoryRoot`, the repository a test runs from, for a test that reads a file kept in it.
- **Added** `InMemoryConsole.IsOutputRedirected`, `IsErrorRedirected` and `IsInputRedirected`, false unless set.

### Meadowlark.Foundation.Templates

- **Changed** The architecture tests find the repository with `RepositoryRoot` from
  `Meadowlark.Foundation.Platform.Testing`.
- **Changed** The shared rules in `docs/agents/` are those of the documents repository's commit `804c698`, with what
  Owl's conversion taught: uncommittable fixtures, Rx's `IScheduler`, durations from `GetElapsedTime`, and when to
  suppress CA1822 and CA2012.


### Meadowlark.Foundation.Web

- **Changed** Bodies are read and written with `JsonDefaults` from `Meadowlark.Foundation.Platform`, which the package
  now depends on; the settings are unchanged.

## 0.11.0 (2026-12-11)

### Every package

- **Changed** Every package is released at one version, which starts at 0.11.0, and a release publishes every package
  at it. This changelog, packed into each package, replaces each package's own: a release lists each package that
  changed under its own heading, and a package not listed was released unchanged.
- **Upgrading** Upgrade every Meadowlark package to the same version. A package of this repository depends on the
  others at that version, so mixing versions restores older packages beside newer ones.

### @meadowlark-software/angular

- **Removed** `Session.signedIn(...)`: a sign-in through the package records the session itself.
- **Upgrading** A signed-in `SessionState` an app builds, such as in a test, sets `details`, null when the API gives
  none.
- **Added** The signed-in state carries `details`, what the API's `ISessionDetails` says of the person, or null, and
  `session.details(isMine)` reads them as the app's own type, once its type guard accepts them.
- **Added** `provideSession()` needs no settings: `url` is `/api/session` and `signInPath` `/sign-in` unless set, as the
  repository template and the schematics have them.
- **Added** `provideTheme({ storageKey })` and `applyStoredTheme({ storageKey })` keep the theme under a key of the
  app's own, so an app that kept the choice itself before keeps everyone's choice when it moves to `ThemeService`.
- **Changed** The place to come back to after signing in is kept in the tab's storage as `meadowlark.signInNext`, named
  as the package's other keys are; a sign-in under way during the upgrade comes back home.
- **Added** `signInPage(place)`, the sign-in page told to come back to `place`, for a guard of the app's own.
- **Added** `action(request, { done, failed })`, one thing a page asks the server to do, as signals: `running`,
  `pending`, `failure` and `problem`, with one run at a time. `provideFailureWords(words)` words every action's failure
  across the app, and a page's `failed` words it instead.
- **Added** A `Failure` and a `Problem` carry `retryAfterSeconds`, the wait the API asked for by `Retry-After` or in
  the problem, as it sends a 429 or a 503, or null; `flushProblem` takes `retryAfterSeconds` and sends both.
- **Added** `provideSession({ whenUnavailable })` says what the guards do when the API cannot say who is signed in:
  `'fail'`, as before, fails the navigation, `'signIn'` sends the person to sign in and come back, and `'open'` opens
  the page.
- **Removed** `Session.signInPage`, `Session.noAccessPage`, `Session.isSessionRequest` and `Session.ended`, which only
  the package's guards and interceptor used. The session's state now lives in a service of the package's own, so the
  interceptor records an ended session without `Session` offering that to apps.
- **Upgrading** Replace `session.signInPage(url)` with `signInPage(url)`, called where `inject` works. A test that
  ended the session with `session.ended(place)` makes a request the API answers 401 instead, as the interceptor sees it.

### @meadowlark-software/angular-config

- **Added** `angularConfig({ javascriptFiles, extensions })` passes both on, as `@meadowlark-software/typescript-config`
  takes them: the client's own scripts to lint, and settings applied after Angular's.

### @meadowlark-software/schematics

- **Changed** The app calls `provideSession()`, the session's defaults being the paths it gave.

### Meadowlark.Foundation.AppHost

- **Added** Published to Docker Compose, `AddServiceDatabase`'s server gets a `pg_isready` healthcheck, unless the app
  host sets one, and the migration job waits for it to pass, not merely for the container to start.
- **Changed** Published, `AddServiceDatabase`'s volume is named `<name>-postgres-data`, not for the app host's
  directory, so publishing from another checkout finds the same data.
- **Upgrading** A database already published to Docker Compose with the package's volume keeps its data in the volume
  Aspire named, `<app host>-<hash>-<name>-postgres-data`: copy it to `<name>-postgres-data` before deploying, or keep
  it with `DataVolume = false` and `database.Server.WithDataVolume("<the old name>")`.
- **Added** `WithAllowedHosts(hosts)` sets `AllowedHosts` when published, wherever the service is published to.
- **Added** `PublishBehindComposeProxy(network)` has a service published to Docker Compose trust the forwarded headers
  of a proxy on that network, such as `ComposeProxyBuilderExtensions.DockerNetworks`.
- **Added** `ServiceDatabaseConventions`, the application role, its password parameter and the variables the migration
  job reads them from, for a package that adds the service database on another server, and
  `PublishTarget.EnvironmentOf`, the compute environment a resource is published to. Both were internal, compiled into
  `Meadowlark.Foundation.AppHost.Azure` as source.

- **Removed** `ProjectHost` and `ProjectHostOptions`, now in `Meadowlark.Foundation.AppHost.Testing`, so an app host
  no longer ships a test's code.
- **Removed** `ContainerAppsBuilderExtensions`, `PublishBehindContainerAppsIngress` and `IngressNetwork`, now in
  `Meadowlark.Foundation.AppHost.Azure`, which knows a Container Apps environment by its type rather than its name.
- **Upgrading** A test project that calls `ProjectHost.BuildAsync` references `Meadowlark.Foundation.AppHost.Testing`;
  its namespace, `Meadowlark.Foundation.AppHost.Testing`, is unchanged.
- **Upgrading** An app host that calls `PublishBehindContainerAppsIngress` references
  `Meadowlark.Foundation.AppHost.Azure` and imports `Meadowlark.Foundation.AppHost.Azure`.

### Meadowlark.Foundation.AppHost.Azure

- **Added** `PublishAsOneContainerAppReplica(stopWhenIdle)` runs a service published to Container Apps as one
  replica at most, and none while idle when asked, beside the app's own container app customization.
- **Changed** Published to a compute environment that is not Azure Container Apps, such as Docker Compose,
  `AddAzureServiceDatabase` makes what `AddServiceDatabase` makes there, `Local` included, rather than Azure's server.
  It decides from the environments added before it; one added after it that would change that stops the start.
- **Upgrading** Add the app host's compute environments before calling `AddAzureServiceDatabase`. An app host that
  branched between it and `AddServiceDatabase` by target can call it alone.
- **Added** `WithLogAnalyticsLimits(LogAnalyticsLimits)` takes the retention and the daily cap as a record whose cap is
  optional, so an environment can keep its logs for as long as its policy says without capping what it takes in.
- **Added** `PublishBehindContainerAppsIngress()`, `PublishBehindContainerAppsIngress(ingressNetwork)` and
  `ContainerAppsBuilderExtensions.IngressNetwork`, from `Meadowlark.Foundation.AppHost`, unchanged in what they set.
- **Changed** Takes the service database's conventions and the publish target from `Meadowlark.Foundation.AppHost`
  instead of its own copies of them; what it adds and publishes is unchanged.

### Meadowlark.Foundation.AppHost.Testing

- **Added** The package, with `ProjectHost` and `ProjectHostOptions` from `Meadowlark.Foundation.AppHost`: builds a
  service's host in a test with the environment the app host's model gives it.

### Meadowlark.Foundation.Architecture

- **Added** `MigrationCheck` checks that the migration job migrates the context of every persistence project, and no
  other, from the contexts it is given, such as `MigratedContexts()`, so a slice left out of the job fails a test.

### Meadowlark.Foundation.Build

- **Changed** `MF0004` is split into four rules, so each limit has its own severity and suppression: `MF0011`, a
  type's lines; `MF0012`, its methods; `MF0013`, a constructor's parameters; and `MF0014`, a method's lines. Each
  limit can be set for the files an `.editorconfig` section covers, by `meadowlark_max_type_lines`,
  `meadowlark_max_methods`, `meadowlark_max_constructor_parameters` and `meadowlark_max_method_lines`.
- **Removed** `MF0004`.
- **Upgrading** Replace each suppression of `MF0004`, such as `[SuppressMessage("Design", "MF0004")]` or
  `dotnet_diagnostic.MF0004.severity`, with the rule the build now reports there, and drop one that no longer
  suppresses anything.
- **Changed** IDE0130 is an error: a file's namespace must be its project's root namespace followed by the folders it
  sits in, as Rider and Visual Studio already suggest.
- **Changed** A constant, a field or a local alike, must be PascalCase (IDE1006), so the build and Rider, which
  otherwise wants local constants in camelCase, agree.
- **Upgrading** Move each reported type into the namespace its folder gives, and update the `using` directives that
  name its old one; or, where a folder should not be part of the namespace, move the file.
- **Upgrading** Rename each reported constant in PascalCase, such as `const string source` to `Source`.
- **Changed** The rules are set to warning rather than error, and fail the build through `TreatWarningsAsErrors`, which
  the package already turns on. A build behaves as before, but a suppression can now be scoped like any warning's,
  and `MeadowlarkCountOnly` simply leaves the rules warnings.
- **Upgrading** A project that turns `TreatWarningsAsErrors` off now reports the rules' failures as warnings instead of
  failing on them. Remove that setting, or list the warnings it should still fail on in `WarningsAsErrors`.
- **Removed** The pack no longer compares a package packed at its released version with that release's dependencies
  and build files. Packages that share one version are released together at each new version, so none is packed at a
  released version that its siblings have moved past.

### Meadowlark.Foundation.DataProtection.Azure

- **Added** `AzureKeyVaultProtection.FromConfiguration(builder, applicationName)`, which reads the `DataProtection`
  section as `SharedDataProtection.FromConfiguration` does with the `AzureKeyVault` way known, in place of a dictionary
  of ways written out by hand; a name given in code wins over `DataProtection:ApplicationName`.

### Meadowlark.Foundation.Hosting

- **Added** `Jobs:<name>:StartDelay`, `StartJitter`, `RetryAfterFailure` and `RetryWhileHeldElsewhere` change a job's
  timings from its schedule's, for every job, the packages' own included, so a service tunes the session sweeper or an
  outbox's job as it tunes its own. A value that is not a time, or is out of range, stops the host at startup.
- **Added** `JobSchedule.StartJitter` adds a random part of itself to the start delay, none unless set.
- **Added** `SettingsCheck` is a package's way to check sections it binds itself as `AddSettings` checks a service's:
  `new SettingsCheck(section)`, `RejectUnknownKeys(configuration, readers)`, which may name several types that share
  the section, `Validate(settings)`, `Problems`, and `SettingsCheck.ThrowIfAny(checks)`, which names every mistake of
  every section in one message.

### Meadowlark.Foundation.Persistence.Postgres

- **Removed** `AddPostgresDataProtection<TContext>()` and `AddPostgresDataProtectionKeys<TContext>()` with no
  `SharedDataProtection`, which kept the keys unencrypted.
- **Upgrading** Pass `SharedDataProtection.FromConfiguration(...)`, or `new SharedDataProtection()` where the keys may
  stay unencrypted, such as in a test.
- **Added** `SessionSettings`, taken by a new `AddPostgresSessions<TContext>(settings)`, names the session sweeper and
  sets how often it sweeps and how long it waits after a failure; the defaults are the sweeper as it was.
- **Added** `CollisionRetrySettings`, taken by a new `AddPostgresServices(retry)` on the builder and the services, sets
  how many times `ICollisionRetry` and `ISerializableWork` try and how long they wait, whether it is called before or
  after the features that register them; the defaults are the retry as it was.
- **Added** `OutboxSettings.FirstRetry` and `LongestRetry` set the waits between an event's failed deliveries, ten
  seconds and an hour unless set.
- **Changed** `PostgresContext.ConnectionStringName` and `OutboxSettings.JobName` are no longer `required`, so both
  records, like the new ones, can be read from configuration with `SettingsReader`. Each is checked when it is
  registered instead: an empty name, or another value out of range, stops the registration with one message naming
  every such value, such as `OrdersContext:ConnectionStringName must be ...` or `OrdersContext:Outbox:BatchSize must
  be at least 1; it is 0`.
- **Changed** The `Persistence:ApplicationRole` section is read with `SettingsReader`: a key it does not read stops the
  migration job, and every mistake in it is named at once, as `<key> must be <expected>`.

### Meadowlark.Foundation.ServiceDefaults

- **Added** `AddServiceDefaults(configure)` takes the settings read from configuration as a `ServiceDefaultSettings`,
  as `AddWebDefaults` does: `Meters` and `ActivitySources` add a service's own to what is exported, and `Health`, the
  now public `HealthEndpointSettings`, may set the health port in code.
- **Changed** The `Health` section is checked by Hosting's `SettingsCheck` when `AddServiceDefaults` is called, as
  Web's sections are: a key that is not `Port`, or a port out of range, throws `InvalidOperationException` from the
  call, naming it as `Health:Port must be …`, where a wrong port stopped `StartAsync` before. The package now depends
  on `Meadowlark.Foundation.Hosting`.

### Meadowlark.Foundation.Templates

- **Changed** The app host has the API and the migration job encrypt their data protection keys with a certificate
  when published to Docker Compose, and the README says how to do the same with Key Vault on Azure Container Apps.
- **Changed** The committed API document types a numeric route or query parameter as an integer only.
- **Changed** The committed API document describes the session's optional `details`.
- **Changed** The architecture tests check the migration job with `MigrationCheck`.
- **Changed** The app host sets the API's allowed hosts with `WithAllowedHosts`.
- **Changed** The API host calls `UseWebDefaults()` and `MapApi()`, the prefix being the default `api`.
- **Changed** A new repository reads its data protection settings with `AzureKeyVaultProtection.FromConfiguration`, and
  has no `KeyProtection` class.
- **Changed** A new repository pins every Meadowlark package at one version, in `MeadowlarkFoundationVersion` in its
  `Directory.Packages.props`.
- **Changed** A new repository takes the `Meadowlark.Foundation.Build` that makes a namespace that does not match its
  file's folder (IDE0130), or a constant that is not PascalCase, an error.

### Meadowlark.Foundation.Web

- **Changed** `MapApi()` maps the API under the `WebPipeline.ApiPrefix` that `UseWebDefaults` was given, and lays out
  the client's pages as the new `WebPipeline.ClientPages` says, so the prefix is said once; it must follow
  `UseWebDefaults`.
- **Removed** `MapApi(prefix)`, `MapApi(prefix, layout)` and `MapSession`, which `MapApi()` maps.
- **Upgrading** Replace `MapApi(prefix)` with `MapApi()` after `UseWebDefaults(new WebPipeline { ApiPrefix = prefix })`,
  `MapApi(prefix, layout)` with `ClientPages = layout` there too, and `MapSession(pattern)` with `MapApi()`.
- **Changed** `AddWebDefaults` writes and reads enums by name, and numbers only as numbers, so the API's document
  types a number as a number and lists an enum's names.
- **Removed** `FitForGeneratedClients` no longer rewrites a number documented as a number or a string, which the
  defaults no longer read.
- **Upgrading** Answers change too: an enum the API gave as a number, or in camelCase by a converter of its own added
  after `AddWebDefaults`, is now its name as C# has it, so check every client that reads one, above all a client already
  installed. A client that sends an enum as a number, or a number as a string, sends its name or a number instead;
  regenerate a client from the API's document. Drop a `[JsonConverter(typeof(JsonStringEnumConverter<...>))]` on an
  enum only the API writes, and the same settings in `ConfigureHttpJsonOptions`, which the defaults now cover; keep it
  on an enum also sent over a message bus or stored as JSON, which the defaults do not reach.
- **Added** `AddSessionDetails<TDetails>()` has the session's answer carry `details`, what an `ISessionDetails` of
  the service's own says of the person, such as its own id for them; without it the answer is as before.
- **Added** `WebDefaults.CompressedFileTypes` sets which of the client's files are compressed, beside
  `DefaultCompressedFileTypes`, such as JSON files a site serves of its own.
- **Added** `AddPersonCheck<TCheck>()` asks an `IPersonCheck` of the service's own whether a signed-in person may keep
  their session, such as whether their account still exists, for each request to an endpoint that needs a person. A
  session it refuses ends; a `ServiceUnavailableException` from it answers 503 and keeps the session. **Replaces** an
  `OnValidatePrincipal` handler that looks the person up.
- **Added** `MapApi()` maps the API under `api`, and `MapApi(prefix, layout)` lays the client's pages out as asked,
  such as `ClientPageLayout.FilePerPage` for a static site.
- **Changed** `WebPipeline.ApiPrefix` is `api` unless set, as `MapApi()` maps it, so `UseWebDefaults()` alone gives
  the API's answers the API's content security policy and `Cache-Control: private, no-store`. A service with no API
  under `api` that relied on neither sets `ApiPrefix = null`.
- **Changed** `MapApi` maps the session only when sign-in is registered, and no longer refuses to run without it, so a
  site no one signs in to maps its API with it, its requests checked, instead of a bare `MapGroup`.
- **Fixed** An endpoint that sets a security header itself, such as `Referrer-Policy: no-referrer` on a feed, keeps its
  own value; the pipeline set every one of them as the answer started, over the endpoint's.
- **Changed** `AddWebDefaults` and `AddCookieSignIn` check their sections with Hosting's `SettingsCheck`: a key no
  setting reads is refused at any depth, not only at the top of the section, the `SignIn` section's keys are checked
  too, and one message names every mistake in every section, each as `<key> must be <expected>` or
  `<key> is not a setting <type> reads`, where each section's first mistake alone was named before.
- **Upgrading** Remove any key the start now refuses, such as a misspelled one under `SignIn`, which changed nothing.

### Meadowlark.Foundation.Web.SignIn

- **Added** A sign-in by name in development answers the session's `details` too, when the service registers them.
- **Added** `SignIn:OpenId:CallbackPath`, or `OpenIdSignInSettings.CallbackPath`, sets where the provider sends the
  browser back after sign-in, `/signin-oidc` unless set; a value that is not a path on this site stops the start.
- **Changed** `AddOpenIdSignIn` refuses a key in the `SignIn:OpenId` section that `OpenIdSignInSettings` does not
  read, and names every mistake in the section at once, as `<key> must be <expected>`.

### Meadowlark.Foundation.Web.Testing

- **Added** `ApiSiteOptions.Web` and `Pipeline` change the web defaults and the pipeline as the service's own
  `AddWebDefaults(configure)` and `UseWebDefaults(pipeline)` do, so a test can run what production runs.
- **Added** `ApiSite.ClientSignedInWithClaims(claims, key, name, roles)` signs a person in with claims of the app's own.
- **Added** `ApiSite` registers an `IPersonSignOuts` and records whom the endpoints sign out everywhere in
  `SignedOutEverywhere`, so an endpoint that needs one can be tested.

## Before 0.11.0

Each package was versioned on its own.

### Meadowlark.Foundation.AppHost.Azure

#### 0.4.0 (2026-12-10)

- **Added** `WithLogAnalyticsLimits(retentionInDays, dailyCapInGb)` on a Container Apps environment, which, published,
  sets the retention and the daily cap of the Log Analytics workspace Aspire makes for it. The figures are the app's.
  An environment given its own workspace with `WithAzureLogAnalyticsWorkspace` stops the publish.
- **Added** `WithLowestCost(backupRetentionInDays = 7)` on a flexible server, such as `database.Server?.WithLowestCost()`,
  which, published, makes it Burstable `Standard_B1ms` with 32 GB of storage, backups kept for the days given in its
  region only, and no high availability, leaving its other settings as they are.

#### 0.3.1 (2026-12-10)

- **Fixed** `WithKeyVaultDataProtection(vault)` on a service that references `vault`, such as through one of its secrets,
  took away the Key Vault Secrets User role Aspire gives such a service, as Aspire gives a vault's default roles only to
  a service with no role of its own on it. Given the vault `AddAzureServiceDatabase` makes, the migration job could no
  longer read the administrator's connection string, and the deploy failed. The service now keeps the roles it had on
  the vault, beside Key Vault Crypto User; one given the database with `WithServiceDatabase` still has none but Crypto
  User.

#### 0.3.0 (2026-12-09)

- **Added** `WithAzureAllowedHosts(otherHosts)`, which, published to Azure Container Apps, sets `AllowedHosts` to the
  host name Azure gives the service's container app, `<service>.<environment's domain>`, or
  `<service>.internal.<environment's domain>` when its `http` endpoint is not external, followed by any other names,
  such as a custom domain, separated by `;`. Run here, or published anywhere else, it changes nothing.
- **Changed** `WithKeyVaultDataProtection(vault)` publishes the vault with purge protection, so a deleted vault and its
  data protection key can be recovered for the vault's retention period, 90 days unless set otherwise, and no one can
  wipe them before. Azure never turns purge protection off once it is on, and a deleted vault keeps its name for the
  retention period, so a deployment torn down cannot make a vault of the same name until then.
  `new KeyVaultDataProtectionOptions { PurgeProtection = false }`, passed as a new third parameter, opts out; every
  service given the same vault must ask for the same.
- **Upgrading** The next deploy of a vault given to `WithKeyVaultDataProtection` turns its purge protection on, and that
  cannot be undone. If the vault is one made and torn down often, such as for tests, pass
  `new KeyVaultDataProtectionOptions { PurgeProtection = false }` to every `WithKeyVaultDataProtection` call that names
  it before deploying. Remove any `ConfigureInfrastructure` of the vault that only turned purge protection on. An app
  host built against 0.2.0 is rebuilt, as the method has a new optional parameter; its source needs no change.

#### 0.2.0 (2026-12-09)

- **Added** `AzureServiceDatabaseNames`, passed to `AddAzureServiceDatabase(..., names: ...)`, which names the
  published flexible server, its Key Vault and the migration job where they depart from `<name>-postgres`,
  `<name>-postgres-kv` and `<name>-migrations`, so an app host takes over a service database already deployed under
  other names instead of adding an empty one beside it. The administrator's login and password parameters follow the
  server's name, `<server>-username` and `<server>-password`. Run here, the names change nothing. The README says what
  else such a takeover needs: the server's settings kept, the services' connection string name, the application role
  and the migration history.
- **Upgrading** `AddAzureServiceDatabase` has a fifth optional parameter, `names`, so an app host built against 0.1.0
  is rebuilt; its source needs no change.
- **Fixed** `WithKeyVaultDataProtection(vault)` on a resource published as a Container Apps job, such as the migration
  job `AddAzureServiceDatabase` adds, which Aspire refused, as it may not have a container app's customization beside
  its own. A job is now given the same Key Vault Crypto User role and `DataProtection__*` settings as a container app,
  and has no `autoConfigureDataProtection` to turn off.

#### 0.1.0 (2026-12-09)

- **Added** `builder.AddAzureServiceDatabase(name, migrations)`, for an Aspire app host that publishes to Azure
  Container Apps. Run here, it makes exactly what `AddServiceDatabase` from `Meadowlark.Foundation.AppHost` makes.
  Published, it adds an Azure Database for PostgreSQL flexible server, `<name>-postgres`, that signs in with a password
  kept in a Key Vault of its own, `<name>-postgres-kv`; its database, `<name>-db`; the same application role and
  generated password; and the migration job, `<name>-migrations`, as a manually started Container Apps job, which
  `aspire deploy` runs in the step `migrate-<name>` and waits for before it provisions the services. It returns
  an `AzureServiceDatabase`, whose `Local` is the `ServiceDatabase` run here and whose `Server` and `Vault` are the
  Azure resources when published.
- **Added** `WithServiceDatabase(AzureServiceDatabase)`, which gives a service the application role's connection string,
  over TLS when published, starts it once the database is up and the migration job has finished, and, published, gives
  it no role on the administrator's vault and provisions it only after the migration job has succeeded.
- **Added** `WithKeyVaultDataProtection(vault)`, which, published to Azure Container Apps, provisions an RSA key, `data-protection`, that may
  only wrap and unwrap, once per vault; gives the service's identity Key Vault Crypto User on the vault; and sets
  `DataProtection__Protection=AzureKeyVault`, `DataProtection__KeyVaultKeyId` and
  `DataProtection__ManagedIdentityClientId`; and turns off the container app's own `autoConfigureDataProtection`. Run
  here, or published anywhere else, it changes nothing but the key.

### Meadowlark.Foundation.AppHost

#### 0.6.0 (2026-12-10)

- **Added** `ContainerAppsBuilderExtensions.IngressNetwork`, `100.100.0.0/16`, the network Azure Container Apps'
  ingress reaches a container from in the environments Aspire makes, to pass to
  `PublishBehindContainerAppsIngress(ingressNetwork)` in place of an app's own constant. The parameterless call still
  trusts any sender.

#### 0.5.0 (2026-12-09)

- **Added** `api.WithClient(name, appDirectory, buildDirectory)` gives a service its JavaScript client from the same
  origin. Run, the client's development server runs as `name` with its `start` script, after the service, on an
  external HTTP endpoint whose port it is told in `PORT`, with the service's address to pass the API's paths on to.
  Published, to Azure Container Apps or Docker Compose alike, the client is built in a Node.js image and
  `buildDirectory`, such as `dist/orders-app/browser`, is copied into the service's image as `wwwroot`; the client is
  not deployed. `ClientOptions` gives another run script, a fixed development port, a development server that starts
  beside the service rather than after it, or a Dockerfile of the client's own and the directory it builds from. The
  package now brings `Aspire.Hosting.JavaScript`.
- **Upgrading** An app host that started the client's development server only when run, and called
  `PublishWithContainerFiles` with a `ContainerFilesSourceAnnotation` when published, replaces both with
  `WithClient`; a service project that built the client in its own publish targets can drop them.
- **Added** `WithCertificateDataProtection()`, which, published to Docker Compose, mounts the PFX file the parameter
  `data-protection-certificate-file` names on the Docker host, read-only, at `/run/secrets/data-protection.pfx`, and sets
  `DataProtection__Protection=Certificate`, `DataProtection__CertificatePath` and `DataProtection__CertificatePassword`,
  from the secret parameter `data-protection-certificate-password`. Every service it is called for shares the two
  parameters, which are added only when a service is published to Compose, so a deploy to anywhere else never asks
  for them. Run here, or published anywhere else, it changes nothing.

#### 0.4.0 (2026-12-09)

- **Changed** `WithHealthProbes()` keeps the health endpoint internal when the app host runs too, not only when it is
  published, even when `WithExternalHttpEndpoints()` is called after it. It is still put back to internal as the app
  starts, so a model read without starting the app sees it internal only when `WithExternalHttpEndpoints()` is called
  first.
- **Upgrading** An app host that called `WithHealthProbes()` after `WithExternalHttpEndpoints()`, or kept a comment
  saying to, may call them in either order.

#### 0.3.0 (2026-12-08)

- **Changed** `WithHealthProbes()`, published, fixes the health endpoint's port in the container at 8081, so the
  platform's probes know where to ask, and keeps the endpoint internal even when `WithExternalHttpEndpoints()` is called
  after it, so the ingress never offers it and Azure Container Apps, which takes one external endpoint, publishes the
  service. Published to Docker Compose, the service also gets a healthcheck that asks `/health/live` every 30 seconds
  with bash's `/dev/tcp`, as the .NET images have no curl; one the app host sets with `PublishAsDockerComposeService`
  is kept. A port the app host moves with `WithEndpoint("health", …)` is the one the healthcheck asks, and publishing
  stops when the health port is another endpoint's too. Run here, nothing changes. The package now brings
  `Aspire.Hosting.Docker`.
- **Added** `WithHealthProbes(options)`, whose `HealthProbeOptions.PublishedPort` gives another published port.
- **Upgrading** A published service's health port moves from the one Aspire picked to 8081; give
  `HealthProbeOptions.PublishedPort` if a service already listens there. An app host that fixed the port, marked
  only its other endpoints external or added the Compose healthcheck itself can drop that code.

#### 0.2.0 (2026-12-08)

- **Added** `PublishBehindContainerAppsIngress()`, for a service published to Azure Container Apps: it sets
  `ASPNETCORE_FORWARDEDHEADERS_ENABLED` and `ForwardedHeaders__TrustAnyProxy`, so the service takes the visitor's address
  and scheme from the environment's ingress and `Meadowlark.Foundation.Web` starts. It applies only when the service is
  published to a Container Apps environment, the one it is bound to or the app host's only compute environment; run, or
  published to Docker Compose or Kubernetes, it changes nothing. `PublishBehindContainerAppsIngress(ingressNetwork)`
  trusts only that network instead, as `ForwardedHeaders__KnownNetworks__0`, for an environment where something besides
  the ingress can reach the container. Aspire sets `ASPNETCORE_FORWARDEDHEADERS_ENABLED` on each published project with
  an endpoint, so a published web host that lists no proxy stops as it starts.
- **Added** `ProjectHost.BuildAsync(resource, entryPoint, options, cancellationToken)`, in
  `Meadowlark.Foundation.AppHost.Testing`, for a service's tests: it reads the environment the app host's model gives a
  resource, as published by default, and runs the host's entry point with it until it has built its host, so a key the
  app host gives and the host does not read, which `AddSettings` refuses, fails the test instead of the deploy. The host
  is never run, even when it is built after the test gave up on it. `ProjectHostOptions` reads the environment as run
  instead, and gives values in place of the app host's expressions.

#### 0.1.0 (2026-12-07)

- **Added** `builder.AddServiceDatabase(name, migrations)`, for an Aspire app host: a Postgres container with its data
  in a volume, its database, a generated secret for the application role's password, kept in the app host's user
  secrets, and the migration job, which waits for the database, migrates it as the administrator and keeps the role in
  step. It returns a `ServiceDatabase`, whose `Server`, `Database` and `Migrations` builders change what it made, and
  `ServiceDatabaseOptions` names another role or leaves out the volume.
- **Added** `WithServiceDatabase(database)`, which gives a service the application role's connection string, never the
  administrator's, and starts it once the database is up and the migration job has finished.
- **Added** `WithHealthProbes()`, which gives a .NET project a `health` endpoint on the port `Health__Port` names, kept
  out of its other endpoints, and probes `/health/live` and `/health/ready` there, as
  `Meadowlark.Foundation.ServiceDefaults` answers them.

### Meadowlark.Foundation.Architecture.Xunit

#### 0.3.1 (2026-12-08)

- **Changed** Depends on `Meadowlark.Foundation.Architecture` 0.7.1, whose `RegistrationCheck` counts a typed client
  from `AddHttpClient` as registered by type.

#### 0.3.0 (2026-12-07)

- **Changed** Depends on `Meadowlark.Foundation.Architecture` 0.7.0, so each violation a failure lists names its
  subject once, before its message, instead of twice for the registration, solution and package-free checks.
- **Upgrading** As for `Meadowlark.Foundation.Architecture` 0.7.0: a test that asserts on a violation's message drops
  the subject from the start of the expected text.

#### 0.2.1 (2026-12-06)

- **Changed** Depends on `Meadowlark.Foundation.Architecture` 0.6.0, whose dependency table check reads several
  projects in a row, adds "also" rows to their pattern row, and reports cells that name no project without saying
  "none".
- **Upgrading** As for `Meadowlark.Foundation.Architecture` 0.6.0: write "none" in each references cell that names no
  project, and give an exception inside a pattern row's cell a row of its own.

#### 0.2.0

The changes up to this version are in the repository's commit history.

### Meadowlark.Foundation.Architecture

#### 0.7.1 (2026-12-08)

- **Fixed** `RegistrationCheck` reported a typed client, registered with `AddHttpClient<TClient>` or
  `AddHttpClient<TClient, TImplementation>`, as a factory lambda, though the framework registers every typed client
  through a factory of its own. A typed client now counts as registered by type, and so do the implementations of the
  interface it is registered as.
- **Changed** `RegistrationCheck` counts a type a factory makes as registered: an implementation of one of the
  library's interfaces that a public method of a registered type returns, or returns a task of, such as a reader made
  for a path given at run time. Before, giving such a type an interface, as `csharp 8` asks, made the check report it.

#### 0.7.0 (2026-12-07)

- **Changed** Each violation names its subject once: `Location` names it, and `Message` no longer repeats it, so a
  failure reads "src/Tools/Tools.csproj: is not in …" rather than "src/Tools/Tools.csproj: src/Tools/Tools.csproj is
  not in …". The registration, solution and package-free checks' messages lose their leading subject.
- **Upgrading** A test that asserts on a violation's `Message` from the registration, solution or package-free check
  drops the subject from the start of the expected text, or asserts on `ToString()`, which still starts with it.

#### 0.6.0 (2026-12-06)

- **Added** A dependency table row may name several projects in its first cell, such as `` `Messaging`, `Shared` ``;
  each gets the row's references. Before, only the first was read.
- **Added** An exact row whose references cell starts with "also" adds to the references of the pattern row its project
  matches, instead of repeating them.
- **Changed** A references cell that names no project in backticks is reported unless it says "none" or "no project",
  since words such as "anything" allowed nothing.
- **Changed** A slice row, such as `X.Services`, whose references name a project the row itself covers is reported,
  since every slice's project could then reference that one. A wildcard row such as `*` is not.
- **Upgrading** Write "none" in each references cell that allows no project and names none, and move an exception
  written inside a slice row's cell to an exact row of its own, with "also" to keep the pattern row's references.

#### 0.5.0

The changes up to this version are in the repository's commit history.

### Meadowlark.Foundation.Build

#### 0.6.1 (2026-12-08)

- **Added** A code fix for `MF0006` names each argument passed by position after the parameter at its position, so
  "Fix all" in the IDE, or `dotnet format analyzers --diagnostics MF0006`, names a repository's calls at once. Several
  arguments of an expanded `params` parameter become one collection expression, or for a `params` array an array
  creation where that would bind another constructor or before C# 12. A call is named only if it still builds the
  record with the same constructor and compiles.

#### 0.6.0 (2026-12-08)

- **Changed** `MF0010` also reports a comment citing a plan named `<anything>-plan.md`, such as `docs/suite-plan.md`,
  as it reported `plan-<anything>.md`.
- **Changed** `MF0006` reports a call that builds a positional record of more than three parameters with any argument
  passed by position, instead of the record's declaration, which named arguments make harmless.
- **Changed** `System.Console`'s ban points to `IConsole` from `Meadowlark.Foundation.Platform`.
- **Upgrading** Name every argument of each newly reported call, and remove the `MF0006` suppressions on records'
  declarations, which no longer report anything.
- **Upgrading** Say the fact each newly reported comment cites a `*-plan.md` file for, as for the plan files `MF0010`
  reported before.

#### 0.5.0 (2026-12-06)

- **Changed** MF0003 no longer asks for a comment on a `!` in tests and libraries only tests use, which `csharp 14` no
  longer requires there; it still reports null guards in them. A repository that turned MF0003 off in its tests can
  turn it back on.

- **Added** MF0010 reports a comment that cites a plan or a decision record by its file or folder, such as
  `docs/plan-deletion.md` or `docs/decisions/`, an error like MF0005.
- **Upgrading** Rewrite each comment MF0010 reports to say the fact the plan or record holds. To do that over time, add
  `MF0010` to `NoWarn` where the comments are, and list them as existing code not to copy.

- **Fixed** MF0001 reads a capital before a digit as the start of a code, so `AP2Factory` ("a P2 factory") is no
  longer reported; `MaxUTF8Length` still is.
- **Fixed** MF0003 accepts the comment of a `!` at the end of a chain over several lines on the line of the `!` or the
  line above it, as well as on the line above the chain.

#### 0.4.1 (2026-12-06)

- **Changed** MF0004 no longer counts test methods, those with xUnit's `Fact` attribute or one derived from it such as
  `Theory`, toward a type's method limit; helpers and the line limit still count.
- **Changed** Test projects and packages used only by tests may use `System.IO.File`, `Directory`, `FileInfo`,
  `DirectoryInfo`, `FileStream` and `Path.GetTempPath`; the bans moved to `BannedSymbols.Files.txt`, which applies to
  the rest.
- **Changed** CA1716 and CA1062 are off, and CA1848 and CA1873 only suggest, so Visual Basic keywords in names, missing
  null guards and log calls without `LoggerMessage` no longer fail the build.

#### 0.4.0

The changes up to this version are in the repository's commit history.

### Meadowlark.Foundation.DataProtection.Azure

#### 0.1.0 (2026-12-09)

- **Added** `AzureKeyVaultProtection.Way`, a `KeyProtectionWay` for `Meadowlark.Foundation.DataProtection` 0.2.0 that
  `DataProtection:Protection` names as `AzureKeyVault`, `AzureKeyVaultProtection.Name`: it wraps each data protection
  key with the Azure Key Vault key `DataProtection:KeyVaultKeyId` names, reached as the managed identity
  `DataProtection:ManagedIdentityClientId` names, or, unset, as `DefaultAzureCredential` does by default. Both are read
  when the keys are first used.

### Meadowlark.Foundation.DataProtection

#### 0.2.0 (2026-12-09)

- **Changed** `SharedDataProtection.FromConfiguration` reads, checks and acts on the `Protection` settings, and loads
  the certificate or key, only when the host is started or the key ring is first read or written; never while the
  host is built, as data protection is registered, nor when `IDataProtectionProvider` is made or options are checked
  on start. So a host that is only built, such as with `ProjectHost` in a test, needs none of them, and settings added
  to the configuration after the call are the ones used. A deployment whose settings are unusable still fails to
  start, naming the setting, through a hosted service, since ASP.NET's own read of the key ring as the host starts
  only logs a failure.
- **Changed** A certificate or key that could not be loaded is loaded again on the next use, so a secret mounted a
  moment late does not fail the process until it restarts.
- **Changed** Every known way is registered, whichever `Protection` names, so keys one way encrypted stay readable after
  a deployment moves to another, while the settings that way decrypts with, such as `CertificatePath`, stay set.
- **Changed** The `Certificate` way names `CertificatePath` when its file cannot be read as a PFX file with
  `CertificatePassword`, or its certificate has no private key.
- **Added** `DataProtection:PreviousCertificates`, each a `Path` and a `Password`, such as
  `DataProtection__PreviousCertificates__0__Path`: certificates kept after `CertificatePath` is rotated, only to decrypt
  the keys they encrypted. Keep one until every key it encrypted has expired, a year at most.
- **Removed** `KeyProtectionWay.Protect`, which ran as data protection was registered, once the settings were checked.
- **Added** `KeyProtectionWay.Register`, which runs as data protection is registered, for every way given, before any
  setting is checked, given the live `DataProtection` section. It registers factories that read the section when first
  resolved; what it registers to configure `KeyManagementOptions`, which sets the encryptor of new keys, runs only when
  `Protection` names the way, after its `RequiredSettings` are checked.
- **Upgrading** A `KeyProtectionWay` sets `Register` instead of `Protect`, and reads its settings only inside the
  factories it registers, such as `ProtectKeysWithAzureKeyVault(services => keyId(section), services =>
  credential(section))` instead of `ProtectKeysWithAzureKeyVault(keyId(section), credential(section))`. For Azure Key
  Vault, take `AzureKeyVaultProtection.Way` from `Meadowlark.Foundation.DataProtection.Azure` instead, whose key setting
  is `KeyVaultKeyId`. A test that expected the host's build to throw for unusable settings now expects its start, or the
  first use of the keys, to. A process that starts its host with no key material, such as a build that writes an API's
  OpenAPI document by starting it, does not register data protection from configuration there, as
  `Meadowlark.Foundation.Persistence.Postgres` does not.

#### 0.1.0 (2026-12-07)

- **Added** `AddSharedDataProtection`, for the processes that read the data protection keys and make none, and
  `AddDataProtectionKeyStock` with `IDataProtectionKeyStock`, for the one that stores them a year ahead and copies them
  once from the store they were kept in before. `SharedDataProtection` names the application and how the keys are
  encrypted. The store comes from another package, such as `Meadowlark.Foundation.Persistence.Postgres`.
- **Added** `SharedDataProtection.FromConfiguration(builder, ways)`, which reads the `DataProtection` section:
  `Protection` names how the keys are encrypted, `Certificate`, built in, from the PFX file `CertificatePath` with the
  password `CertificatePassword`, or a `KeyProtectionWay` the caller gives by name, such as `AzureKeyVault`, and
  `ApplicationName`, if set, the application name. Outside development an unset `Protection` refuses to start, as does
  an unknown one or a missing setting the way needs, each naming the setting, so no deployment stores the keys
  unencrypted; they are checked as data protection is registered with the result.

### Meadowlark.Foundation.Hosting

#### 0.4.1 (2026-12-08)

- **Added** `builder.AddLocalSettings()` reads `appsettings.Local.json` from the content root in Development only: a
  developer's own values for their machine, kept out of source control. It comes after the tracked settings files,
  `appsettings.json`, `appsettings.Development.json` and `{ApplicationName}.settings.json` and its Development file, so
  it overrides them and user secrets, environment variables and the command line still override it; a builder that
  reads none of them reads it last. A missing file is fine, and a change is reloaded as the tracked files' are. Hosting now depends on `Microsoft.Extensions.Configuration.Json`.

#### 0.4.0 (2026-12-07)

- **Added** Metrics on the `Meadowlark.Foundation.Hosting` meter: `meadowlark.job.passes`, each pass counted by job
  and outcome, and `meadowlark.job.pass.duration`, how long it took. `Meadowlark.Foundation.ServiceDefaults` 0.2.0
  exports them.
- **Added** `builder.AddSettings<TSettings>("Market")` binds a service's own section to a record, checks it and
  registers it: a key no property reads, at any depth, a value that breaks a data annotation, or one that
  `ICheckedSettings.Check` refuses through `SettingsCheck.Require`, `Within` and `Each` stops the start, every mistake
  named by its configuration key in one message. Hosting now depends on `Microsoft.Extensions.Configuration.Binder`.
- **Added** `SettingsReader.Read<TSettings>(configuration, "Market")` reads and checks a section as `AddSettings` does
  without registering it, and `SettingsReader.ProblemsOf(settings, "Market")` lists what is wrong with settings made in
  code, for their tests.
- **Added** `ClaimsPrincipal.PersonKey()` and `RequiredPersonKey()`, the key a signed-in person is known by: their
  `NameIdentifier` claim, else their `Name`. The Web package's rate limits and the Postgres package's sessions read it,
  so a service that keeps a person's data under it agrees with both.

#### 0.3.0 (2026-12-07)

- **Added** `IHostApplicationBuilder` forms of `AddScheduledJob<TJob>`, `AddRunOnceJob<TJob>` and
  `AddHostingServices`, which return the builder, so a composition root registers everything on the builder. The
  `IServiceCollection` forms stay, for library code.
- **Added** `ApiDocumentBuild.IsRunning`: whether this process is the build writing an API's OpenAPI document, which
  `Microsoft.Extensions.ApiDescription.Server` does by starting the API's host inside its `GetDocument.Insider` tool.
- **Changed** In that build no scheduled job runs: `AddScheduledJob` registers the job but not its hosted service, so
  the build reaches nothing a job works on, such as a database. Before, every job started with the host.

- **Added** `JobStatus.LockUnreachable`: whether the process stands by because its `IJobLock` failed, such as during
  a database outage, rather than because another process holds the job.
- **Fixed** A process whose job lock failed logged that another process ran the job and showed `HeldElsewhere` on its
  board, so during a database outage a service of one process seemed to have another. It now logs only the lock's
  failure and shows `LockUnreachable`.

#### 0.2.0 (2026-12-07)

- **Added** `StepTimings.Steps` lists the steps marked in a run so far, each a `TimedStep` with its name, time and
  note, so a test can check which steps a service marked and with what notes.
- **Changed** Registering a scheduled job now reads the host configuration's `Jobs` section, with no other call,
  where 0.1.0 read it only when the composition root bound it to `JobSettings`: a job is switched off by its name in
  `Jobs:Off`, or by its own `Jobs:<name>:Enabled=false`, which a later settings file adds to instead of overwriting
  `Jobs:Off` by position. A name no registered job has, or an `Enabled` that is neither true nor false, stops the host
  at startup.
- **Upgrading** Check the `Jobs` section of each host's settings, which now takes effect whether or not the host bound
  it: a `Jobs:<name>:Enabled`, which 0.1.0 ignored, switches its job off when false, and stops the host if it names no
  registered job or is neither true nor false. A binding of the section to `JobSettings` of your own, such as
  `services.Configure<JobSettings>(configuration.GetSection("Jobs"))`, is no longer needed and can go.

#### 0.1.0

The changes up to this version are in the repository's commit history.

### Meadowlark.Foundation.Persistence.Postgres.Testing

#### 0.2.0 (2026-12-07)

- **Added** `PostgresServerFixture`, an xUnit v3 assembly fixture that starts one `PostgresTestServer` for a test
  assembly, removes it after the last test, and creates a database for each test that asks. A test assembly derives a
  sealed class that names its image and declares it with `[assembly: AssemblyFixture(...)]`. The package now depends
  on `xunit.v3.extensibility.core`.
- **Upgrading** A test assembly that copied the README's wrapper around `PostgresTestServer` can replace it with
  `public sealed class PostgresServer() : PostgresServerFixture("<image>");`, keeping its `AssemblyFixture`
  declaration and the tests that take it through their constructors. Nothing changes for one that keeps its own.
- **Changed** `PostgresTestServer.CreateDatabaseAsync` returns a connection string with pooling off
  (`Pooling=false`), so a run that creates a database per test no longer keeps a pool of idle connections for each
  and cannot pass the server's connection limit.
- **Upgrading** A consumer that appended `;Pooling=false` to the connection string can drop it; keeping it changes
  nothing. One that relied on pooling across a test's connections now opens a new connection each time.

#### 0.1.0

The changes up to this version are in the repository's commit history.

### Meadowlark.Foundation.Persistence.Postgres

#### 0.7.0 (2026-12-09)

- **Changed** After keeping the application role in step, the migration job signs in as it, to the same host and
  database with the same SSL settings, and fails, naming the role and the database, when it cannot. Before, a role the
  services could not sign in as, such as one without `CONNECT` on the database, passed the deploy and failed only once
  the services started.
- **Upgrading** If the migration job now fails saying the application role cannot sign in, fix what the error names
  before the services start, such as with `GRANT CONNECT ON DATABASE <database> TO <role>`.
- **Added** `AddPostgresMigration<TContext>(PostgresMigration)` and `TableRights`: a context can give the application
  role fewer rights than reading, adding, changing and deleting rows, on all its tables with
  `ApplicationRoleRights` or on some entity types' tables with `ApplicationRoleRightsByEntity`, such as no `UPDATE` on a
  table whose rows are only added and deleted. Every right stays the default.

#### 0.6.0 (2026-12-09)

- **Changed** Depends on `Meadowlark.Foundation.DataProtection` 0.2.0, which checks the `DataProtection` settings, and
  loads the certificate or key, only when the host starts or the keys are first read or stored, so a service's host is
  built, and its options, including the keys table, are checked, without them.
- **Upgrading** Follow the Upgrading entries of `Meadowlark.Foundation.DataProtection` 0.2.0, which this version brings
  with it.

#### 0.5.1 (2026-12-08)

- **Changed** Depends on `Meadowlark.Foundation.Hosting` 0.4.1, which adds `AddLocalSettings`.

#### 0.5.0 (2026-12-07)

- **Added** `AddPostgresDevelopmentData<TContext, TData>()` and `IDevelopmentData<TContext>`: in `Development` only, the
  migration job adds a developer's starting rows after migrating.
- **Added** `HasRowVersion`, `ExpectVersion` and `SaveUnlessChangedAsync`, in the `Concurrency` namespace: an entity's
  version is the row's `xmin`, an edit says which version it was made to, and a save of a row changed since answers
  false instead of overwriting it, for the endpoint to answer 409.
- **Changed** An outbox event whose handler has failed `OutboxSettings.MaxAttempts` times, 80 unless set (about three days), is stuck: it
  is logged once as critical and no longer tried, but stays in the table. Before, every event was tried for ever.
- **Added** `IStuckOutboxMessages<TContext>`, registered by `AddOutbox`, lists stuck events with their last error, and
  sends one, or all, back to be tried at once.
- **Added** Metrics on the `Meadowlark.Foundation.Persistence.Postgres` meter: `meadowlark.outbox.deliveries`, counted
  by outbox, event and outcome, and `meadowlark.outbox.delivery.wait`, how long a delivered event waited.
- **Upgrading** An outbox whose events may fail for longer than about three days before someone fixes the handler sets
  `MaxAttempts` higher; otherwise, watch for the critical log or the `stuck` outcome and retry with
  `IStuckOutboxMessages`.
- **Changed** Depends on `Meadowlark.Foundation.Hosting` 0.4.0, and keys each session by `PersonKey()`, the same rule
  as before.
- **Changed** `ContextsWithPendingModelChanges` throws an `InvalidOperationException` naming the context and its
  `PostgresContext.MigrationsAssembly` when that assembly cannot be loaded, because the project calling it does not
  reference it, instead of EF's `FileNotFoundException`, which named only the assembly.

#### 0.4.0 (2026-12-07)

- **Added** `IServiceProvider.ContextsWithPendingModelChanges()`, the contexts the migration job migrates whose model
  differs from their migrations' snapshot, each built as the job builds it, without connecting. A test of the
  migration host asserts it is empty, so a change to how a context is registered, such as `SnakeCaseNames` turning on
  by default, fails the test instead of the deploy.
- **Changed** The migration job refuses a context whose history table records none of its migrations while tables
  its model maps already exist, naming them and `PostgresContext.HistorySchema`, and migrates nothing more. The
  database was migrated with the history elsewhere, such as in `public` before 0.3.0, and the job would otherwise apply
  every migration again from the first, failing on a table that exists.

#### 0.3.0 (2026-12-07)

- **Changed** `AddPostgresDataProtection` and `AddPostgresDataProtectionKeys` moved to
  `PostgresDataProtectionHostApplicationBuilderExtensions`, in the same namespace, so a call compiles as it is; code
  built against 0.2 is rebuilt.
- **Added** `IHostApplicationBuilder` forms of `AddPostgresMigration<TContext>`, `AddPostgresServices`,
  `AddOutbox<TContext>` and `AddOutboxEvent<TContext, TEvent, THandler>`, which return the builder, so a composition
  root registers everything on the builder, beside `AddPostgresContext` and `AddPostgresMigrationJob`. The
  `IServiceCollection` forms stay, for library code.
- **Changed** `PostgresContext.SnakeCaseNames` is on by default, so a context's tables, columns, keys and indexes get
  snake_case names unless it is turned off.
- **Changed** When `PostgresContext.HistorySchema` is null, a context's migrations history table goes in the schema
  its model's `HasDefaultSchema` sets, so each context keeps its own history without saying so. Before, EF left the
  table unqualified, so Postgres put it in the first schema of the search path, usually `public`, and every context of
  the database shared it. A model with no default schema still leaves it unqualified.
- **Upgrading** Keep an already migrated database as it is. A context that did not set `SnakeCaseNames` sets
  `SnakeCaseNames = false`, or its next migration renames every table, column, key and index. A context whose model
  calls `HasDefaultSchema` and that did not set `HistorySchema` sets `HistorySchema = "public"`, or whichever schema
  `SELECT table_schema FROM information_schema.tables WHERE table_name = '__EFMigrationsHistory'` gives, or the
  migration job, finding no history, applies every migration again. A context that set `SnakeCaseNames = true` and
  `HistorySchema` to its model's default schema, as a repository made by the template does, may drop both.
- **Changed** In the build that writes an API's OpenAPI document, which `ApiDocumentBuild.IsRunning` from
  `Meadowlark.Foundation.Hosting` tells, nothing connects to a database: `AddPostgresContext` needs no connection
  string and uses none that is set, and adds no readiness check; `AddPostgresDataProtection` keeps the keys in memory and
  does not call `SharedDataProtection.Protect`; `AddPostgresJobLock` needs no connection string and adds no lock; and
  the sessions' sweeper, like every scheduled job, does not run. Before, that build needed a placeholder connection
  string, and read the keys from, and took the sweeper's lock on, whatever database it named.
- **Upgrading** A service that kept that build off the database itself, such as with a placeholder connection string,
  an in-memory key store or `Jobs:session-sweeper:Enabled=false` set only under `GetDocument.Insider`, can drop it.

- **Changed** A service no longer makes data protection keys, and the migration job's application role may only read
  a migrated schema's `data_protection_keys` table. Whoever could write as the application, such as through SQL
  injection or with the role's password, could add a key they knew, which ASP.NET accepts even when
  `ProtectKeysWith…` encrypts its own, and forge sessions with it, or rewrite or delete every key.
- **Added** `builder.AddPostgresDataProtectionKeys<TContext>()`, for the migration host: after migrating, the job
  stores data protection keys for a year ahead, each taking over two days before the one before it expires, through
  `Meadowlark.Foundation.DataProtection`. Given `importFrom`, the store the keys were kept in before, such as ASP.NET's
  Redis store, it first copies its keys and revocations into the table, as they are, so what they protected stays
  readable.
- **Changed** `AddPostgresDataProtection` and `AddPostgresDataProtectionKeys` take a `SharedDataProtection`, in place of
  the `protect` callback, with an `ApplicationName` that several services, such as an API and a worker, can share.
- **Upgrading** Replace `AddPostgresDataProtection<TContext>(protect)` with
  `AddPostgresDataProtection<TContext>(new SharedDataProtection { Protect = protect })`. In the migration host, call
  `AddPostgresDataProtectionKeys` with the same context and `SharedDataProtection`, and run the job at least once a
  year. A service with no key that has not expired cannot protect anything until the job has run. A service that set
  its own application discriminator sets `ApplicationName` to it instead, or it can no longer read what it protected.
- **Fixed** The migration job also fails, naming `Persistence:ApplicationRole:Name`, when that role owns, or is a
  member of the owner of, a table, view, sequence or function in a migrated schema, or is a member of
  `pg_read_all_data`, `pg_write_all_data`, `pg_read_server_files`, `pg_write_server_files`,
  `pg_execute_server_program`, `pg_signal_backend`, `pg_monitor`, `pg_checkpoint` or `pg_create_subscription`. It set
  such a role's password and kept those rights, so the services ran with them.
- **Upgrading** If the migration job now fails naming `Persistence:ApplicationRole:Name`, give the objects the error
  names to the role the migrations connect as, or take the predefined roles it names from the application role.
- **Changed** `AddPostgresDataProtection` and `AddPostgresSessions` stop the host from starting, with an
  `OptionsValidationException` naming `HasDataProtectionKeys()` or `HasSessions()` and the context, when the context's
  model lacks it. Before, the first read of the key ring or the first sign-in failed, with an error naming an internal
  type.
- **Changed** `AddPostgresMigrationJob` fails when `Persistence:ApplicationRole:Name` is set without
  `Persistence:ApplicationRole:Password`, as it already did for the password without the name. Before, the job only
  logged a warning and skipped the grants, so the tables the latest migrations added stayed closed to the role.
- **Upgrading** If the migration host now fails naming `Persistence:ApplicationRole:Password`, set the password where
  the name is set, or remove the name where no role is wanted, such as in tests.
- **Changed** Depends on `Meadowlark.Foundation.Hosting` 0.3.0.

#### 0.2.0 (2026-12-07)

- **Changed** Depends on `Meadowlark.Foundation.Hosting` 0.2.0.
- **Added** `services.MigratedContexts()` lists the contexts added with `AddPostgresMigration`, in the order the
  migration job migrates them, read from the registrations without building a container.
- **Added** `services.AddPostgresContext<TContext>(configuration, context)` registers a context on an
  `IServiceCollection`, reading its connection string from the configuration given, as the `IHostApplicationBuilder`
  overload does, so code that registers on the services alone need not take the builder.
- **Added** `PostgresContext.ReadinessCheck`, on by default: turned off, the context's database gets no `postgres-`
  readiness check, such as when Aspire's Npgsql integration already adds one.
- **Added** `ICollisionRetry` runs work again on a serialization failure or deadlock, as `ISerializableWork` does,
  but opens no transaction: the body opens its own at the isolation level it needs, or runs without one.
  `AddPostgresServices`, and so `AddPostgresContext`, registers it.
- **Fixed** Signing in on a request that already carries a session, which the cookie handler renews rather than
  replaces, now moves the session to the person signing in, so `IPersonSessions.EndAllAsync` ends it for them and no
  longer for whoever signed in on it before.
- **Fixed** The migration job fails, naming `Persistence:ApplicationRole:Name`, when that role already exists with more
  rights than the grants give it: when it is, or is a member of, the role the job connects as, owns a migrated schema
  or is a member of its owner, or has `SUPERUSER`, `CREATEROLE`, `CREATEDB`, `BYPASSRLS` or `REPLICATION`. It set
  such a role's password and kept its rights, so the services ran with them.
- **Upgrading** If the migration job now fails naming `Persistence:ApplicationRole:Name`, set it to a role made for
  the application alone, or a name no role has yet so the job makes one, or take the rights the error names from it.
- **Added** `AddPostgresDataProtection<TContext>(protect)`, which encrypts each data protection key before it is
  stored, such as with Azure Key Vault or a certificate, so reading the keys table is not enough to forge a session.

#### 0.1.0

The changes up to this version are in the repository's commit history.

### Meadowlark.Foundation.Platform.Testing

#### 0.1.2 (2026-12-08)

- **Changed** Depends on `Meadowlark.Foundation.Platform` 0.2.0, with synchronous text reads and `IConsole`.
- **Added** `InMemoryConsole`, an `IConsole` that reads given input and keeps what is written, in `Written` and
  `ErrorWritten`.

#### 0.1.1

The changes up to this version are in the repository's commit history.

### Meadowlark.Foundation.Platform

#### 0.2.0 (2026-12-08)

- **Added** `fileSystem.ReadAllText(path)` and `ReadAllLines(path)` read a file synchronously, for code that is
  synchronous itself, such as a parser run inside a script engine. Prefer `ReadAllTextAsync` wherever the caller can
  wait.
- **Added** `IConsole`, implemented by `ProcessConsole` and registered by `AddPlatformServices`: standard output, error
  and input, for a command-line tool to print its usage or read its input with `System.Console` banned.

#### 0.1.1

The changes up to this version are in the repository's commit history.

### Meadowlark.Foundation.ServiceDefaults

#### 0.3.0 (2026-12-09)

- **Added** Npgsql's traces and metrics are recorded, from its `Npgsql` activity source and meter, as Aspire's Npgsql
  integration recorded them, so a service that registers its contexts with `AddPostgresContext` shows its database
  commands as spans and its connection pools' metrics on the dashboard.

#### 0.2.1 (2026-12-08)

- **Added** `/health/ready` leaves out checks tagged `HealthEndpoints.NotForReadinessTag`, so an outage of a connection
  the service can work without no longer takes it out of rotation. Tag a check another package registers, such as
  Aspire.Npgsql's, with `builder.Services.AddHealthChecks().ExcludeFromReadiness("PostgreSql")`; a name that matches
  no check stops the process from starting. Every check without the tag still counts, as before.

#### 0.2.0 (2026-12-07)

- **Added** Metrics from the Foundation packages' `Meadowlark.Foundation.*` meters are exported: job passes and how
  long they took, outbox deliveries, failures and stuck messages, and requests refused as cross-site or from an
  unlisted proxy.

#### 0.1.0

The changes up to this version are in the repository's commit history.

### Meadowlark.Foundation.Templates

#### 0.7.3 (2026-12-10)

- **Changed** A new repository takes `Meadowlark.Foundation.AppHost` 0.6.0, which adds
  `ContainerAppsBuilderExtensions.IngressNetwork`.

#### 0.7.2 (2026-12-10)

- **Changed** A new repository takes `Meadowlark.Foundation.Web.SignIn` 0.5.0, which no longer shows a person's
  `preferred_username`, often their email, as their name when the provider's ID token has no `name`, and no longer
  brings the vulnerable `Microsoft.Bcl.Cryptography` 10.0.2.

#### 0.7.1 (2026-12-09)

- **Changed** A new repository takes `Meadowlark.Foundation.Persistence.Postgres` 0.7.0, whose migration job checks
  that the application role signs in, and `Meadowlark.Foundation.ServiceDefaults` 0.3.0, which records Npgsql's traces
  and metrics.

#### 0.7.0 (2026-12-09)

- **Changed** A new repository's API no longer sets `"AllowedHosts": "*"`, and its app host gives it `AllowedHosts`
  from the `<name>-allowed-hosts` parameter when publishing, so `aspire publish` and `aspire deploy` ask for the host
  names it is reached by; under `aspire run` it answers for any host.
- **Changed** A new repository takes `Meadowlark.Foundation.Web` 0.10.0, `Meadowlark.Foundation.Web.SignIn` 0.4.0 and
  `Meadowlark.Foundation.Web.Testing` 0.8.0, whose API signs a person out everywhere when they sign out and refuses to
  start outside Development without `AllowedHosts`, and whose client pages answer a path under `/health` 404.
- **Changed** A new repository's app host gives the API its client with `WithClient`, from
  `Meadowlark.Foundation.AppHost` 0.5.0: run, the client's development server, as before; published, the client is
  built in a Node.js image and its build copied into the API's image as `wwwroot`, for Azure Container Apps and Docker
  Compose alike. The API's project no longer builds the client in `dotnet publish`, and `-p:BuildClient` is gone.
- **Upgrading** A repository made by an earlier version takes `Meadowlark.Foundation.AppHost` 0.5.0 and
  `Meadowlark.Foundation.Web` 0.10.0, then:
  - In `src/Web.Api.Host/Web.Api.Host.csproj`, deletes the `ClientDirectory`, `ClientBuildDirectory` and `BuildClient`
    properties and the `BuildClient` and `PublishClient` targets, and adds
    `<OpenApiGenerateDocuments Condition="'$(RuntimeIdentifier)' != ''">false</OpenApiGenerateDocuments>`, so building
    the API's image for another system does not run the OpenAPI document's tool on it.
  - In `src/AppHost/Program.cs`, replaces the client's `AddJavaScriptApp` and its `IsRunMode` branch with
    `.WithClient("<name>-client", "../../angular-app", "dist/<name>-app/browser")` on the API.
  - Adds `angular-app/.dockerignore` holding `node_modules/`, `dist/`, `.angular/`, `coverage/` and `src/paraglide/`.
  - Drops `-p:BuildClient=false` from any CI job that publishes the API.
- **Changed** A new repository takes `Meadowlark.Foundation.Persistence.Postgres` 0.6.0, whose data protection
  settings are checked only when the keys are first used, and encrypts its keys with Azure Key Vault through
  `Meadowlark.Foundation.DataProtection.Azure` 0.1.0, which replaces its own references to the Azure packages. Its
  key setting is now `DataProtection:KeyVaultKeyId`, not `DataProtection:KeyId`, and
  `DataProtection:ManagedIdentityClientId` may name the identity that reaches the vault.
- **Upgrading** In a repository made by an earlier version, once it references `Meadowlark.Foundation.Persistence.Postgres`
  0.6.0, replace the `AzureKeyVault` entry of `KeyProtection.Ways` in `src/Host.Persistence/KeyProtection.cs`, which
  sets `Protect`, with `[AzureKeyVaultProtection.Name] = AzureKeyVaultProtection.Way`; reference
  `Meadowlark.Foundation.DataProtection.Azure` 0.1.0 from `Host.Persistence` in place of
  `Azure.Extensions.AspNetCore.DataProtection.Keys` and `Azure.Identity`; and, in each deployment, rename the
  `DataProtection__KeyId` setting of the API and the migration job to `DataProtection__KeyVaultKeyId`.

#### 0.6.6 (2026-12-09)

- **Changed** A new repository takes `Meadowlark.Foundation.AppHost` 0.4.0, whose health endpoint stays internal when
  the app host runs too.

#### 0.6.5 (2026-12-08)

- **Added** A new repository's API reads `src/Web.Api.Host/appsettings.Local.json` in Development, through
  `AddLocalSettings` from `Meadowlark.Foundation.Hosting` 0.4.1, which it now references; git ignores the file and
  publish leaves it out.
- **Changed** A new repository takes `Meadowlark.Foundation.Persistence.Postgres` 0.5.1, which depends on Hosting 0.4.1.
- **Changed** A new repository takes `Meadowlark.Foundation.AppHost` 0.3.0, whose health probes listen on 8081 and stay
  internal when published, with a Docker Compose healthcheck.
- **Changed** A new repository takes `Meadowlark.Foundation.Web` 0.9.0, `Meadowlark.Foundation.Web.SignIn` 0.3.0 and
  `Meadowlark.Foundation.Web.Testing` 0.7.0, and its API host passes `ApiPrefix = "api"` to `UseWebDefaults`: the API's
  answers carry `SecurityHeaders.ApiPolicy` and `Cache-Control: private, no-store`, as a slice's `ApiSite` tests see
  them.

#### 0.6.4 (2026-12-08)

- **Changed** A new repository takes `Meadowlark.Foundation.Web` 0.8.0, which answers 503 when a person's roles cannot
  be found out, and `Meadowlark.Foundation.Web.SignIn` 0.2.0 and `Meadowlark.Foundation.Web.Testing` 0.6.0, which
  require it.
- **Changed** A new repository takes `Meadowlark.Foundation.Build` 0.6.1, whose code fix names the arguments `MF0006`
  reports.
- **Changed** A new repository takes `Meadowlark.Foundation.ServiceDefaults` 0.2.1, which lets a service leave a check
  out of `/health/ready`.
- **Changed** A new repository takes `Meadowlark.Foundation.AppHost` 0.2.0, which adds `PublishBehindContainerAppsIngress`
  for Azure Container Apps and `ProjectHost`, which builds a host in a test with the environment the app host gives it.

#### 0.6.3 (2026-12-08)

- **Changed** A new repository's `docs/agents/` copies are of the shared rules at documents commit `bffbe68`, which adds
  `typescript.md`: the rules every TypeScript project shares, which `angular 8`, `8a`, `9` and `12` move to as
  `typescript 2`, `3`, `4` and `6`. Its `AGENTS.md` asks for `typescript.md` to be read beside `angular.md`.

#### 0.6.2 (2026-12-08)

- **Changed** A new repository takes `Meadowlark.Foundation.Web` 0.7.1, which keeps Astro's hashed `_astro` files for a
  year, with `Web.SignIn` 0.1.1 and `Web.Testing` 0.5.3, which depend on it.

#### 0.6.1 (2026-12-08)

- **Changed** A new repository's `Web.Api.Host` takes `Meadowlark.Foundation.Web.SignIn` 0.1.0 for `AddOpenIdSignIn`,
  which `Meadowlark.Foundation.Web` 0.7.0 no longer holds.
- **Changed** A new repository takes `Meadowlark.Foundation.Web` 0.7.0 and `Web.Testing` 0.5.2, whose `UseWebDefaults`
  adds CORS and the output cache, which apply only to the endpoints that ask for them.

- **Changed** A new repository's `docs/agents/` copies are of the shared rules at documents commit `19d3c4b`: `csharp 9`
  asks for named arguments past three parameters instead of a limit, `csharp 11` and `12` say what a factory makes and
  which process fact a static may keep, `csharp 16` adds `IConsole`, and `csharp 19` lets a package read its own fixed
  section.

#### 0.6.0 (2026-12-08)

- **Changed** A new repository takes `Meadowlark.Foundation.Build` 0.6.0, whose `MF0010` also reports comments citing a
  `*-plan.md` file, `Meadowlark.Foundation.Platform` 0.2.0, with synchronous text reads, and
  `Meadowlark.Foundation.Architecture.Xunit` 0.3.1, whose registration check counts a typed client and a type a
  registered factory makes as registered.
- **Changed** A new repository takes `Meadowlark.Foundation.Web` 0.6.0 and `Web.Testing` 0.5.1, which refuse a request
  body that leaves out a constructor parameter, and its Build package reports a long positional record built with an
  argument by position, rather than its declaration.
- **Fixed** A new slice added its references to the first project file found in the repository's folder or any folder
  above it, such as one an IDE left in a parent folder, instead of to the API and migration hosts. It now runs
  `dotnet reference add` naming each host.

#### 0.5.0 (2026-12-07)

- **Changed** A new repository takes `Meadowlark.Foundation.ServiceDefaults` 0.2.0, which exports the Foundation
  packages' metrics.
- **Changed** A new slice reads the signed-in person with `RequiredPersonKey()` from
  `Meadowlark.Foundation.Hosting`, instead of its own copy of the rule.
- **Changed** A new repository takes `Meadowlark.Foundation.Persistence.Postgres` 0.5.0, whose
  `ContextsWithPendingModelChanges` says which context's migrations assembly a test cannot load, and
  `Meadowlark.Foundation.Web` and `Web.Testing` 0.5.0, with roles.

#### 0.4.0 (2026-12-07)

- **Added** A new repository's `MigrationJobTests` checks that every context the migration job migrates matches its
  migrations, with `ContextsWithPendingModelChanges` from `Meadowlark.Foundation.Persistence.Postgres` 0.4.0, so a
  change to how a context is registered fails `dotnet test` instead of the deploy. A repository made by an earlier
  version may add the test from the template.
- **Changed** A new repository takes `Meadowlark.Foundation.Web` and `Web.Testing` 0.4.0: its client pages are compressed again, and a key in the
  `ForwardedHeaders`, `Hsts` or `RateLimits` section that no setting reads stops its start.

#### 0.3.0 (2026-12-07)

- **Changed** A new repository's API signs people in with `builder.AddOpenIdSignIn()`, from
  `Meadowlark.Foundation.Web` 0.3.0, in place of `AddCookieSignIn()`, so its first `aspire run` signs someone in: in
  development with no provider, the client's sign-in page signs in the name it is given. Before, nothing signed anyone
  in, and every call the client made was answered 401. A deployment sets `SignIn:OpenId:Authority`, `ClientId` and,
  if the provider gave one, `ClientSecret`, and registers `https://<host>/signin-oidc` with the provider; the README
  says how. A repository made by an earlier version may make the same change in `src/Web.Api.Host/Program.cs`.
- **Changed** A new repository's API maps its endpoints, its session and the client's pages with
  `var api = app.MapApi("api")`, from `Meadowlark.Foundation.Web` 0.3.0, which says the prefix once. A repository made
  by an earlier version may replace `app.MapGroup("api")`, `app.MapSession("api/session")` and
  `app.MapClientPages("api")` in `src/Web.Api.Host/Program.cs` with it; they do the same.
- **Changed** A new slice's endpoint tests run its endpoints behind the service's own pipeline, with an `ApiSite` from
  `Meadowlark.Foundation.Web.Testing` 0.3.0, in place of a pipeline of their own with a hand-written sign-in. A
  repository made by an earlier version may do the same in each slice's `*EndpointsTests`.

- **Changed** A new repository's app host takes Postgres, the migration job, the application role and the API's health
  probes from `Meadowlark.Foundation.AppHost` 0.1.0, with `AddServiceDatabase`, `WithServiceDatabase` and
  `WithHealthProbes`, in place of its own code and `HealthProbeExtensions.cs`; the resources, names and settings are
  the same, so a fix to them now comes with a package update. A repository made by an earlier version may reference the
  package, replace the database, role, migration job and API lines of `src/AppHost/Program.cs` with
  `var database = builder.AddServiceDatabase("<name>", "../Persistence.Migrations.Host/Persistence.Migrations.Host.csproj")`
  and `.WithServiceDatabase(database).WithHealthProbes()` on the API, and delete `HealthProbeExtensions.cs`.
- **Changed** A new repository's API takes its pipeline with `app.UseWebDefaults()`, from `Meadowlark.Foundation.Web`
  0.3.0, in place of nine steps in a fixed order. A repository made by an earlier version may replace the steps from
  `app.UseTransportSecurity()` to `app.UseAuthorization()` in `src/Web.Api.Host/Program.cs` with it; they do the same.
- **Changed** A new repository adds its contexts to the migration job with `builder.AddPostgresMigration<TContext>()`,
  on the builder like its other registrations, in place of `builder.Services.AddPostgresMigration<TContext>()`.
- **Changed** A new repository's contexts no longer set `HistorySchema` and `SnakeCaseNames`:
  `Meadowlark.Foundation.Persistence.Postgres` 0.3.0 gives the same by default, so its database and migrations are
  unchanged.
- **Changed** A new repository's migration job stores the data protection keys, a year ahead, with
  `AddPostgresDataProtectionKeys`, and the API, whose role may now only read them, makes none. Whoever could write as
  the API could add a key they knew and forge sessions with it. The migration job needs the same `DataProtection`
  settings as the API.
- **Upgrading** In a repository made by an earlier version, pass
  `SharedDataProtection.FromConfiguration(builder, KeyProtection.Ways)` to `AddPostgresDataProtection` in
  `AddHostPersistence`, add `builder.AddPostgresDataProtectionKeys<HostContext>` with the same to `AddHostMigration`,
  give the migration job the API's `DataProtection` settings, and, with Azure Key Vault, let the job's identity wrap
  keys with the key.

- **Changed** A new repository references `Meadowlark.Foundation.Web` 0.3.0, which, outside development, refuses a
  request whose scheme an unlisted proxy forwarded.
- **Changed** A new repository references `Meadowlark.Foundation.Web` 0.3.0, which logs cross-site refusals at most once
  a minute.
- **Changed** A new repository references `Meadowlark.Foundation.Web` 0.3.0, which compresses only the client's files.
- **Changed** A new repository references `Meadowlark.Foundation.Persistence.Postgres` 0.3.0.
- **Fixed** `dotnet publish` of a new repository's API, and so `aspire publish` and `aspire deploy`, builds the client
  with `npm ci` and `npm run build` in `angular-app/` and puts its build in the published `wwwroot`. Before, nothing
  put it there, so a published API served no pages. `-p:BuildClient=false` takes a client CI has already built;
  `dotnet build` still runs no npm.
- **Added** A new repository's architecture tests fail when the migration job leaves out the context of a
  `*.Persistence` project, such as a slice whose `builder.AddXMigration(Database)` was never added. Before, every
  finish command passed, since a slice's tests migrate their own context, and the slice's schema was never made where
  the service runs. The migration host's calls are in `Program.AddMigrations`, in the same `Program.cs`, which the
  tests read without building a container; `Architecture.Tests` references `Persistence.Migrations.Host` for it.
- **Fixed** A new slice keeps a person's data under their `NameIdentifier` claim, else their `Name`, as the sessions
  and rate limits do. Before, it used `Name` alone, so two people with the same name shared their notes, and a person
  who changed their name lost them. The README says to put a key that never changes in `NameIdentifier`.
- **Upgrading** In a slice made by an earlier version, whose people sign in with a `NameIdentifier` claim, take each
  person's key from `NameIdentifier`, as a new slice's `AuthorOf` does, and move the rows kept under their name to it.
- **Fixed** Building a new repository no longer prints `fail:` stack traces, and never connects to a database. The
  build that writes the OpenAPI document runs the API's `Program.cs`, which started the host against a placeholder
  `Host=localhost`: data protection read its keys from it, and the job that removes lapsed sessions took its lock
  there, so a developer with a Postgres on port 5432 got a real connection. The packages now keep that build off the
  database, so `Program.cs` calls `AddHostPersistence` as it always does, with no placeholder connection string and no
  branch for the build, and `KeyProtection.For` reads the `DataProtection` settings only when data protection is
  registered with it, which that build does not do.
- **Upgrading** In a repository made by an earlier version, once it references `Meadowlark.Foundation.Persistence.Postgres`
  and `Meadowlark.Foundation.Hosting` 0.3.0, remove the `GetDocument.Insider` branch and its placeholder connection
  string from `src/Web.Api.Host/Program.cs`. To drop the `GetDocument.Insider` check from `KeyProtection.For` too, have
  it return an action that reads the settings when called, as a new repository's does; dropped alone, the build fails
  outside development for want of `DataProtection:Protection`.
- **Fixed** A new repository's README shows how to add a slice with placeholder names, `<Slices>` and `<Slice>`.
  Before, it named `Orders`, which told a repository whose first slice was `Orders` to add it again.
- **Fixed** A new repository's README and `scripts/update-api.sh` say that the script copies the OpenAPI document to
  `openapi/` and regenerates the client's types, for the developer to commit; it never committed them.
- **Added** A new repository's README says how to remove a slice: its calls and `using` lines in the hosts, the
  hosts' references, its projects, the client's page, and the schema and grants it leaves in the database.
- **Fixed** The steps `dotnet new meadowlark-slice` prints after it runs name the `using` lines the three calls need.
- **Changed** A new repository references `Meadowlark.Foundation.Architecture.Xunit` 0.3.0.

#### 0.2.3 (2026-12-07)

- **Changed** A new repository references `Meadowlark.Foundation.Web` 0.2.0.
- **Changed** A new repository references `Meadowlark.Foundation.Web.Testing` 0.2.0.
- **Changed** A new repository references `Meadowlark.Foundation.Persistence.Postgres` 0.2.0.
- **Changed** A new repository references `Meadowlark.Foundation.Persistence.Postgres.Testing` 0.2.0.
- **Changed** A slice's tests take their Postgres server from `PostgresServerFixture` in
  `Meadowlark.Foundation.Persistence.Postgres.Testing`, in a one-line `PostgresServer` subclass, instead of a wrapper of
  their own.
- **Fixed** A new repository's API keeps ASP.NET's data protection keys in Postgres, in `HostContext` of the new
  `src/Host.Persistence`, which the migration job migrates. Before, each process made its own keys, which a new
  container loses, so every deploy or restart signed everyone out, and two replicas refused each other's cookies.
- **Changed** Adding a slice takes three lines by hand instead of about nine steps. `dotnet new meadowlark-slice` adds
  the slice's projects to the solution and references them from the hosts. Each slice has one call for the API host,
  `builder.AddX(Database)`, beside `api.MapX()`, and one for the migration host, `builder.AddXMigration(Database)`,
  which replaces `builder.Services.AddXMigration()`. `AGENTS.md`'s dependency table names slices by the pattern `X`,
  and the architecture test finds each slice's contracts project by its services project, so neither lists slices.
  The API host gives the OpenAPI build a placeholder connection string instead of skipping persistence.
- **Changed** A new repository keeps each session in Postgres, in `HostContext`, with `AddPostgresSessions`, so
  signing out ends a session in every browser that holds a copy of its cookie, and every session of a person can be
  ended at once. One process at a time removes the lapsed ones, through `AddPostgresJobLock`.
- **Changed** Outside development, a new repository's API encrypts its data protection keys before it stores them, and
  refuses to start until `DataProtection:Protection` says how: `Certificate`, from a PFX file, or `AzureKeyVault`, with
  a key in Azure Key Vault. Another way is one entry in `src/Host.Persistence/KeyProtection.cs`.
- **Changed** A new repository reads its `DataProtection` settings, and refuses to start outside development with the
  keys unencrypted, through `SharedDataProtection.FromConfiguration` of `Meadowlark.Foundation.DataProtection`, so a
  package update fixes that rule in every repository. `src/Host.Persistence/KeyProtection.cs` holds only the
  `AzureKeyVault` way, and `DataProtection:ApplicationName`, if set, names the application the keys protect values
  under.

#### 0.2.2 (2026-12-06)

- **Changed** A new repository references `Meadowlark.Foundation.Build` 0.5.0 and
  `Meadowlark.Foundation.Architecture.Xunit` 0.2.1.
- **Changed** A new repository's copies of the shared rules in `docs/agents/` are those of `documents` c529556: a
  project's map and tables move to `docs/` when `AGENTS.md` passes its budget, a test's `!` needs no comment, and
  `MF0010` enforces `AGENTS 9` beside `MF0005`.

#### 0.2.1 (2026-12-06)

- **Changed** A new repository references `Meadowlark.Foundation.Build` 0.4.1.
- **Changed** A new repository's copies of the shared rules in `docs/agents/` are those of `documents` 44d79a7: work
  started by a message, retry or schedule is safe to run twice (`AGENTS 5a`), decision records go in
  `docs/decisions/`, templates use the built-in control flow with lazy routes (`angular 6a`), conditions are booleans
  (`angular 8a`), tests are exempt from the method limit and the file seam, and only packages have XML docs.

#### 0.2.0

The changes up to this version are in the repository's commit history.

### Meadowlark.Foundation.Web.SignIn

#### 0.5.0 (2026-12-10)

- **Changed** A provider's ID token without the name claim gives a person with no name, rather than one named by its
  `preferred_username`, which providers such as Microsoft Entra External ID fill with the person's email, so the email
  no longer reaches the session cookie, `GET /api/session` or the client's page.
- **Added** `OpenIdSignInSettings.FallbackNameClaim` (`SignIn:OpenId:FallbackNameClaim`), the claim to take as the name
  when the ID token lacks the name claim; unset by default.
- **Fixed** References `Microsoft.Bcl.Cryptography` 11.0.1, so an app no longer gets the 10.0.2 that
  `Microsoft.IdentityModel.Tokens` asks for, which has a high-severity advisory (GHSA-jhxf-6qff-p2jg) and made its
  restore warn NU1903.
- **Upgrading** To keep showing `preferred_username` for a person whose token has no name, set
  `SignIn:OpenId:FallbackNameClaim` to `preferred_username`, or `openId with { FallbackNameClaim = "preferred_username" }`.

#### 0.4.0 (2026-12-09)

- **Changed** Requires `Meadowlark.Foundation.Web` 0.10.0, which signs a person out everywhere when they sign out,
  refuses to start outside Development when `AllowedHosts` is `*` or not set, limits a request body to a megabyte, and
  answers a path under `/health` 404 rather than with a client page.
- **Upgrading** Follow the Upgrading entries of `Meadowlark.Foundation.Web` 0.10.0, which this version brings with it.

#### 0.3.0 (2026-12-08)

- **Changed** Requires `Meadowlark.Foundation.Web` 0.9.0, which marks the API's answers `Cache-Control: private,
  no-store` unless an endpoint says otherwise.
- **Upgrading** Follow the Upgrading entries of `Meadowlark.Foundation.Web` 0.9.0, which this version brings with it.

#### 0.2.0 (2026-12-08)

- **Fixed** The development sign-in asks for the person's roles before it signs them in, so an `IPersonRoles` that
  throws `PersonRolesUnavailableException` answers 503 and sets no session, rather than a 500 after the cookie was set.

- **Changed** Requires `Meadowlark.Foundation.Web` 0.8.0, which answers 503 when a person's roles cannot be found out,
  asks for them only for an endpoint that needs someone signed in, and references `Microsoft.AspNetCore.OpenApi`.
- **Upgrading** Follow the Upgrading entries of `Meadowlark.Foundation.Web` 0.8.0, which this version brings with it.

#### 0.1.1 (2026-12-08)

- **Changed** Depends on `Meadowlark.Foundation.Web` 0.7.1, which keeps Astro's hashed `_astro` files for a year.

#### 0.1.0 (2026-12-08)

- **Added** `AddOpenIdSignIn` and `OpenIdSignInSettings`, moved from `Meadowlark.Foundation.Web` 0.6.0 and otherwise
  unchanged: sign-in through an OpenID Connect provider into the session cookie, and by name in development with no
  provider. They are in `Meadowlark.Foundation.Web.SignIn.DependencyInjection` and `Meadowlark.Foundation.Web.SignIn`.

### Meadowlark.Foundation.Web.Testing

#### 0.8.0 (2026-12-09)

- **Added** `LoopbackSite`, and so `ApiSite`, sets `AllowedHosts` to `127.0.0.1;localhost`, the names their clients
  reach them by, unless their `Settings` set it, as `Meadowlark.Foundation.Web` 0.10.0 refuses to start outside
  Development without it.
- **Changed** Requires `Meadowlark.Foundation.Web` 0.10.0, whose client pages answer a path under `/health` 404.
- **Upgrading** A test that sends a request naming another host, in its `Host` header, adds that name to
  `AllowedHosts` in its `Settings`, or is answered 400. Follow the Upgrading entries of `Meadowlark.Foundation.Web`
  0.10.0 too.

#### 0.7.0 (2026-12-08)

- **Added** `LoopbackCookies`, a handler that keeps the cookies a site sets, Secure ones included, over a test's plain
  HTTP to a loopback address, as a browser does on `localhost`, and follows no redirects; it keeps and sends cookies
  only for a loopback address, and forgets one whose `Expires` is past; `ClientKeepingCookies()`, on
  `LoopbackSite` and `ApiSite`, gives a client with one, which the site disposes.
- **Added** `KeptOpenApiDocument.AssertServedAsync(client, keptPath, cancellationToken)` checks that the OpenAPI document
  an API serves is the one kept in the repository, and when it is not, writes it there and throws
  `OpenApiDocumentChangedException`, so the change fails once and shows in review; `AssertMadeAsync(services, ...)`
  does the same with the document made from an app that is built but not started. **Replaces** a test that fetches
  `/openapi/v1.json` and compares or rewrites the kept file itself.
- **Changed** An `ApiSite` takes `ApiSiteOptions.Prefix` as the API's prefix in `UseWebDefaults`, as a service does, so
  its answers carry `SecurityHeaders.ApiPolicy` and `Cache-Control: private, no-store`.
- **Changed** Requires `Meadowlark.Foundation.Web` 0.9.0.
- **Upgrading** A test that expected an `ApiSite`'s answers to carry `SecurityHeaders.SameOriginPolicy` expects
  `SecurityHeaders.ApiPolicy`. Follow the Upgrading entries of `Meadowlark.Foundation.Web` 0.9.0, which this version
  brings with it.

#### 0.6.0 (2026-12-08)

- **Changed** Requires `Meadowlark.Foundation.Web` 0.8.0, which answers 503 when a person's roles cannot be found out,
  asks for them only for an endpoint that needs someone signed in, and references `Microsoft.AspNetCore.OpenApi`.
- **Upgrading** Follow the Upgrading entries of `Meadowlark.Foundation.Web` 0.8.0, which this version brings with it.

#### 0.5.3 (2026-12-08)

- **Changed** Depends on `Meadowlark.Foundation.Web` 0.7.1, which keeps Astro's hashed `_astro` files for a year.

#### 0.5.2 (2026-12-08)

- **Changed** Depends on `Meadowlark.Foundation.Web` 0.7.0, which serves static sites and keeps and shares answers when
  asked.

#### 0.5.1 (2026-12-08)

- **Changed** Depends on `Meadowlark.Foundation.Web` 0.6.0, which refuses a request body that leaves out a constructor
  parameter.

#### 0.5.0 (2026-12-07)

- **Changed** An `ApiSite` refuses a request that breaks its type's data annotations, as `MapApi` does.
- **Added** `ApiSite.ClientSignedInAs(key, name, roles)` gives the test person `Role` claims, for an endpoint that
  requires a role. Code compiled against 0.4 is rebuilt, as the method gained a parameter.
- **Changed** Depends on `Meadowlark.Foundation.Hosting` 0.4.0, through `Meadowlark.Foundation.Web`.
- **Changed** Depends on `Meadowlark.Foundation.Web` 0.5.0.

#### 0.4.0 (2026-12-07)

- **Changed** Depends on `Meadowlark.Foundation.Web` 0.4.0, so an `ApiSite` compresses the client's pages as the
  service does.

#### 0.3.0 (2026-12-07)

- **Added** `ApiSite`, a loopback site that runs a service's endpoints behind `UseWebDefaults`, as the service does,
  with a test sign-in in place of the session cookie: `site.ClientSignedInAs(key, name)` sends requests as that person,
  and `site.Client` as no one. A slice's endpoint tests no longer build a pipeline of their own, which lacked the
  cross-site guard, the security headers and the rate limits.
- **Changed** The package depends on `Meadowlark.Foundation.Web` 0.3.0, whose defaults an `ApiSite` runs.

#### 0.2.0 (2026-12-07)

- **Changed** A site checks every registration when it is built, and refuses a scoped service resolved from the root,
  in every environment, not only in `Development`. A service that cannot be built now fails the site's constructor
  with an `AggregateException` naming it, on every machine.
- **Upgrading** Fix each registration the check reports, such as a service whose dependency the test never
  registered. Drop your own `UseDefaultServiceProvider` call that turns on `ValidateOnBuild` and `ValidateScopes` in
  `Register`, if you had one; a call there still replaces the site's options, for a test that must turn them off.

#### 0.1.0

The changes up to this version are in the repository's commit history.

### Meadowlark.Foundation.Web

#### 0.10.0 (2026-12-09)

- **Added** Signing out ends every session of the person signed in before it, in any browser and on every instance
  that shares the app's `IDistributedCache`, not only the browser's own: the time is recorded for `SignIn:MaxAge` and
  a session signed in before it is refused from its next request. `IPersonSignOuts.SignOutEverywhereAsync(person)`,
  which `AddCookieSignIn` registers, does the same for someone else, such as a person an administrator bars. With no
  cache registered, `AddCookieSignIn` keeps the record in the process, and logs a warning as the app starts outside
  Development. With the cache out of reach, a session stands by its age alone and signing out still clears the
  browser's cookie, each logged; a call to the cache is given up after a second, and after a read fails the cache is
  not read for ten seconds. `SignOutEverywhereAsync` throws the cache's exception, or a `TimeoutException`.
- **Changed** `AddWebDefaults` stops Kestrel sending a `Server` header, and limits a request body to
  `Kestrel:Limits:MaxRequestBodySize`, or `WebDefaults.MaxRequestBodyBytes`, a megabyte unless set, where Kestrel
  allowed about 28 MB; a larger body is answered 413, and a limit below 1 byte stops the start. The limit wins over a
  `ConfigureKestrel` registered before `AddWebDefaults`.
- **Changed** Outside Development, `AddWebDefaults` refuses to start, with an `OptionsValidationException` naming
  `AllowedHosts`, when that setting is `*`, `0.0.0.0`, `[::]` or not set, so a deployed service answers 400 to a request for a host that is
  not its own. The build that writes the OpenAPI document is not checked.
- **Upgrading** Set `AllowedHosts` in each deployed environment to the host names the service is reached by, separated
  by `;`, such as `"AllowedHosts": "app.example.com"`, and remove `"AllowedHosts": "*"` from `appsettings.json`, or move
  it to `appsettings.Development.json`. A test that starts the app outside Development sets it too; `ApiSite` and
  `LoopbackSite` in `Meadowlark.Foundation.Web.Testing` 0.8.0 set it to their loopback names, so a test that sends
  another `Host` adds that name.
- **Upgrading** An endpoint that reads a body larger than a megabyte, such as an upload, takes
  `[RequestSizeLimit(bytes)]`, or `.WithMetadata(new RequestSizeLimitAttribute(bytes))`, or the service sets
  `Kestrel:Limits:MaxRequestBodySize`. A service that set `Limits.MaxRequestBodySize` in its own `ConfigureKestrel`
  moves it to that key or to `WebDefaults.MaxRequestBodyBytes`.
- **Upgrading** A service run as more than one instance registers an `IDistributedCache` they share, such as Redis's
  with `AddStackExchangeRedisCache`, so a sign-out reaches every instance. A service that kept its own record of
  sign-outs, refusing a session signed in before one in `OnValidatePrincipal` and recording one in `OnSigningOut`,
  removes it, and calls `IPersonSignOuts` where it signed a person out itself; the package's record starts empty, so a
  session signed in before a sign-out the service recorded stands until `SignIn:MaxAge`.
- **Changed** `MapClientPages`, and so `MapApi`, answers a path under `/health` 404 rather than with a page, as it
  does a path under the API's prefix: the service defaults answer their probes there on a port of their own, so a
  probe pointed at the service's port now fails rather than passing on the client's page.
- **Upgrading** A client with a page of its own under `/health` moves it to another path.

#### 0.9.0 (2026-12-08)

- **Added** `ServiceUnavailableException`, thrown where what an answer needs cannot be had for now, such as when a
  worker does not answer: the request is answered 503 as a problem with the code `serviceUnavailable`, or the
  exception's `Code`, with `Retry-After` and `retryAfterSeconds` when its `RetryAfter` is set, and a warning is logged.
  `WebDefaults.ServiceUnavailableExceptions` lists other exception types answered the same way, such as
  `typeof(TimeoutException)` for a message bus whose requests throw it. `PersonRolesUnavailableException` is answered by
  the same handler, as before.
- **Added** `[SessionSignIn("api/session", Documented = true)]` keeps a sign-in controller's actions in the API
  explorer and the OpenAPI document, for a client that calls the sign-in through the document's types.
- **Added** `options.FitForGeneratedClients(title)`, on `AddOpenApi`'s options, fits the document for a client whose
  types are generated from it: a number is a number, not a number or a string, each property whose C# type cannot be
  null is required unless the JSON options may leave it out when writing, the title is the one given, and no servers
  are listed.
- **Changed** An answer under `WebPipeline.ApiPrefix`, or the `apiPrefix` of `UseSecurityHeaders`, that says nothing of
  caching gets `Cache-Control: private, no-store`, so neither the browser nor a proxy keeps a person's data. An endpoint
  that `CacheAnswers` keeps its `public, max-age` for a 200 to someone not signed in, and one that sets
  `Cache-Control` itself keeps what it set.
- **Fixed** `CacheAnswers` on a controller's actions, such as `app.MapControllers().CacheAnswers(duration)`, no longer
  marks an answer that is not a 200, such as `NotFound()`, as one the browser may keep: a controller's result is read
  for its status as a minimal endpoint's is.
- **Fixed** `CacheAnswers` tells the browser it may keep a minimal endpoint's file, such as `TypedResults.File(...)`, as
  the server already kept it; a result that says no status counts as a 200, and an answer that starts with another
  status, such as a redirect, has the header taken back.
- **Fixed** `CacheAnswers` no longer writes its `Cache-Control` over one the endpoint set itself.
- **Changed** A `PersonRolesUnavailableException` is now logged as a warning, with the request's method and path, as a
  `ServiceUnavailableException` is; ASP.NET logged nothing for it once answered.
- **Upgrading** An API answer that should be kept by the browser or a proxy, and is not from an endpoint that
  `CacheAnswers`, sets `Cache-Control` itself; one that marked its answers `private, no-store` itself, such as with an
  attribute of its own, may stop. A test that expected no `Cache-Control` on an API answer expects
  `private, no-store`.
- **Changed** Depends on `Meadowlark.Foundation.Hosting` 0.4.1, which adds `AddLocalSettings`.

#### 0.8.0 (2026-12-08)

- **Added** `PersonRolesUnavailableException`, which an `IPersonRoles` throws when it cannot find out a person's roles
  for now, such as when the worker that owns them does not answer. Every request to an endpoint that needs someone
  signed in, the session's GET included, is then answered 503 as a problem with the code `rolesUnavailable`, and
  `Retry-After` when the exception's `RetryAfter` is set, before authorization decides, so no check runs without the
  roles.
- **Added** `WebPipeline.CompressApi`, with `ApiPrefix`, compresses the API's JSON and problem answers with Brotli or
  gzip at the fastest level, outside the output cache, for an API none of whose answers holds a secret beside what a
  request put in it; `UseApiCompression(apiPrefix)` is the step, for a pipeline of the service's own, which stops the
  start when it comes after `UseRouting`. An endpoint opts out with `IHttpsCompressionFeature`.
- **Added** `options.AddTooManyRequestsDocumentation()`, on `AddOpenApi`'s options, says on each operation that
  declares a 429 that it carries `Retry-After`, and a problem when the operation did not say what it carries, under
  the schema id the document's `CreateSchemaReferenceId` gives.
- **Added** `[SessionSignIn("api/session")]` puts an MVC controller that signs people in under the session, as an
  `ISessionSignIn` does minimal endpoints: each action answers under the session's path, to anyone, limited by
  `RateLimits.SignIn`, unless it carries `[Authorize]`, its own or its controller's, or an absolute route; the actions
  are left out of the OpenAPI document.
- **Changed** Depends on `Microsoft.AspNetCore.OpenApi` 11.0.0, which every service with an OpenAPI document references
  already.
- **Changed** `AddPersonRoles` asks `IPersonRoles` only for a request routed to an endpoint that does not allow
  anonymous requests, so a client page, a sign-in or a 404 never waits on it.
- **Upgrading** An endpoint that allows anonymous requests no longer sees the roles `AddPersonRoles` gives: a signed-in
  person's `User.IsInRole` is false there for those roles. Give such an endpoint a policy, or read the roles some
  other way.
- **Upgrading** The roles `AddPersonRoles` gives are read in authentication only once routing has chosen an endpoint.
  A pipeline of its own that calls `UseAuthentication` before `UseRouting` moves it after, and middleware or an
  `app.Map` or `UseWhen` branch that reads `User.IsInRole` outside an endpoint reads the roles some other way.
- **Upgrading** A service that gave a person a role of its own to mean that their roles are unknown, and answered it
  with an `IAuthorizationMiddlewareResultHandler` of its own, throws `PersonRolesUnavailableException` from its
  `IPersonRoles` instead and removes the role and the handler.
- **Upgrading** A consumer now takes `Microsoft.AspNetCore.OpenApi` 11.0.0, and through it `Microsoft.OpenApi` 3.11 or
  later: one that pins an older version of either raises it.

#### 0.7.1 (2026-12-08)

- **Fixed** A file Astro names by its content in its `_astro` folder, such as `_astro/index.DiD7r5gU.js`, is kept for a
  year, as `main-RWNBKTSF.js` is, so a static site need not rename Astro's output. A dot before the hash counts only
  there, since elsewhere a name such as `vendor.licenses.js` can be an ordinary one.

#### 0.7.0 (2026-12-08)

- **Added** `MapClientPages(apiPrefix, layout)` serves a static site's build: `ClientPageLayout.FilePerPage` answers
  `/guides/setup` with `guides/setup.html`, as Astro's `build.format: 'file'` writes it, and
  `ClientPageLayout.FolderPerPage` with `guides/setup/index.html`; any other path is answered 404 with the site's
  `404.html`.
- **Added** `SecurityHeaders.StaticSitePolicy`, for a site whose pages carry their own script policy in a `<meta>`, and
  `SecurityHeaders.ApiPolicy`; `WebPipeline.ApiPrefix` and `ApiContentSecurityPolicy`, and
  `UseSecurityHeaders(policy, apiPrefix, apiPolicy)`, give the API's answers a policy of their own.
- **Added** `.CacheAnswers(duration)` keeps an endpoint's successful answers on the server and tells the browser it
  may keep them as long, within `OutputCache:SizeLimitMegabytes`; `.AllowCrossOrigin()` lets the sites in
  `Cors:AllowedOrigins` read an endpoint's answers with GET and HEAD, each with a kept answer of its own.
- **Changed** `UseWebDefaults` adds `UseCors` after `UseRouting` and `UseOutputCache` last, and `AddWebDefaults`
  registers CORS and the output cache, and stops the start for a key in the `Cors` or `OutputCache` section it does
  not read.
- **Removed** `AddOpenIdSignIn` and `OpenIdSignInSettings`, and the dependency on
  `Microsoft.AspNetCore.Authentication.OpenIdConnect`, are in the new `Meadowlark.Foundation.Web.SignIn` package.
- **Added** `ISessionSignIn`, a way of signing people in that maps its own endpoints under the session, which
  `MapSession` asks each one registered to do.
- **Upgrading** A service that calls `AddOpenIdSignIn` adds `Meadowlark.Foundation.Web.SignIn` and
  `using Meadowlark.Foundation.Web.SignIn.DependencyInjection;`, and `using Meadowlark.Foundation.Web.SignIn;` where it
  names `OpenIdSignInSettings`. The log category of a failed sign-in is now
  `Meadowlark.Foundation.Web.SignIn.OpenIdSignIn`.
- **Upgrading** Remove a `UseCors` or `UseOutputCache` that follows `UseWebDefaults`, and move a setting of the
  service's own out of a `Cors` or `OutputCache` section, or replace it with `Cors:AllowedOrigins`,
  `OutputCache:SizeLimitMegabytes`, `.AllowCrossOrigin()` and `.CacheAnswers(duration)`.

#### 0.6.0 (2026-12-08)

- **Changed** `AddWebDefaults` sets `RespectRequiredConstructorParameters` on the JSON options that minimal APIs read
  request bodies with, so a body that leaves out a constructor parameter, such as a field of a positional record, is
  answered 400, where before it was filled with the type's default.
- **Upgrading** Give a default value in the constructor to each parameter of a request record that a client may leave
  out, such as `int Page = 1`, or make it an `init` property.

#### 0.5.0 (2026-12-07)

- **Added** `MapJobBoard(pattern, roles)` maps a GET that answers what each scheduled job of the process did last,
  from `IJobBoard`, to a person with one of the roles only, with the last pass's time in milliseconds.
- **Added** Metrics on the `Meadowlark.Foundation.Web` meter: `meadowlark.web.refusals`, each request refused as
  cross-site or from an unlisted proxy, tagged by `reason`.
- **Added** Every endpoint on `MapApi`'s group refuses a request whose arguments break their types' data annotations
  or `IValidatableObject` checks, before it runs, as `Problems.Invalid` does, with a code for each rule, such as
  `required` or `tooLong`, under each field's JSON path; `.ValidateRequests()` does the same for another group.
- **Upgrading** An endpoint under `MapApi` whose request type already carries data annotations now answers 400 for a
  request that breaks them, instead of running; remove an annotation the endpoint means to accept.
- **Added** Roles. `builder.AddPersonRoles<TRoles>()` gives each request's person the roles the service's own
  `IPersonRoles` says they have; `SignIn:OpenId:RoleClaim` keeps a provider's roles in the session; and
  `.RequireRole("admin")` on an endpoint or group answers anyone else signed in 403. The session endpoint answers the
  roles as `{ "name": ..., "roles": [...] }`, and the development sign-in by name answers them too.
- **Changed** Depends on `Meadowlark.Foundation.Hosting` 0.4.0, and counts a signed-in person's requests under
  `PersonKey()`, the same rule as before.
- **Added** `WebDefaults.OwnRateLimitSettings`, the type a service binds its own settings in the `RateLimits` section
  to. With `OwnRateLimits` set, a key in that section that is neither its property nor the package's setting stops the
  start, naming it, as without `OwnRateLimits`; left null, the section is not checked, as in 0.4.0.

#### 0.4.0 (2026-12-07)

- **Added** `WebDefaults.OwnRateLimits`, a service's own rate limits, applied after the package's, so what it sets,
  such as its own `GlobalLimiter` or `OnRejected`, wins. `RateLimits.SignIn`, `RateLimits.Costly` and the limit on the
  client's files stay. Before, a service replaced the package's limiter only by calling `AddRateLimiter` after
  `AddWebDefaults`, which worked because of the order of the calls.
- **Changed** `AddWebDefaults` stops the start when the `ForwardedHeaders`, `Hsts` or `RateLimits` section holds a key
  that is none of the package's settings, naming it. Binding ignored it, so a misspelled limit changed nothing. The
  `RateLimits` section may hold any key when `OwnRateLimits` is set.
- **Upgrading** A service whose `ForwardedHeaders`, `Hsts` or `RateLimits` section holds other keys corrects or
  removes them; the error names each. One that keeps its own rate limits in the `RateLimits` section and applies them
  with `AddRateLimiter` after `AddWebDefaults` moves that call into
  `AddWebDefaults(web => web with { OwnRateLimits = options => ... })`.

- **Fixed** The page `MapClientPages` answers with, for a reload or a bookmark of one of the client's paths, is
  compressed again when the browser accepts it. 0.3.0 compressed only what `UseClientFiles` served, so the page went
  out whole. It is a file from `wwwroot` and holds nothing from the request; the API's answers stay uncompressed.

#### 0.3.0 (2026-12-07)

- **Added** `builder.AddOpenIdSignIn()`, which signs people in through the OpenID Connect provider the `SignIn:OpenId`
  section names (`Authority`, `ClientId`, `ClientSecret`), by the authorization code flow with PKCE, into the session
  `AddCookieSignIn` keeps, with the provider's `sub` as the person's key. `MapApi` and `MapSession` map
  `<session>/sign-in?returnUrl=/a/place`, which sends the browser to the provider and back to that place on this site,
  and refuses a place on another site. In development with no provider, `<session>/development` signs in the name it
  is given instead, only to a request from this machine, with a warning in the log; outside development with none,
  the app refuses to start. A new service
  had no way to sign anyone in, so every call its client made was answered 401. `AddOpenIdSignIn(configure,
  configureOpenId)` changes the settings in code and adds scopes and events; a change to the flow's essentials stops
  the start. The package now depends on `Microsoft.AspNetCore.Authentication.OpenIdConnect` and
  `Meadowlark.Foundation.Hosting`.
- **Added** `app.MapApi("api")`, which maps the group the API's endpoints go on and returns it, the session under it
  at `api/session`, and the client's pages for every path outside it. A service wrote its prefix three times, for
  `MapGroup`, `MapSession` and `MapClientPages`, and a page answered an API route if one of them differed.
  `MapSession` and `MapClientPages` stay public for a service that needs them apart.
- **Changed** The app refuses to start, naming each change, when a service changed the session cookie's name, path,
  domain, `SecurePolicy`, `HttpOnly` or `SameSite`, with `AddCookieSignIn(configure)` or `Configure` on the cookie's
  options. Before, the change went through, and the cookie lost what its `__Host-` name promises, or was dropped by the
  browser and ended every session.
- **Upgrading** A service that changed any of those cookie options drops the change; set only the cookie's events in
  `AddCookieSignIn(configure)`.
- **Added** `app.UseWebDefaults()`, which takes every step of the pipeline in the order they need, with authentication
  and authorization only when they are registered, and `WebPipeline`, for a service's own content security policy or
  an API that serves no client files. A service had to call nine steps itself, in an order only the README gave. The
  steps stay public for a service that needs its own order.
- **Added** `AddWebDefaults(configure)` and `AddCookieSignIn(configure)`, which let the composition root change in code
  the settings read from the `ForwardedHeaders`, `Hsts`, `RateLimits` and `SignIn` sections, as the records
  `WebDefaults`, `ForwardedHeadersSettings`, `HstsSettings`, `RateLimitSettings` and `SignInSettings`. A value set in
  code wins over configuration, and the result is checked as configuration alone is. Before, they were read once from
  configuration, and nothing else could change them. `AddCookieSignIn(configure, configureCookie)` sets the settings and
  the session cookie's options together.
- **Changed** Outside development, a request whose `X-Forwarded-Proto` came from a proxy not listed in
  `ForwardedHeaders:KnownProxies` or `KnownNetworks` is answered 400 with a problem, and the proxy's address is logged
  once as an error. It was answered as if it came from the proxy over plain HTTP, with only a warning.
- **Upgrading** A service behind a proxy lists it in `ForwardedHeaders:KnownProxies` or `KnownNetworks`, or, where
  only the platform's ingress can reach it, sets `ForwardedHeaders:TrustAnyProxy=true` with
  `ASPNETCORE_FORWARDEDHEADERS_ENABLED`, before taking this version. A warning naming the proxy in its log says it needs
  to.
- **Changed** The cross-site guard logs a refusal at most once a minute, with a count of those not logged since, and
  cuts the path past 200 characters and `Sec-Fetch-Site` past 32. It logged every refusal in full, so a page that sent
  many could fill the log.
- **Changed** `UseClientFiles` compresses only the client's files in `wwwroot`. It compressed every answer after it of a
  compressed type, so an endpoint's `text/html` answer that held a secret beside what the request put in it could give
  the secret away (BREACH). The pages, such as `index.html`, are no longer compressed either.

#### 0.2.0 (2026-12-07)

- **Added** `RateLimits.Costly`, a policy for endpoints that cost much more than a read: `RateLimits:CostlyPermitsPerMinute`
  requests a minute from each person or address, 30 unless set.
- **Added** A cap on how many of one person's, or address's, requests are under way at once: `RateLimits:RequestsAtOnce`
  (8 unless set), with `RateLimits:RequestsWaiting` more waiting for a place (32 unless set).
- **Added** A limit on the client's files, counted by address: `RateLimits:FilePermitsPerMinute` a minute, 300 unless
  set. They were not counted before.
- **Added** A 429 is a problem whose `retryAfterSeconds` (`Problems.RetryAfterSecondsMember`) says how many seconds to
  wait, as `Retry-After` does.
- **Upgrading** A service that answered more than 8 requests at once from one person, or 300 of the client's files a
  minute from one address, raises `RateLimits:RequestsAtOnce` or `RateLimits:FilePermitsPerMinute`. One that replaced
  the package's limits for these can drop its own and use the settings and `RateLimits.Costly`.
- **Fixed** An error answered by an `IExceptionHandler` of the service's own with only a status, such as a 503, is
  given a problem body, as the README says, instead of going out empty. `UseProblemAnswers` now runs the status code
  pages outside the exception handler.
- **Upgrading** A service that ran `UseStatusCodePages` outside `UseProblemAnswers` itself, to get those bodies, can
  drop it.

- **Added** The app refuses to start, naming the step and where it goes, when `UseClientFiles` has no explicit
  `UseRouting` after it, or `UseRateLimits` is not after `UseRouting` and `UseAuthentication` and before
  `UseAuthorization`. Out of order, the client's files were answered with `index.html`, endpoint limits were skipped, or
  people were counted by address. A step without `AddWebDefaults`, or `MapSession` without `AddCookieSignIn`, now says
  which call is missing, instead of naming an internal type.
- **Upgrading** A pipeline with these steps out of order now fails to start: put them in the README's order. With
  sign-in, call `UseAuthentication` yourself before `UseRateLimits`, rather than leaving it to the `WebApplication`.
- **Added** `AddCookieSignIn(configure)`, to set the session cookie's options, such as an `OnValidatePrincipal` that
  checks a person may still sign in.
- **Fixed** Cookie events a service sets run with the package's, whether it sets them before or after
  `AddCookieSignIn`. Before, one set first was dropped, and one set after replaced the package's, so a session outlived
  its age limit. `EventsType`, whose events would skip that limit, is refused.

#### 0.1.0

The changes up to this version are in the repository's commit history.

### @meadowlark-software/angular-config

#### 0.3.0 (2026-12-08)

- **Changed** Takes its settings from `@meadowlark-software/typescript-config` 0.2.0, so an inline type specifier,
  `import { a, type B }` or `export { a, type B }`, is an error: a type-only import or export is a statement of its
  own.
- **Added** `restrictedProperties` and `restrictedSyntax` options, which add properties and AST selectors to ban to the
  shared ones.
- **Upgrading** Split each inline type specifier into a statement of its own, `import { a } from 'x'` and
  `import type { B } from 'x'`; `eslint --fix` does not do it.

#### 0.2.2 (2026-12-08)

- **Changed** Takes its framework-free settings from `@meadowlark-software/typescript-config` 0.1.0, which it depends
  on, and adds Angular's own; a `*.test.ts` file is now linted as a spec is. Nothing else a client sees changes.

#### 0.2.1 (2026-12-06)

- **Changed** `max-lines` no longer applies to `*.spec.ts` files, so a spec may run as long as its cases.
- **Upgrading** Delete each `eslint-disable max-lines` comment from a spec: it no longer disables anything, and ESLint
  reports an unused disable comment.

#### 0.2.0 (2026-12-06)

- **Changed** `@typescript-eslint/strict-boolean-expressions` rejects strings and numbers as conditions, since `''` and
  `0` would pass for missing.
- **Changed** Prettier wraps at 160 columns instead of 120.
- **Upgrading** Compare strings and numbers explicitly in conditions, such as `name !== ''` or `count > 0`, and run
  Prettier to rewrap.

#### 0.1.0

The changes up to this version are in the repository's commit history.

### @meadowlark-software/angular

#### 0.4.0 (2026-12-09)

- **Added** For an app's own sign-in, an `ISessionSignIn` or `[SessionSignIn]` controller under the API's session that
  sends the browser to another site and back, such as an OAuth provider's: `session.leaveToSignIn(start, next)` asks
  the app's sign-in, through `start`, a `SignInCall`, where to send the browser, keeps `next` for the tab, and goes
  there, once however often it is asked until the page is shown again; `session.takePlaceAfterSignIn()` gives that
  place back once the browser has returned; and `session.finishSignIn(finish)` runs the app's call that finishes it,
  gives back its answer, and then asks the API for the name and roles, even when the call fails. `session.signingIn`
  is true meanwhile, and the guards wait for it. The place a sign-in finished on, whose code is used, is never kept.
- **Added** `session.known()`, the state once known: it waits for a sign-in that is finishing, asks the API if no one
  has yet, and asks again when a sign-in that began meanwhile dropped the answer. The guards use it.
- **Changed** `provideSession` asks the API who is signed in as the app starts in the browser, so a header can show
  the person before any guard asks; a failure leaves the state unknown, for the next guard to ask again.
  `provideSession({ ..., loadOnStart: false })` turns it off.
- **Changed** `session.refresh()` shares one request among calls made together, and drops an answer to a request made
  before a sign-in or sign-out here, which would otherwise undo it.
- **Changed** `sessionInterceptor` leaves a 401 from a sign-in under the session endpoint, such as `/api/session/callback`,
  to whoever asked, as it did the session endpoint's own. `session.isSessionRequest(url)` resolves both addresses
  against the page's base, so `api/session/callback` and an absolute address on this site count too.
- **Upgrading** A test that provides the session now sees a request to the session endpoint as the app starts in the
  browser: answer it, or pass `loadOnStart: false` to `provideSession`. Code that keeps `provideSession`'s answer as a
  `Provider[]` types it `(Provider | EnvironmentProviders)[]`, since it now holds an environment initializer.
- **Upgrading** `session.refresh()` can resolve to the `unknown` state, when a sign-in or sign-out here began while it
  asked and its answer was dropped: code that took its answer as signed in or out treats `unknown` as not yet known,
  or awaits `session.known()` instead.
- **Upgrading** A 401 from an address under the session endpoint, such as an app's own sign-in callback, no longer
  sends the person to sign in: the page that called it words the failure, as it does any other.

#### 0.3.1 (2026-12-08)

- **Changed** `@meadowlark-software/angular/testing` exports its types in `export type` statements of their own;
  the types and values it exports are the same.

#### 0.3.0 (2026-12-07)

- **Added** `JobOnBoard`, the type of one job as the API's `MapJobBoard` answers it.
- **Added** Roles. `Session`'s signed-in state holds the roles the API's session endpoint answers, `session.hasRole(role)`
  says whether the person has one, and `canActivate: [roleGuard('admin')]` opens a route only to a person with one of its
  roles, sending anyone else signed in to `noAccessPath` in `provideSession`, or home. `Session.signedIn(name, roles)`
  takes the roles too.
- **Upgrading** The `signedIn` state of `SessionState` has `roles`; code that builds one, such as a test's expected
  state, adds `roles: []`.

#### 0.2.0 (2026-12-07)

- **Added** `Session.signInThroughProvider(next)`, which sends the browser to the API's sign-in through its OpenID
  Connect provider (`AddOpenIdSignIn` in `Meadowlark.Foundation.Web`), to come back signed in to `next` or home; and
  `Session.signsInByName()` and `Session.signInByName(name)`, for the sign-in by name the API offers in development
  with no provider. A client had no way to sign anyone in.

#### 0.1.1 (2026-12-06)

- **Changed** Formatted with the stricter `@meadowlark-software/angular-config` 0.2.0; no behavior changed.

#### 0.1.0

The changes up to this version are in the repository's commit history.

### @meadowlark-software/schematics

#### 0.5.0 (2026-12-09)

- **Changed** A new client takes `@meadowlark-software/angular` 0.4.0, so it asks the API who is signed in as it
  starts. Its sign-in page's test turns that off, as it asks only whether the API signs in by name.
- **Added** A new client has a `.dockerignore` that leaves out `node_modules/`, `dist/`, `.angular/`, `coverage/` and
  `src/paraglide/`, so the image the app host's `WithClient` builds it in installs its own packages, for its own
  system, and is not given this machine's.

#### 0.4.2 (2026-12-08)

- **Changed** A new client takes `@meadowlark-software/angular-config` 0.3.0, built on
  `@meadowlark-software/typescript-config` 0.2.0, and `@meadowlark-software/angular` 0.3.1.

#### 0.4.1 (2026-12-08)

- **Changed** A new client takes `@meadowlark-software/angular-config` 0.2.2, built on
  `@meadowlark-software/typescript-config` 0.1.0.

#### 0.4.0 (2026-12-07)

- **Changed** A new client takes `@meadowlark-software/angular` 0.3.0, with roles.

#### 0.3.0 (2026-12-07)

- **Added** The client `ng-new` makes signs people in: its sign-in page has a button that goes to the API's sign-in
  through its OpenID Connect provider and comes back to where the person was going, or, when the API signs in by name,
  as `AddOpenIdSignIn` does in development with no provider, a form for the name. Its development server sends
  `/signin-oidc`, where the provider answers, on to the API with `/api`. It said signing in was not set up yet. It uses
  `@meadowlark-software/angular` 0.2.0.

#### 0.2.0 (2026-12-07)

- **Added** `ng generate slice --slice Invoices --item Invoice`, run in a client, adds a slice's page: the page, its
  API client and tests, its messages, and its entry in `src/app/slices.ts`, from which the shell makes its routes and
  links. The client lists `@meadowlark-software/schematics` in its devDependencies and in `angular.json`'s
  `schematicCollections`, so `ng generate` finds it.
- **Changed** `ng-new` makes the first slice's page with `slice`, and the shell's routes and links come from
  `src/app/slices.ts` instead of naming the first slice.

#### 0.1.2 (2026-12-06)

- **Changed** The client it makes uses `@meadowlark-software/angular-config` 0.2.1.

#### 0.1.1 (2026-12-06)

- **Changed** The client it makes is formatted for, and passes, `@meadowlark-software/angular-config` 0.2.0.

#### 0.1.0

The changes up to this version are in the repository's commit history.

### @meadowlark-software/typescript-config

#### 0.2.0 (2026-12-08)

- **Changed** An inline type specifier, `import { a, type B }` or `export { a, type B }`, is an error: a type-only
  import or export is a statement of its own, `import type { B }`, as the fixes of `consistent-type-imports` already
  wrote it.
- **Added** A `restrictedSyntax` option, which adds AST selectors to ban to those on reading the time, as
  `restrictedProperties` adds properties.
- **Added** A `javascriptFiles` option, which lints the project's own JavaScript, such as its `.mjs` scripts, with
  ESLint's recommended rules and Node's globals, as CommonJS for a `.cjs` file and for a `.js` one unless the project's
  `package.json` says `"type": "module"`. The bans on reading the time do not apply to these files.
- **Added** `@meadowlark-software/typescript-config/prettier-config`, a function that returns the format settings with
  the project's Prettier plugins, for a `.prettierrc.mjs` such as an Astro site's.
- **Upgrading** Split each inline type specifier into a statement of its own, `import { a } from 'x'` and
  `import type { B } from 'x'`; `eslint --fix` does not do it.
- **Upgrading** Optionally, drop the workarounds these options replace: move the selectors and properties of a block of
  your own that sets `no-restricted-syntax` or `no-restricted-properties` to `restrictedSyntax` and
  `restrictedProperties`, deleting any copy of the shared `Date` selectors; replace a `.prettierrc.mjs` that spreads
  `prettier.json` with `prettierConfig({ plugins })`; and replace an extension that lints `.js` or `.mjs` files with
  `@eslint/js` with `javascriptFiles`.

#### 0.1.1 (2026-12-08)

- **Fixed** A spec or test written as `.tsx`, `.mts` or `.cts`, such as a React component's `Button.test.tsx`, is
  linted as a `.ts` one is, without the 300-line limit and with the looser rules for mocks and fixtures.

#### 0.1.0 (2026-12-08)

- **Added** The strict compiler, lint and format settings of `@meadowlark-software/angular-config` 0.2.1 that hold for
  any TypeScript project, for one that is not an Angular client: `tsconfig.json`, `eslint.js` and `prettier.json`.
  Reading the time says to take it from a clock the code is given, and a `*.test.ts` file is linted as a spec is.
