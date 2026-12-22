# Packages

What each package is for, and how a consumer takes them up. Every package is released at one version, so a consumer
takes all it uses at the same version, which a repository made from the templates sets once, in
`MeadowlarkFoundationVersion` in its `Directory.Packages.props`. What each release changed is in
[`CHANGELOG.md`](../CHANGELOG.md), which every package also carries.

| Package | Purpose |
| --- | --- |
| `Meadowlark.Foundation.AppHost` | What every service's Aspire app host shares: Postgres with a data volume, the migration job that runs first and keeps a least-privilege role in step, services that connect as that role, health probes on an internal port the service defaults answer them on, fixed when published, with a Docker Compose healthcheck, the service's client, run on its development server and built into the service's image when published, and, on Docker Compose, a certificate for the data protection keys, Caddy in front of a service with its own certificate, and services that restart until stopped and log to the server's journal; used only by the app host |
| `Meadowlark.Foundation.AppHost.Azure` | What an app host adds to publish to Azure Container Apps: the service database on Azure Database for PostgreSQL flexible server, with its administrator's secret in a Key Vault of its own, the same least-privilege role and the migration job as a Container Apps job, run here exactly as AppHost's, the forwarded headers a service behind Container Apps' ingress reads, data protection keys encrypted with a Key Vault key in a vault with purge protection, the host names Azure gives a service as its `AllowedHosts`, a host name of the service's own with Azure's managed certificate, and the Log Analytics workspace's retention and daily cap and the cheapest flexible server, for an app that should cost little; used only by the app host |
| `Meadowlark.Foundation.AppHost.Testing` | `ProjectHost`, which builds a service's host in a test with the environment the app host's model gives it, so a setting the app host gives and the host does not read, or a service the host cannot make, stops the test; used only by tests |
| `Meadowlark.Foundation.Build` | Enforcement for `csharp 1`, `6a`, `7`, `8`'s names, `9`'s positional records, `10`, `12`'s static state, `13`, `14`, `16`, `17`, `18`, `20` and `21`, and `AGENTS 9` and `13`, in a consuming repository |
| `Meadowlark.Foundation.Commands` | Command-line tools built from command definitions, on `System.CommandLine`: each names its arguments, options and sub-commands, registers its own services and runs in a container of its own, with shared exit codes |
| `Meadowlark.Foundation.DataProtection` | ASP.NET data protection keys that one process stores, a year ahead, and every other only reads: a shared application name, encryption, and a one-time copy from the store they were kept in before; the store comes from another package, such as Persistence.Postgres |
| `Meadowlark.Foundation.DataProtection.Azure` | The `AzureKeyVault` way of encrypting DataProtection's keys, with a key in Azure Key Vault reached as the process's managed identity; kept apart so a service that encrypts them another way does not take the Azure SDK |
| `Meadowlark.Foundation.FileFormats` | Versioned JSON files a person writes, such as a price list or a rule set, read strictly: every mistake is reported at once, and a version the build does not read is refused |
| `Meadowlark.Foundation.Hosting` | What every host agrees on: settings read strictly and checked as the host starts, a developer's own settings file, the key a signed-in person is known by, and whether the process is the build writing an API's document |
| `Meadowlark.Foundation.Http` | Typed clients for third-party sources, as `csharp 28` asks: a `User-Agent` that names a contact, a few retries of a source's own failures and none of a refusal, and timeouts |
| `Meadowlark.Foundation.Jobs` | Background work for a generic host: scheduled jobs, run in one process at a time, run-once jobs and step timings |
| `Meadowlark.Foundation.Persistence.Postgres` | EF Core on Postgres: context registration, a migration job that keeps a least-privilege role in step, Serializable retry, a job lock, a transactional outbox, keyset paging, a readiness check, shared data protection keys and sessions kept on the server |
| `Meadowlark.Foundation.Persistence.Postgres.Testing` | A Postgres container for tests, with an empty database per test, the xUnit v3 assembly fixture that starts it, and an EF context's test database; used only by tests |
| `Meadowlark.Foundation.Platform` | The seams `csharp 16` requires: `IFileSystem`, `IEnvironment` and `IConsole`; the JSON settings every application shares; and `Page` and `PageRequest`, for lists read a page at a time |
| `Meadowlark.Foundation.Platform.Testing` | In-memory doubles of those seams, and `RecordedResponses`, which stands in for the network; used only by tests |
| `Meadowlark.Foundation.Processes` | Interfaces for reading another process's memory and sending it input, and what of both needs no operating system: byte patterns, region searches and held modifier keys |
| `Meadowlark.Foundation.Processes.Windows` | Those interfaces on 64-bit Windows: the memory reader, windows, and input that is injected, posted to a window, or posted with the target's cursor and key-state functions patched; it builds anywhere and runs on Windows |
| `Meadowlark.Foundation.ServiceDefaults` | What every service shares: telemetry, service discovery and health probes on their own port |
| `Meadowlark.Foundation.Web` | What every web API that serves its own client shares: trusted proxies, HTTPS only, only its own host names, a body limit, a cross-site guard, security headers, problem details, a session cookie whose sign-out reaches every instance, rate limits, kept answers and CORS when an endpoint asks, and the client's files, a single-page app's or a static site's |
| `Meadowlark.Foundation.Web.SignIn` | Sign-in through an OpenID Connect provider, such as Microsoft Entra ID, into Web's session cookie, and by name in development with no provider; kept apart so a service that signs no one in does not take the OpenID Connect handler |
| `Meadowlark.Foundation.Web.Testing` | A loopback site for tests of a service's pipeline over real HTTP, with its logs kept, and an API site that runs a slice's endpoints behind the web defaults with a test sign-in, a client that keeps Secure cookies over loopback HTTP, and a check of the kept OpenAPI document; used only by tests |
| `Meadowlark.Foundation.Architecture` | The checks `csharp 4` and `5` name, and the solution check; used only by tests |
| `Meadowlark.Foundation.Architecture.Xunit` | xUnit v3 assertions for those checks; used only by tests |
| `Meadowlark.Foundation.Templates` | `dotnet new meadowlark`, a service repository with these packages, `AGENTS.md` and the finish commands in place, and `dotnet new meadowlark-slice` |

| npm package | Purpose |
| --- | --- |
| `@meadowlark-software/typescript-config` | Enforcement for `typescript 1`, `2`, `3` and `7`: the strict compiler, lint and format settings of any TypeScript project, whatever its framework, such as an Astro site: no reading the time or randomness from the environment, no `default` arm on a switch over a union, and no string or number as a condition |
| `@meadowlark-software/angular-config` | Enforcement for `angular 1`, `2`, `7`, `10` and `13` in a consuming client, on top of `typescript-config` |
| `@meadowlark-software/angular` | What every Angular client shares: the clock `angular 13` names, loads, polled loads, paged loads and debounced requests as signals, page load states, server errors on form fields, a sign-in guard and sign-in through the API's provider or, in development, by name, a reload after a deploy, page titles, the theme, table sorting with a sort header and choices kept in the address; and for its tests, a fake clock, fake problem answers, DOM and key helpers and an accessibility check |
| `@meadowlark-software/schematics` | `ng new --collection @meadowlark-software/schematics`: the Angular client of a repository made by `dotnet new meadowlark`, with the shared packages, its first slice's page and the finish commands in place; and `ng generate slice`, which adds the page of a slice made by `dotnet new meadowlark-slice` |

A consumer adds `<PackageReference Include="Meadowlark.Foundation.Build" />` in its root `Directory.Build.props`, so
every project references it directly; its `build/` files apply only to direct references. A package used only by
tests sets `<IsTestSupportProject>true</IsTestSupportProject>`, so the analyzers for rules that do not apply to tests
skip it.

An Aspire app host adds `<PackageReference Include="Meadowlark.Foundation.AppHost" />` beside `Aspire.Hosting.AppHost`
and calls `AddServiceDatabase`, `WithServiceDatabase` and `WithHealthProbes`, as its README shows; it brings
`Aspire.Hosting.Docker`, `Aspire.Hosting.Dotnet` and `Aspire.Hosting.PostgreSQL` with it. A test project that builds a
service's host with what the app host gives it references `Meadowlark.Foundation.AppHost.Testing`, for `ProjectHost`.
An app host that publishes to Azure adds `Meadowlark.Foundation.AppHost.Azure` and calls `AddAzureServiceDatabase` in
place of `AddServiceDatabase`, `PublishBehindContainerAppsIngress`, `WithKeyVaultDataProtection` and
`WithAzureAllowedHosts`; it brings AppHost and Aspire's Container Apps, Key Vault and Azure PostgreSQL hosting packages
with it.

## Defaults and deviations

Every package works with no settings at all: what it does unasked is the choice every service should make, and a
service says only where it differs. Where it differs comes from one of two places, by one rule:

- **What varies by deployment comes from configuration**, such as a port, the proxies in front, a rate limit, a
  connection string, a key's protection or a job left off on one machine. Where code may also change it, the
  registration call takes a `configure` that is given the settings bound from configuration and returns them changed,
  with `with`; what it leaves keeps what configuration says, and the result is checked as configuration alone would
  be. Secrets, such as the application role's password or a sign-in provider's client secret, come only from
  configuration.
- **What shapes the service comes from code**, in the record the registration call takes, such as a context's
  connection string name and schema, an outbox's job name, batch and interval, or a job's schedule: these are the same
  in every deployment, and reviewed with the code that relies on them.

| Package | From configuration | From code |
| --- | --- | --- |
| ServiceDefaults | `Health:Port`; `OTEL_EXPORTER_OTLP_ENDPOINT` | — |
| Web | `ForwardedHeaders`, `Hsts`, `RateLimits`, `SignIn`, `SignIn:OpenId`, `AllowedHosts` and `Kestrel:Limits:MaxRequestBodySize`, each changeable by `AddWebDefaults(configure)`, `AddCookieSignIn(configure)` or `AddOpenIdSignIn(configure)`; the provider's client secret only from configuration | `WebPipeline`, for `UseWebDefaults`; the prefix `MapApi` takes |
| Http | — | `SourceClientOptions` |
| Jobs | `Jobs`: jobs left off | `JobSchedule` |
| DataProtection | `DataProtection`, through `SharedDataProtection.FromConfiguration`, read when the keys are first used | `SharedDataProtection`, `KeyProtectionWay` |
| DataProtection.Azure | `DataProtection:KeyVaultKeyId` and `DataProtection:ManagedIdentityClientId` | `AzureKeyVaultProtection.FromConfiguration`, or `AzureKeyVaultProtection.Way` given to `SharedDataProtection.FromConfiguration` |
| Persistence.Postgres | `ConnectionStrings`; `Persistence:ApplicationRole` | `PostgresContext`, `OutboxSettings` |
| AppHost | The application role's password, generated and kept in the app host's user secrets; the data protection certificate's file and password, as deployment parameters | `ServiceDatabaseOptions`, and the resources `AddServiceDatabase` returns |
| AppHost.Azure | The application role's password, as AppHost's; the flexible server's administrator, generated by Aspire into its vault | `ServiceDatabaseOptions`, the resources `AddAzureServiceDatabase` returns, the vault `WithKeyVaultDataProtection` is given and its `KeyVaultDataProtectionOptions`, and the other hosts `WithAzureAllowedHosts` is given |

A package that adds a setting puts it in one column by this rule, and a row here. A service's own settings follow the same rule
through `AddSettings` in `Meadowlark.Foundation.Hosting`, which binds, checks and registers them as the packages do
theirs.
