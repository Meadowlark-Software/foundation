# Packages

What each package is for, and how a consumer adds it. All packages share one version, so use the same version of each. A
repository made from the templates sets it once, as `MeadowlarkFoundationVersion` in `Directory.Packages.props`.
[`CHANGELOG.md`](../CHANGELOG.md), which every package includes, lists what each release changed. [`finding.md`](finding.md) says which part to use for a task.

| Package | Purpose |
| --- | --- |
| `Meadowlark.Foundation.AppHost` | What every service's Aspire app host shares: Postgres with a data volume, a migration job that runs first and maintains a least-privilege role, services that connect as that role, health probes on an internal port, and the service's client, run on its development server and built into the service's image when published. For Docker Compose, it adds health checks, a certificate for the data protection keys, Caddy in front of a service with its own certificate, or shared by several apps on a server, restart until stopped, jobs that run once, memory limits, settings that only the server keeps, logging to the server's journal, and a step that packs a version to send to the server. Used only by the app host |
| `Meadowlark.Foundation.AppHost.Azure` | What an app host adds to publish to Azure Container Apps: the service database on Azure Database for PostgreSQL flexible server, with its administrator's secret in its own Key Vault and the migration job as a Container Apps job; the forwarded headers of Container Apps' ingress; data protection keys encrypted with a Key Vault key, in a vault with purge protection; the service's Azure host names as its `AllowedHosts`; a custom host name with a certificate that Azure manages; deploy steps that run a job and check that new revisions start; low-cost settings for the Log Analytics workspace and the flexible server; and a template that stops an app in a flood of traffic ([guide](flood-shut-off.md)). When run locally, the database is the same as AppHost's. Used only by the app host |
| `Meadowlark.Foundation.AppHost.Testing` | `ProjectHost`, which builds a service's host in a test with the environment that the app host's model gives it. The test fails if the host does not read a setting it is given, or cannot create a service. Used only by tests |
| `Meadowlark.Foundation.Build` | Enforcement for `csharp 1`, `6a`, `7`, `8`'s names, `9`'s positional records, `10`, `12`'s static state, `13`, `14`, `16`, `17`, `18`, `20`, and `21`, and `AGENTS 9` and `13`, in a consuming repository |
| `Meadowlark.Foundation.Commands` | Command-line tools built from command definitions, on `System.CommandLine`. Each command declares its arguments, options, and subcommands, registers its own services, and runs in its own container. Exit codes are shared |
| `Meadowlark.Foundation.DataProtection` | ASP.NET data protection keys that one process stores, a year ahead, and every other process only reads, with a shared application name, encryption, and a one-time copy from a previous store. Another package, such as Persistence.Postgres, provides the store |
| `Meadowlark.Foundation.DataProtection.Azure` | The `AzureKeyVault` way of encrypting DataProtection's keys, with a key in Azure Key Vault that the process accesses as its managed identity. A separate package, so that other services do not depend on the Azure SDK |
| `Meadowlark.Foundation.FileFormats` | Strict reading of versioned JSON files that a person writes, such as a price list or a rule set. Every mistake is reported at once, and an unsupported version is refused |
| `Meadowlark.Foundation.Hosting` | What every host shares: settings read strictly and checked at startup, a developer's local settings file, the key that identifies a signed-in person, and detection of the build that writes an API's document |
| `Meadowlark.Foundation.Http` | Typed clients for third-party sources, as `csharp 28` requires: a `User-Agent` that names a contact, a few retries of a source's own failures but none of a refusal, timeouts, and a maximum response size |
| `Meadowlark.Foundation.Jobs` | Background work for a generic host: scheduled jobs that each run in one process at a time, run-once jobs, and step timings |
| `Meadowlark.Foundation.Persistence.Postgres` | EF Core on Postgres: context registration, a migration job that maintains a least-privilege role, Serializable retries, a job lock, a transactional outbox, keyset paging, a readiness check, shared data protection keys, and sessions kept on the server |
| `Meadowlark.Foundation.Persistence.Postgres.Testing` | A Postgres container for tests, with an empty database per test, the xUnit v3 assembly fixture that starts it, and a context's test database, with the tables and services of the service's own registration. Used only by tests |
| `Meadowlark.Foundation.Platform` | The seams `csharp 16` requires, `IFileSystem`, `IEnvironment`, and `IConsole`; the JSON settings every application shares; and `Page` and `PageRequest`, for lists read a page at a time |
| `Meadowlark.Foundation.Platform.Testing` | In-memory doubles of those seams, and `RecordedResponses`, which replaces the network. Used only by tests |
| `Meadowlark.Foundation.Processes` | Interfaces for reading another process's memory and sending it input, and the parts that need no operating system: byte patterns, region searches, and held modifier keys |
| `Meadowlark.Foundation.Processes.Windows` | Those interfaces on 64-bit Windows: the memory reader, windows, and input that is injected, posted to a window, or posted with the target's cursor and key-state functions patched. Builds on any platform and runs only on Windows |
| `Meadowlark.Foundation.ServiceDefaults` | What every service shares: telemetry, with secrets in paths hidden, service discovery, and health probes on a separate port |
| `Meadowlark.Foundation.Web` | What every web API that serves its own client shares: trusted proxies, HSTS, allowed host names, a body limit, a cross-site guard, security headers, problem details, a session cookie with sign-out on every instance, rate limits, cached answers and CORS for endpoints that ask for them, and the files of a single-page app or static site |
| `Meadowlark.Foundation.Web.SignIn` | Sign-in through an OpenID Connect provider, such as Microsoft Entra ID, into Web's session cookie, and sign-in by name in development with no provider. A separate package, so that services without sign-in do not depend on the OpenID Connect handler |
| `Meadowlark.Foundation.Web.Testing` | For tests over real HTTP: a loopback site that runs a service's pipeline and keeps its logs, an API site that runs a slice's endpoints behind the web defaults with a test sign-in, a client that keeps Secure cookies over loopback HTTP, and a check of the kept OpenAPI document. Used only by tests |
| `Meadowlark.Foundation.Architecture` | The checks `csharp 4` and `5` name, the solution and committed secrets checks, and an assertion for them in any test framework. Used only by tests |
| `Meadowlark.Foundation.Templates` | `dotnet new meadowlark`, which creates a service repository with these packages, `AGENTS.md`, and the finish commands, and `dotnet new meadowlark-slice`, which adds a slice to one |

| npm package | Purpose |
| --- | --- |
| `@meadowlark-software/typescript-config` | Enforcement for `typescript 1`, `2`, `3`, and `7`: strict compiler, lint, and format settings for a TypeScript project in any framework, such as an Astro site. They ban reading the time or randomness from the environment, a `default` arm on a switch over a union, and a string or number as a condition |
| `@meadowlark-software/angular-config` | Enforcement for `angular 1`, `2`, `7`, `10`, and `13` in a consuming client, in addition to `typescript-config` |
| `@meadowlark-software/angular` | What every Angular client shares: the clock `angular 13` names; loads, polled loads, paged loads, and debounced requests as signals; page load states; server errors on form fields; copies to the clipboard; the focus after navigation; a sign-in guard, with sign-in through the API's provider or, in development, by name; a reload after a deploy; page titles; the theme; and table sorting, with a sort header and choices kept in the address. For tests, it has a fake clock, fake problem answers, DOM and key helpers, and an accessibility check |
| `@meadowlark-software/schematics` | `ng new --collection @meadowlark-software/schematics`, which creates the Angular client of a repository made by `dotnet new meadowlark`, with the shared packages, its first slice's page, and the finish commands; and `ng generate slice`, which adds the page of a slice made by `dotnet new meadowlark-slice` |

## Adding the packages

- **Build.** Add `<PackageReference Include="Meadowlark.Foundation.Build" />` to the root `Directory.Build.props`, so
  that every project references it directly. Its `build/` files apply only to direct references. In a library that only
  tests use, set `<IsTestSupportProject>true</IsTestSupportProject>`, which turns off the analyzers for rules that do
  not apply to tests.
- **A package with registration methods**, such as `AddServiceDefaults`. A project that references it directly, with
  implicit usings on, needs no `using` to call them. The props file in the package's `build/` folder adds their
  namespaces, and `ImplicitUsingTests` checks it against the package's public API.
- **An Aspire app host.** Add `Meadowlark.Foundation.AppHost` beside `Aspire.Hosting.AppHost`, and call
  `AddServiceDatabase`, `WithServiceDatabase`, and `WithHealthProbes`, as its README shows. It brings in Aspire's
  Docker, .NET, JavaScript, and PostgreSQL hosting packages.
- **An app host that publishes to Azure.** Add `Meadowlark.Foundation.AppHost.Azure`. Call `AddAzureServiceDatabase`
  instead of `AddServiceDatabase`, and call `PublishBehindContainerAppsIngress`, `WithKeyVaultDataProtection`, and
  `WithAzureAllowedHosts`. It brings in AppHost and Aspire's Container Apps, Key Vault, and Azure PostgreSQL hosting
  packages.
- **Tests of a service's host.** Add `Meadowlark.Foundation.AppHost.Testing`, and use `ProjectHost`.

## Defaults and deviations

Every package works with no settings: its defaults are the choices every service should make, and a service states only
its deviations. A deviation comes from one of two places:

- **What varies by deployment comes from configuration**, such as a port, the proxies in front, a rate limit, a
  connection string, a key's protection, or a job turned off on one machine. Where code can also change it, the
  registration call takes a `configure` function, which receives the settings bound from configuration and returns a
  changed copy. The result is checked in the same way as configuration. Secrets, such as the application role's password
  or a sign-in provider's client secret, come only from configuration.
- **What shapes the service comes from code**, in the record the registration call takes, such as a context's
  connection string name and schema, an outbox's job name, batch, and interval, or a job's schedule. These are the same
  in every deployment, and are reviewed with the code that relies on them.

| Package | From configuration | From code |
| --- | --- | --- |
| ServiceDefaults | `Health:Port`; `OTEL_EXPORTER_OTLP_ENDPOINT` | `ServiceDefaultSettings`: meters, activity sources, and secret paths |
| Web | `ForwardedHeaders`, `Hsts`, `RateLimits`, `Cors`, `OutputCache`, `SignIn`, `SignIn:OpenId`, `AllowedHosts`, and `Kestrel:Limits:MaxRequestBodySize`, each changeable by `AddWebDefaults(configure)`, `AddCookieSignIn(configure)` or `AddOpenIdSignIn(configure)`; the provider's client secret only from configuration | `WebPipeline`, for `UseWebDefaults`; the prefix `MapApi` takes |
| Http | — | `SourceClientOptions` |
| Jobs | `Jobs`: jobs turned off, and overridden timings | `JobSchedule` |
| DataProtection | `DataProtection`, through `SharedDataProtection.FromConfiguration`, read when the keys are first used | `SharedDataProtection`, `KeyProtectionWay` |
| DataProtection.Azure | `DataProtection:KeyVaultKeyId` and `DataProtection:ManagedIdentityClientId` | `AzureKeyVaultProtection.FromConfiguration`, or `AzureKeyVaultProtection.Way` given to `SharedDataProtection.FromConfiguration` |
| Persistence.Postgres | `ConnectionStrings`; `Persistence:ApplicationRole` | `PostgresContext`, `OutboxSettings` |
| AppHost | The application role's password, generated and kept in the app host's user secrets; the data protection certificate's file and password, as deployment parameters | `ServiceDatabaseOptions`, and the resources `AddServiceDatabase` returns |
| AppHost.Azure | The application role's password, as AppHost's; the flexible server's administrator, generated by Aspire into its vault | `ServiceDatabaseOptions`, the resources `AddAzureServiceDatabase` returns, the vault `WithKeyVaultDataProtection` is given and its `KeyVaultDataProtectionOptions`, and the other hosts `WithAzureAllowedHosts` is given |

When you add a setting to a package, choose its column by this rule and add it to this table. A service's own settings
follow the same rule: `AddSettings` in `Meadowlark.Foundation.Hosting` binds, checks, and registers them as the packages
do theirs.
