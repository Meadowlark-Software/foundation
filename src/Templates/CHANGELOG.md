# Meadowlark.Foundation.Templates changelog

Each entry starts with **Added**, **Changed**, **Fixed**, **Removed** or **Upgrading**; an **Upgrading** entry says
what a consumer changes to take the version. Changes waiting for a release are under **Unreleased**.

## Unreleased

- **Changed** A new repository takes `Meadowlark.Foundation.AppHost` 0.7.0, which makes `ServiceDatabaseConventions`
  and `PublishTarget` public.
- **Changed** A new repository takes `Meadowlark.Foundation.Build` 0.7.0, which makes a namespace that does not match
  its file's folder (IDE0130), or a constant that is not PascalCase, an error.

## 0.7.3 (2026-12-10)

- **Changed** A new repository takes `Meadowlark.Foundation.AppHost` 0.6.0, which adds
  `ContainerAppsBuilderExtensions.IngressNetwork`.

## 0.7.2 (2026-12-10)

- **Changed** A new repository takes `Meadowlark.Foundation.Web.SignIn` 0.5.0, which no longer shows a person's
  `preferred_username`, often their email, as their name when the provider's ID token has no `name`, and no longer
  brings the vulnerable `Microsoft.Bcl.Cryptography` 10.0.2.

## 0.7.1 (2026-12-09)

- **Changed** A new repository takes `Meadowlark.Foundation.Persistence.Postgres` 0.7.0, whose migration job checks
  that the application role signs in, and `Meadowlark.Foundation.ServiceDefaults` 0.3.0, which records Npgsql's traces
  and metrics.

## 0.7.0 (2026-12-09)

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

## 0.6.6 (2026-12-09)

- **Changed** A new repository takes `Meadowlark.Foundation.AppHost` 0.4.0, whose health endpoint stays internal when
  the app host runs too.

## 0.6.5 (2026-12-08)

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

## 0.6.4 (2026-12-08)

- **Changed** A new repository takes `Meadowlark.Foundation.Web` 0.8.0, which answers 503 when a person's roles cannot
  be found out, and `Meadowlark.Foundation.Web.SignIn` 0.2.0 and `Meadowlark.Foundation.Web.Testing` 0.6.0, which
  require it.
- **Changed** A new repository takes `Meadowlark.Foundation.Build` 0.6.1, whose code fix names the arguments `MF0006`
  reports.
- **Changed** A new repository takes `Meadowlark.Foundation.ServiceDefaults` 0.2.1, which lets a service leave a check
  out of `/health/ready`.
- **Changed** A new repository takes `Meadowlark.Foundation.AppHost` 0.2.0, which adds `PublishBehindContainerAppsIngress`
  for Azure Container Apps and `ProjectHost`, which builds a host in a test with the environment the app host gives it.

## 0.6.3 (2026-12-08)

- **Changed** A new repository's `docs/agents/` copies are of the shared rules at documents commit `bffbe68`, which adds
  `typescript.md`: the rules every TypeScript project shares, which `angular 8`, `8a`, `9` and `12` move to as
  `typescript 2`, `3`, `4` and `6`. Its `AGENTS.md` asks for `typescript.md` to be read beside `angular.md`.

## 0.6.2 (2026-12-08)

- **Changed** A new repository takes `Meadowlark.Foundation.Web` 0.7.1, which keeps Astro's hashed `_astro` files for a
  year, with `Web.SignIn` 0.1.1 and `Web.Testing` 0.5.3, which depend on it.

## 0.6.1 (2026-12-08)

- **Changed** A new repository's `Web.Api.Host` takes `Meadowlark.Foundation.Web.SignIn` 0.1.0 for `AddOpenIdSignIn`,
  which `Meadowlark.Foundation.Web` 0.7.0 no longer holds.
- **Changed** A new repository takes `Meadowlark.Foundation.Web` 0.7.0 and `Web.Testing` 0.5.2, whose `UseWebDefaults`
  adds CORS and the output cache, which apply only to the endpoints that ask for them.

- **Changed** A new repository's `docs/agents/` copies are of the shared rules at documents commit `19d3c4b`: `csharp 9`
  asks for named arguments past three parameters instead of a limit, `csharp 11` and `12` say what a factory makes and
  which process fact a static may keep, `csharp 16` adds `IConsole`, and `csharp 19` lets a package read its own fixed
  section.

## 0.6.0 (2026-12-08)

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

## 0.5.0 (2026-12-07)

- **Changed** A new repository takes `Meadowlark.Foundation.ServiceDefaults` 0.2.0, which exports the Foundation
  packages' metrics.
- **Changed** A new slice reads the signed-in person with `RequiredPersonKey()` from
  `Meadowlark.Foundation.Hosting`, instead of its own copy of the rule.
- **Changed** A new repository takes `Meadowlark.Foundation.Persistence.Postgres` 0.5.0, whose
  `ContextsWithPendingModelChanges` says which context's migrations assembly a test cannot load, and
  `Meadowlark.Foundation.Web` and `Web.Testing` 0.5.0, with roles.

## 0.4.0 (2026-12-07)

- **Added** A new repository's `MigrationJobTests` checks that every context the migration job migrates matches its
  migrations, with `ContextsWithPendingModelChanges` from `Meadowlark.Foundation.Persistence.Postgres` 0.4.0, so a
  change to how a context is registered fails `dotnet test` instead of the deploy. A repository made by an earlier
  version may add the test from the template.
- **Changed** A new repository takes `Meadowlark.Foundation.Web` and `Web.Testing` 0.4.0: its client pages are compressed again, and a key in the
  `ForwardedHeaders`, `Hsts` or `RateLimits` section that no setting reads stops its start.

## 0.3.0 (2026-12-07)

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

## 0.2.3 (2026-12-07)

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

## 0.2.2 (2026-12-06)

- **Changed** A new repository references `Meadowlark.Foundation.Build` 0.5.0 and
  `Meadowlark.Foundation.Architecture.Xunit` 0.2.1.
- **Changed** A new repository's copies of the shared rules in `docs/agents/` are those of `documents` c529556: a
  project's map and tables move to `docs/` when `AGENTS.md` passes its budget, a test's `!` needs no comment, and
  `MF0010` enforces `AGENTS 9` beside `MF0005`.

## 0.2.1 (2026-12-06)

- **Changed** A new repository references `Meadowlark.Foundation.Build` 0.4.1.
- **Changed** A new repository's copies of the shared rules in `docs/agents/` are those of `documents` 44d79a7: work
  started by a message, retry or schedule is safe to run twice (`AGENTS 5a`), decision records go in
  `docs/decisions/`, templates use the built-in control flow with lazy routes (`angular 6a`), conditions are booleans
  (`angular 8a`), tests are exempt from the method limit and the file seam, and only packages have XML docs.

## 0.2.0

The changes up to this version are in the repository's commit history.
