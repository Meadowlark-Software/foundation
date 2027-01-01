# Map

What each folder of this repository holds.

| Path | What it is |
| --- | --- |
| `src/AppHost/` | What a service's Aspire app host shares: `AddServiceDatabase` and `WithServiceDatabase`, for Postgres with its migration job and application role; `WithHealthProbes`; `WithClient`; `WithCertificateDataProtection`; `PublishAsComposeJob`; `WithComposeMemoryLimit`; `WithComposeSetting`; `WithPackStep`, which packs a version for a server that several sites share; `AddCaddyProxy`, or `AddSharedCaddyProxy` and `AddCaddySite` for several sites on a server; and `ServiceDatabaseConventions` and `PublishTarget`, which `AppHost.Azure` follows |
| `src/AppHost.Testing/` | `ProjectHost`, which builds a service's host in a test with the environment that the app host's model gives it |
| `src/AppHost.Azure/` | What an app host adds to publish to Azure Container Apps: `AddAzureServiceDatabase` and its `WithServiceDatabase`, for a flexible server, its vault, and a migration job that `aspire deploy` runs before the services; `PublishBehindContainerAppsIngress`; `WithKeyVaultDataProtection`; `WithAzureAllowedHosts`; and `WithLogAnalyticsLimits`, `WithLowestCost`, and `WithFloodShutOff`, which limit cost |
| `src/Build/` | Build settings, analyzer severities, and `BannedSymbols.txt`, shipped in `build/` |
| `src/Build.Analyzers/` | Meadowlark's Roslyn analyzers, `MF0001` to `MF0015`; shipped in the Build package, and run on this repository |
| `src/Build.CodeFixes/` | Code fixes for those analyzers; shipped in the Build package. A separate project because they need `Microsoft.CodeAnalysis.Workspaces`, which the compiler does not load |
| `src/Commands/` | `CommandRunner`, which runs a command-line tool made of `ICommandDefinition`s, with `Arguments` and `StandardExitCodes` |
| `src/DataProtection/` | Data protection keys in a store that another package provides: `SharedDataProtection`, from code or the `DataProtection` section; the `Certificate` way; the services' read-only key ring; and `IDataProtectionKeyStock`, which stores a year of keys ahead and copies them once from a previous store |
| `src/DataProtection.Azure/` | `AzureKeyVaultProtection`: the `AzureKeyVault` way of encrypting the keys, from `DataProtection:KeyVaultKeyId` and `ManagedIdentityClientId` |
| `src/FileFormats/` | `FileFormat`, which reads a versioned, handwritten JSON file and reports every error in it, and `FormatPolicy`, the versions of a file that a build reads |
| `src/Hosting/` | What every host shares: `AddSettings`, `SettingsReader`, `SettingsCheck`, `AddLocalSettings`, `PersonKey`, and `ApiDocumentBuild` |
| `src/Http/` | `AddSourceClient`, which registers a typed client for a third-party source with a `User-Agent`, retries, an attempt timeout, and a maximum response size, and `SourceClientOptions` |
| `src/Jobs/` | Scheduled jobs, their board, and the lock that runs each in one process; run-once jobs; step timings; and `AddJobsServices` |
| `src/Persistence.Postgres/` | EF Core contexts on Postgres, the migration job and its application role, Serializable retries, the advisory job lock, the outbox, keyset paging, the readiness check, data protection keys, and sessions kept on the server |
| `src/Persistence.Postgres.Testing/` | `PostgresTestServer`, a Postgres container with a database per test; `PostgresServerFixture`, the xUnit assembly fixture that holds one; `TestDatabase<TContext>`, the base of a context's database for one test; and `MigratedDatabase`, one the service's migration job migrated |
| `src/Platform/` | `IFileSystem`, with its parts `IFileManipulation` and `IDirectoryManipulation`, `IEnvironment`, and `IConsole`, with their implementations; `AddPlatformServices`; `JsonDefaults`; `Page` and `PageRequest`; `Forward`; and `FindAncestorContaining` |
| `src/Platform.Testing/` | `InMemoryFileSystem`, `InMemoryEnvironment`, `InMemoryConsole`, `RecordedResponses`, and `RepositoryRoot` |
| `src/Processes/` | Interfaces for reading another process's memory and sending it input, with byte patterns, chunked scans, and region searches at the root; `Input/` holds the pointer, the keyboard, and `ChordedInput` |
| `src/Processes.Windows/` | Those interfaces on Windows: the reader and `AddWindowsProcessServices` at the root. `Input/`, the only part that can change a process, holds `SendInput/`, `PostMessage/`, `Cursor/`, `Patch/`, which replaces functions in the target, and `AddWindowsInputServices` |
| `src/Architecture/` | Architecture checks that need a whole repository or a container. Each returns what it inspected and the violations it found, and `ArchitectureAssert` fails a test on them |
| `test/AppHost.Tests/` | Tests of the app host model, built without running it, and of the files that Aspire's Container Apps and Compose publishers write from it. They run in the repository template's app host directory, so the projects the model adds are the template's; the client is in `TestClient/` |
| `test/AppHost.Testing.Tests/` | Tests of `ProjectHost`, on entry points in `TestHosts` written like a service's `Program` |
| `test/AppHost.Azure.Tests/` | Tests of the model that `AppHost.Azure` builds, both run and published, of the files that Aspire's Container Apps publisher writes from it, of its deploy steps, and of how it runs the migration job; they use `Model` from `AppHost.Tests.Shared` |
| `test/Build.Tests/` | Tests of the files that the Build package ships, read as embedded resources |
| `test/Build.Analyzers.Tests/` | Tests of each analyzer on C# snippets compiled in memory, and of each code fix in an in-memory workspace; CI's `windows` job runs them too |
| `test/Commands.Tests/` | Tests of which command runs, with which services, and of the exit codes |
| `test/DataProtection.Tests/` | Tests of the key stock, the copy, the shared application name, and the `DataProtection` section, with in-memory keys and a fake clock |
| `test/DataProtection.Azure.Tests/` | Tests of the `AzureKeyVault` way's settings, encryptor, and credential, without connecting to a vault |
| `test/FileFormats.Tests/` | Tests of why a file is refused, and of the versions a format reads |
| `test/Hosting.Tests/` | Tests of the settings, the local settings file, the person's key, and the document build |
| `test/Http.Tests/` | Tests of what a source client sends, retries, stops retrying, and refuses to read, with recorded responses and a fake clock |
| `test/Jobs.Tests/` | Tests of the job hosts, the board, and the step timer, with a fake clock |
| `test/Persistence.Postgres.Tests/` | Tests against a real Postgres, which Testcontainers starts once per run |
| `test/Platform.Tests/` | Contract tests that run against both file systems. Follow them to test a seam and its double |
| `test/Processes.Tests/` | Tests of the patterns, scans, and searches over in-memory arrays, and of held modifier keys |
| `test/Processes.Windows.Tests/` | Tests that patch and read their own process and a child, so they run only on Windows, in CI's `windows` job; the registration check; and `WritePathTests`, which keeps code that can change a process inside `Input/` |
| `test/ServiceDefaults.Tests/` | Tests of the health server over loopback HTTP, and of hosts built with the defaults |
| `test/Web.SignIn.Native/` | An app that uses Web, Web.SignIn, and Jobs with a fake provider, and checks its own answers. `scripts/check-native.sh` runs it on the .NET runtime and with native AOT |
| `test/Web.SignIn.Tests/` | Tests of sign-in through a fake OpenID Connect provider, of its settings, and of sign-in by name in development |
| `test/Web.Tests/` | Tests of each pipeline step on a loopback site, with a client build embedded in the assembly, and of the loopback and API sites themselves |
| `src/ServiceDefaults/` | `AddServiceDefaults`: OpenTelemetry, service discovery, and the health server on its own port |
| `src/Web/` | `AddWebDefaults`, `UseWebDefaults`, and the pipeline steps it adds in order: forwarded headers, HSTS, the cross-site guard, security headers and the API's `Cache-Control`, problem answers and the 503 for an unavailable backend, cookie sign-in, rate limits, and the client. Also the OpenAPI document's transformers, and `OkOrBadCursor`, which answers with a page. `Sessions/` holds a signed-in person's session: its settings, endpoints, roles, checks, and details, and signing out everywhere |
| `src/Web.SignIn/` | `AddOpenIdSignIn`: sign-in through an OpenID Connect provider, or by name in development, mapped under the session as an `ISessionSignIn` |
| `src/Web.Testing/` | `LoopbackSite`, a site on its own loopback port that keeps its logs for assertions; `ApiSite`, which runs endpoints behind `UseWebDefaults` with a test sign-in; `LoopbackCookies`, which keeps a site's Secure cookies over loopback HTTP; and `KeptOpenApiDocument`, which compares the served OpenAPI document with the kept one |
| `src/Templates/` | The `dotnet new` templates: `content/Repository/`, a service repository, and `content/Slice/`, a slice to add to one, which is also the repository template's first slice |
| `test/Templates.Tests/` | Tests that the templates use this repository's package versions, SDK, and rules |
| `test/Packages.Tests/` | Tests that every package has the shared version, and that `CHANGELOG.md` is well formed and agrees with it |
| `test/Architecture.Tests/` | Tests of each check, and `RepositoryArchitectureTests`, which runs the checks on this repository |
| `experiments/` | Projects for experimenting and learning, which are not packages; [`experiments/README.md`](../experiments/README.md) says which rules they may relax. `Directory.Build.props` makes each `.Tests` project an xUnit v3 test |
| `experiments/Actors/` | Typed actors, in one process or shared among several: the runtime in `Actors/`, the source generator that writes each actor's `Receive`, its messages' methods and their JSON in `Actors.Generators/`, the NATS transport, durable commands, saved states and events in `Actors.Nats/`, a test kit that restarts actors and repeats their messages in `Actors.Testing/`, what runs them in a web app in `Actors.Web/`, a sample in `Actors.Sample/`, an order system in `Actors.Shop/`, a household's grocery list and meal plan in `Actors.Groceries/`, what packs it for a server in `Actors.Groceries.AppHost/`, and their tests |
| `benchmarks/Processes.Benchmarks/` | Benchmarks of the pattern matcher and of each memory search against a plain loop. `dotnet test` only builds them; from the root, `dotnet run -c Release --project benchmarks/Processes.Benchmarks -- --filter "*"` runs them all and leaves its reports in `artifacts/benchmarks/` |
| `test/Shared/Tests.Shared/` | `RepositoryFiles`: the repository root, its file system, and project versions, for tests that read this repository's files: `AppHost.Tests`, `AppHost.Azure.Tests`, `AppHost.Testing.Tests`, `Architecture.Tests`, `Packages.Tests`, and `Templates.Tests` |
| `test/Shared/AppHost.Tests.Shared/` | `Model`: an app host's model, built without running it in the repository template's app host directory, and what Aspire's publishers write from it, for `AppHost.Tests`, `AppHost.Azure.Tests`, and `AppHost.Testing.Tests` |
| `test/Directory.Build.props` | Settings that test projects share: xUnit v3, NSubstitute, and its analyzers |
| `test/Shared/Directory.Build.props` | Settings for the libraries that only tests use: the root's, without xUnit's runner |
| `Directory.Build.props` | Repository settings, including the version that every package shares. Imports `src/Build/build/*.props`, so that this repository builds with the settings it publishes |
| `CHANGELOG.md` | What each release changed in each package, and what the next one changes, under Unreleased; every package packs it |
| `Directory.Packages.props` | Every package version |
| `docs/map.md`, `docs/packages.md`, `docs/dependencies.md` | This map, the packages, and the dependency table that `RepositoryArchitectureTests` reads |
| `docs/agents/` | Temporary copies of the shared agent rules, `packages.md` among them |
| `docs/decisions/` | Decision records: the question, the choice, the reason, and when to revisit it |
| `docs/documentation-style.md` | How this repository's XML docs, messages, comments, READMEs, and descriptions are written |
| `docs/releasing.md` | How package versions reach nuget.org and npmjs.com, and the one-time setup |
| `.github/workflows/` | `ci.yml` runs the finish commands on every pull request and push to `main`, then `check-templates.sh` against the packages they packed. `changelogs.yml` fails a pull request that changes a package without an entry in `CHANGELOG.md`. `release.yml` runs when a `release/*` tag is pushed, and publishes every package at an unreleased version and a GitHub Release with its notes |
| `actions/deploy-site/` | The GitHub action with which an app's repository deploys it to a server that several sites share: `pack.sh` runs the app host's pack step, and `send.sh` sends the version over SSH |
| `.github/dependabot.yml` | Weekly updates of the SDK, packages, and actions, here and in the repository template, and of the npm workspace |
| `angular/` | The npm workspace: `angular.json`, the tools' versions in `package.json`, and the lock file |
| `angular/projects/typescript-config/` | `@meadowlark-software/typescript-config`: the tsconfig, ESLint, and Prettier settings for any TypeScript project, which `angular-config` extends. `test/` holds a spec that lints a project in a temporary folder with them; `npm run test:config` runs it |
| `angular/projects/angular-config/` | `@meadowlark-software/angular-config`: the tsconfig, ESLint, and Prettier settings that `angular 1` names, and `messages.mjs`, the `meadowlark-messages` command, which checks and changes a client's messages. `test/` holds its spec, which runs the command in a client in a temporary folder; `npm run test:config` runs it |
| `angular/projects/schematics/` | `@meadowlark-software/schematics`: the `ng-new` schematic, whose `files/` are the client it creates; the `slice` schematic, which adds a slice's page to that client (`ng generate slice`); and `build.mjs`, which compiles them into `dist/schematics` and gives the client the workspace's versions |
| `angular/projects/angular/` | `@meadowlark-software/angular`: the clock and relative time; loads, polled and paged loads, page load states, and debounced requests; problems and form errors; the session and its guard; stale-chunk reload; address and storage helpers; page titles; the theme; and table sorting with its sort header. `testing/` holds `FakeClock`, the problem answers for `HttpTestingController`, the DOM and key helpers, and the accessibility check. `api/` holds the API reports |
| `scripts/` | `find-unreleased-packages.sh` and `find-unreleased-npm-packages.sh`, which find the packages whose version nuget.org or npmjs.com lacks; `write-release-notes.sh`, which writes a release's notes; `check-changelogs.sh`, which `changelogs.yml` runs; `mark-released.sh`, for the pull request after a release; `check-native.sh`, which checks the web packages with native AOT; and `check-templates.sh`, which builds and tests what the templates create. The release scripts source `registry.sh`, to ask a registry for a version; `packages.sh`, to read a package's ID and version; and `changelog.sh`, to read the Unreleased section |
| `assets/` | The packages' icon: `icon.svg`, Lucide's bird on an amber tile, and `icon.png`, rendered from it at 128×128. `THIRD-PARTY-NOTICES.md`, at the root, holds Lucide's license and is packed with the icon |
| `notes/` | Feedback on the shared rules, to take back to `documents`, and `backlog.md`, the planned additions |
