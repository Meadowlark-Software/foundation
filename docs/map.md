# Map

What each folder of this repository holds.

| Path | What it is |
| --- | --- |
| `src/AppHost/` | What a service's Aspire app host shares: `AddServiceDatabase`, Postgres with its migration job and the application role, `WithServiceDatabase`, `WithHealthProbes`, with the port, ingress and Compose healthcheck a deployment needs, `WithClient`, which runs a service's client on its development server and, published, builds it into the service's image, `WithCertificateDataProtection`, a mounted certificate for the data protection keys on Docker Compose, and `ServiceDatabaseConventions` and `PublishTarget`, which `AppHost.Azure` follows |
| `src/AppHost.Testing/` | `Meadowlark.Foundation.AppHost.Testing`: `ProjectHost`, which builds a service's host in a test with the environment the app host's model gives it |
| `src/AppHost.Azure/` | What an app host adds to publish to Azure Container Apps: `AddAzureServiceDatabase`, which runs as `AddServiceDatabase` and publishes a flexible server, its vault and the migration job as a Container Apps job that `aspire deploy` runs before the services, its `WithServiceDatabase`, `PublishBehindContainerAppsIngress`, for the forwarded headers of Container Apps' ingress, `WithKeyVaultDataProtection`, a Key Vault key for the service's data protection keys, `WithAzureAllowedHosts`, and `WithLogAnalyticsLimits` and `WithLowestCost`, which keep the logs and the flexible server cheap |
| `src/Build/` | `Meadowlark.Foundation.Build`: build settings, analyzer severities and `BannedSymbols.txt`, shipped in `build/` |
| `src/Build.Analyzers/` | Meadowlark's own Roslyn analyzers, `MF0001` to `MF0015`; shipped inside the Build package, and run on this repository |
| `src/Build.CodeFixes/` | Code fixes for those analyzers, apart from them because they need `Microsoft.CodeAnalysis.Workspaces`, which the compiler does not load; shipped inside the Build package |
| `src/Commands/` | `CommandRunner`, which runs a command-line tool made of `ICommandDefinition`s, `Arguments` and `StandardExitCodes` |
| `src/DataProtection/` | Data protection keys whose store another package gives: `SharedDataProtection`, read by hand or from the `DataProtection` section when the keys are first used, the `Certificate` way, the services' read-only key ring, and `IDataProtectionKeyStock`, which stores a year of keys ahead and copies them once from an old store |
| `src/DataProtection.Azure/` | `AzureKeyVaultProtection`: the `AzureKeyVault` way of encrypting the keys, from `DataProtection:KeyVaultKeyId` and `ManagedIdentityClientId` |
| `src/FileFormats/` | `FileFormat`, which reads a versioned JSON file a person writes and reports everything wrong with it, and `FormatPolicy`, the versions of a file a build reads |
| `src/Hosting/` | What every host agrees on: `AddSettings`, `SettingsReader` and `SettingsCheck`, `AddLocalSettings`, `PersonKey` and `ApiDocumentBuild` |
| `src/Http/` | `AddSourceClient`, which registers a typed client for a third-party source, and `SourceClientOptions`; the `User-Agent`, retries and attempt timeout it gives each |
| `src/Jobs/` | Scheduled jobs, their board and the lock that runs each in one process, run-once jobs, step timings, and `AddJobsServices` |
| `src/Persistence.Postgres/` | EF Core contexts on Postgres, the migration job and its application role, Serializable retry, the advisory job lock, the outbox, keyset paging, the readiness check, data protection keys and sessions kept on the server |
| `src/Persistence.Postgres.Testing/` | `PostgresTestServer`: a Postgres container with a database per test, and `PostgresServerFixture`, the xUnit assembly fixture that holds one, and `TestDatabase<TContext>`, an EF context's database for one test |
| `src/Platform/` | `IFileSystem`, with its halves `IFileManipulation` and `IDirectoryManipulation`, `IEnvironment` and `IConsole`, their real implementations, `AddPlatformServices`, `JsonDefaults`, `Page` and `PageRequest`, `Forward` and `FindAncestorContaining` |
| `src/Platform.Testing/` | `InMemoryFileSystem`, `InMemoryEnvironment`, `InMemoryConsole`, `RecordedResponses` and `RepositoryRoot` |
| `src/Processes/` | The interfaces another process is read and sent input through, and, at its root, the byte patterns, chunked scans and region searches over its memory; `Input/` holds the pointer, the keyboard and `ChordedInput` |
| `src/Processes.Windows/` | Those interfaces on Windows: at its root the reader and `AddWindowsProcessServices`; in `Input/`, the only part that can change a process, `SendInput/`, `PostMessage/`, `Cursor/` and `Patch/`, which replaces functions in the target, and `AddWindowsInputServices` |
| `src/Architecture/` | Architecture checks that need a whole repository or a container, each returning what it inspected and its violations |
| `src/Architecture.Xunit/` | `ArchitectureAssert.PassesAsync` for xUnit v3 |
| `test/AppHost.Tests/` | Tests of the app host model the package builds, without running it, and of the files Aspire's Container Apps and Compose publishers write from it, in the repository template's app host directory, so the projects it adds are the template's, with a client of its own in `TestClient/` |
| `test/AppHost.Testing.Tests/` | Tests of `ProjectHost`, on entry points in `TestHosts` written as a service's `Program` is |
| `test/AppHost.Azure.Tests/` | Tests of the model `AppHost.Azure` builds, run and published, of the files Aspire's Container Apps publisher writes from it, of its deploy steps and of how it runs the migration job, on the `Model` from `AppHost.Tests.Shared` |
| `test/Build.Tests/` | Tests of the files the build package ships, read as embedded resources |
| `test/Build.Analyzers.Tests/` | Tests of each analyzer on C# snippets compiled in memory, and of each code fix in a workspace held in memory |
| `test/Commands.Tests/` | Tests of which command runs, with which services, and of the exit codes |
| `test/DataProtection.Tests/` | Tests of the key stock, the copy, the shared application name and the `DataProtection` section, on keys held in memory and a fake clock |
| `test/DataProtection.Azure.Tests/` | Tests of the `AzureKeyVault` way's settings, its encryptor and credential, made without reaching a vault |
| `test/FileFormats.Tests/` | Tests of what a file is refused for, and of the versions a format reads |
| `test/Hosting.Tests/` | Tests of the settings, the local settings file, the person's key and the document build |
| `test/Http.Tests/` | Tests of what a source client sends, retries and gives up on, on recorded responses and a fake clock |
| `test/Jobs.Tests/` | Tests of the job hosts, the board and the step timer, on a fake clock |
| `test/Persistence.Postgres.Tests/` | Tests against a real Postgres, started once per run with Testcontainers |
| `test/Platform.Tests/` | Contract tests run against both file systems: the model for testing a seam and its double |
| `test/Processes.Tests/` | Tests of the patterns, scans and searches over memory held in arrays, and of held modifier keys |
| `test/Processes.Windows.Tests/` | Tests that patch and read their own process and a child, so they run only on Windows, in CI's `windows` job; also the registration check and `WritePathTests`, which keeps code that can change a process inside `Input/` |
| `test/ServiceDefaults.Tests/` | Tests of the health server over loopback HTTP, and of hosts built with the defaults |
| `test/Web.SignIn.Tests/` | Tests of sign-in through a fake OpenID Connect provider, its settings, and sign-in by name in development |
| `test/Web.Tests/` | Tests of each pipeline step on a loopback site, with a client build embedded in the assembly, and of the loopback and API sites themselves |
| `src/ServiceDefaults/` | `AddServiceDefaults`: OpenTelemetry, service discovery and the health server on its own port |
| `src/Web/` | `AddWebDefaults`, `UseWebDefaults` and the shared pipeline steps it takes in order: forwarded headers, HSTS, cross-site guard, security headers and the API's `Cache-Control`, problem answers and the 503 for a backend that is down, cookie sign-in, rate limits, the client; the OpenAPI document's transformers; and `OkOrBadCursor`, which answers with a page; `Sessions/` holds a signed-in person's session: its settings and endpoints, its roles, checks and details, and signing out everywhere |
| `src/Web.SignIn/` | `AddOpenIdSignIn`: sign-in through an OpenID Connect provider, or by name in development, mapped under the session as an `ISessionSignIn` |
| `src/Web.Testing/` | `LoopbackSite`: a site on a loopback port of its own, whose logs are kept for assertions, `ApiSite`, one that runs endpoints behind `UseWebDefaults` with a test sign-in, `LoopbackCookies`, which keeps a site's Secure cookies over loopback HTTP, and `KeptOpenApiDocument`, which checks the served OpenAPI document against the kept one |
| `src/Templates/` | The `dotnet new` templates: `content/Repository/`, a whole service repository, and `content/Slice/`, a slice to add to one, which the repository template also uses for its first slice |
| `test/Templates.Tests/` | Tests that the templates use this repository's package versions, SDK and rules |
| `test/Packages.Tests/` | Tests that every package is at the shared version, and that `CHANGELOG.md` is well formed and agrees with it |
| `test/Architecture.Tests/` | Tests of each check, and `RepositoryArchitectureTests`, which holds this repository to them |
| `experiments/` | Projects for experimenting and learning, which are not packages; [`experiments/README.md`](../experiments/README.md) says which rules they may relax. `Directory.Build.props` makes each `.Tests` project an xUnit v3 test |
| `experiments/Actors/` | Typed actors, in one process or shared among several: the runtime in `Actors/`, the source generator that writes each actor's `Receive`, its messages' methods and their JSON in `Actors.Generators/`, the NATS transport, durable commands and saved states in `Actors.Nats/`, a test kit that restarts actors and repeats their messages in `Actors.Testing/`, a sample in `Actors.Sample/`, an order system in `Actors.Shop/`, and their tests |
| `benchmarks/Processes.Benchmarks/` | Benchmarks of the pattern matcher and of each memory search against a plain loop. `dotnet test` only builds them; from the root, `dotnet run -c Release --project benchmarks/Processes.Benchmarks -- --filter "*"` runs them all and leaves its reports in `artifacts/benchmarks/` |
| `test/Shared/Tests.Shared/` | `RepositoryFiles`: the repository root, its file system and project versions, for the tests that read this repository's own files: `AppHost.Tests`, `AppHost.Azure.Tests`, `AppHost.Testing.Tests`, `Architecture.Tests`, `Packages.Tests` and `Templates.Tests` |
| `test/Shared/AppHost.Tests.Shared/` | `Model`: an app host's model built without running it, in the repository template's app host directory, and what Aspire's publishers write from it, for `AppHost.Tests`, `AppHost.Azure.Tests` and `AppHost.Testing.Tests` |
| `test/Directory.Build.props` | Settings shared by test projects: xUnit v3, NSubstitute and its analyzers |
| `test/Shared/Directory.Build.props` | Settings shared by the libraries only tests use: the root's, without xUnit's runner |
| `Directory.Build.props` | Repository settings, including the version every package shares; imports `src/Build/build/*.props`, so this repository builds with what it publishes |
| `CHANGELOG.md` | What each release changed, per package, and what waits for the next under Unreleased; every package packs it |
| `Directory.Packages.props` | Every package version |
| `docs/map.md`, `docs/packages.md`, `docs/dependencies.md` | This map, the packages, and the dependency table `RepositoryArchitectureTests` reads |
| `docs/agents/` | Temporary copies of the shared agent rules, `packages.md` among them |
| `docs/decisions/` | Decision records: the question, the choice, the reason, and when to revisit it |
| `docs/documentation-style.md` | How a package's XML docs, README and description are written |
| `docs/releasing.md` | How package versions reach nuget.org and npmjs.com, and the one-time setup |
| `.github/workflows/` | `ci.yml` runs the finish commands on every pull request and push to `main`, then `check-templates.sh` against the packages they packed; `changelogs.yml` fails a pull request that changes a package without an entry for it in `CHANGELOG.md`; `release.yml` publishes every package at an unreleased version, and a GitHub Release of its notes, when a `release/*` tag is pushed |
| `.github/dependabot.yml` | Weekly updates of the SDK, packages and actions, here and in the repository template, and of the npm workspace |
| `angular/` | The npm workspace: `angular.json`, the tools' versions in `package.json`, and the lock file |
| `angular/projects/typescript-config/` | `@meadowlark-software/typescript-config`: the tsconfig, ESLint and Prettier settings that hold for any TypeScript project, which `angular-config` builds on; `test/` holds a spec that lints a project made in a temporary folder with them, which `npm run test:config` runs |
| `angular/projects/angular-config/` | `@meadowlark-software/angular-config`: the tsconfig, ESLint and Prettier settings `angular 1` names, and `messages.mjs`, the `meadowlark-messages` command that checks and changes a client's messages; `test/` holds its spec, which runs it in a client made in a temporary folder, as `npm run test:config` does |
| `angular/projects/schematics/` | `@meadowlark-software/schematics`: the `ng-new` schematic, whose `files/` are the client it makes, the `slice` schematic, which adds a slice's page to that client (`ng generate slice`), and `build.mjs`, which compiles them into `dist/schematics` and gives the client the workspace's versions |
| `angular/projects/angular/` | `@meadowlark-software/angular`: the clock and relative time, loads, polled and paged loads, page load states and debounced requests, problems and form errors, the session and its guard, stale-chunk reload, the address and storage helpers, page titles, theme, and table sorting with its sort header; `testing/` holds `FakeClock`, the problem answers for `HttpTestingController`, the DOM and key helpers and the axe check; `api/` holds the API reports |
| `scripts/` | `find-unreleased-packages.sh` and `find-unreleased-npm-packages.sh`, which find the packages whose version nuget.org or npmjs.com lacks; `write-release-notes.sh`, which makes a release's notes; `check-changelogs.sh`, which `changelogs.yml` runs; `mark-released.sh`, for the pull request after a release; `check-templates.sh`, which builds and tests what the templates create; `registry.sh`, `packages.sh` and `changelog.sh`, which the release scripts source to ask a registry for a version, read a package's ID and version, and read the changelog's Unreleased section |
| `assets/` | The packages' icon: `icon.svg`, Lucide's bird on an amber tile, and `icon.png`, rendered from it at 128×128; `THIRD-PARTY-NOTICES.md` at the root carries Lucide's license, and is packed with it |
| `notes/` | Feedback on the shared rules, to take back to `documents`, and `backlog.md`, the additions still to make |
