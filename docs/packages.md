# Packages

What each package is for, and how a consumer takes them up.

| Package | Purpose |
| --- | --- |
| `Meadowlark.Foundation.AppHost` | What every service's Aspire app host shares: Postgres with a data volume, the migration job that runs first and keeps a least-privilege role in step, services that connect as that role, and health probes on the port the service defaults answer them on; used only by the app host |
| `Meadowlark.Foundation.Build` | Enforcement for `csharp 1`, `6a`, `7`, `8`'s names, `9`'s positional records, `10`, `12`'s static state, `13`, `14`, `16`, `17`, `18`, `20` and `21`, and `AGENTS 9` and `13`, in a consuming repository |
| `Meadowlark.Foundation.DataProtection` | ASP.NET data protection keys that one process stores, a year ahead, and every other only reads: a shared application name, encryption, and a one-time copy from the store they were kept in before; the store comes from another package, such as Persistence.Postgres |
| `Meadowlark.Foundation.Hosting` | Background work for a generic host: scheduled jobs, run in one process at a time, run-once jobs and step timings |
| `Meadowlark.Foundation.Persistence.Postgres` | EF Core on Postgres: context registration, a migration job that keeps a least-privilege role in step, Serializable retry, a job lock, a transactional outbox, keyset paging, a readiness check, shared data protection keys and sessions kept on the server |
| `Meadowlark.Foundation.Persistence.Postgres.Testing` | A Postgres container for tests, with an empty database per test, and the xUnit v3 assembly fixture that starts it; used only by tests |
| `Meadowlark.Foundation.Platform` | The seams `csharp 16` requires: `IFileSystem` and `IEnvironment` |
| `Meadowlark.Foundation.Platform.Testing` | In-memory doubles of those seams; used only by tests |
| `Meadowlark.Foundation.ServiceDefaults` | What every service shares: telemetry, service discovery and health probes on their own port |
| `Meadowlark.Foundation.Web` | What every web API that serves its own client shares: trusted proxies, HTTPS only, a cross-site guard, security headers, problem details, sign-in through an OpenID Connect provider into a session cookie, rate limits and the client's files |
| `Meadowlark.Foundation.Web.Testing` | A loopback site for tests of a service's pipeline over real HTTP, with its logs kept, and an API site that runs a slice's endpoints behind the web defaults with a test sign-in; used only by tests |
| `Meadowlark.Foundation.Architecture` | The checks `csharp 4` and `5` name, and the solution check; used only by tests |
| `Meadowlark.Foundation.Architecture.Xunit` | xUnit v3 assertions for those checks; used only by tests |
| `Meadowlark.Foundation.Templates` | `dotnet new meadowlark`, a service repository with these packages, `AGENTS.md` and the finish commands in place, and `dotnet new meadowlark-slice` |

| npm package | Purpose |
| --- | --- |
| `@meadowlark-software/angular-config` | Enforcement for `angular 1`, `2`, `7`, `8`, `10` and `13` in a consuming client |
| `@meadowlark-software/angular` | What every Angular client shares: the clock `angular 13` names, loads and paged loads as signals, server errors on form fields, a sign-in guard and sign-in through the API's provider or, in development, by name, a reload after a deploy, page titles, the theme and table sorting; and for its tests, a fake clock, fake problem answers and an accessibility check |
| `@meadowlark-software/schematics` | `ng new --collection @meadowlark-software/schematics`: the Angular client of a repository made by `dotnet new meadowlark`, with the shared packages, its first slice's page and the finish commands in place; and `ng generate slice`, which adds the page of a slice made by `dotnet new meadowlark-slice` |

A consumer adds `<PackageReference Include="Meadowlark.Foundation.Build" />` in its root `Directory.Build.props`, so
every project references it directly; its `build/` files apply only to direct references. A package used only by
tests sets `<IsTestSupportProject>true</IsTestSupportProject>`, so the analyzers for rules that do not apply to tests
skip it.

An Aspire app host adds `<PackageReference Include="Meadowlark.Foundation.AppHost" />` beside `Aspire.Hosting.AppHost`
and calls `AddServiceDatabase`, `WithServiceDatabase` and `WithHealthProbes`, as its README shows; it brings
`Aspire.Hosting.Dotnet` and `Aspire.Hosting.PostgreSQL` with it.
