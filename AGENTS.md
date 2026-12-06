# Foundation

Shared .NET libraries, published as NuGet packages, and shared Angular libraries, published as npm packages, whose
behavior must be the same in every Meadowlark repository.
This repository is also where the shared agent rules are first tried out.

Read [`docs/agents/AGENTS.md`](docs/agents/AGENTS.md) and [`docs/agents/csharp.md`](docs/agents/csharp.md) before
changing anything; they bind here, with the project rules and overrides below. Read
[`docs/agents/commits.md`](docs/agents/commits.md) before committing, [`docs/agents/angular.md`](docs/agents/angular.md)
before changing anything under `angular/`, and
[`docs/agents/writing-rules.md`](docs/agents/writing-rules.md) before changing a rule. The files in `docs/agents/` are
temporary copies from the `documents` repository: change them there, never here.

When a shared rule is unclear, contradictory, missing or wrong for a library repository, add an entry to
[`notes/instruction-feedback.md`](notes/instruction-feedback.md) citing its ID, instead of working around it silently.

## Map

| Path | What it is |
| --- | --- |
| `src/Build/` | `Meadowlark.Foundation.Build`: build settings, analyzer severities and `BannedSymbols.txt`, shipped in `build/` |
| `src/Build.Analyzers/` | Meadowlark's own Roslyn analyzers, `MF0001` to `MF0009`; shipped inside the Build package, and run on this repository |
| `src/Hosting/` | Scheduled jobs, their board and the lock that runs each in one process, run-once jobs, step timings, and `AddHostingServices` |
| `src/Persistence.Postgres/` | EF Core contexts on Postgres, the migration job and its application role, Serializable retry, the advisory job lock, the outbox, keyset paging, the readiness check, data protection keys and sessions kept on the server |
| `src/Persistence.Postgres.Testing/` | `PostgresTestServer`: a Postgres container with a database per test |
| `src/Platform/` | `IFileSystem` and `IEnvironment`, their real implementations, `AddPlatformServices`, `Forward` and `FindAncestorContaining` |
| `src/Platform.Testing/` | `InMemoryFileSystem` and `InMemoryEnvironment` |
| `src/Architecture/` | Architecture checks that need a whole repository or a container, each returning what it inspected and its violations |
| `src/Architecture.Xunit/` | `ArchitectureAssert.PassesAsync` for xUnit v3 |
| `test/Build.Tests/` | Tests of the files the build package ships, read as embedded resources |
| `test/Build.Analyzers.Tests/` | Tests of each analyzer on C# snippets compiled in memory |
| `test/Hosting.Tests/` | Tests of the job hosts, the board and the step timer, on a fake clock |
| `test/Persistence.Postgres.Tests/` | Tests against a real Postgres, started once per run with Testcontainers |
| `test/Platform.Tests/` | Contract tests run against both file systems: the model for testing a seam and its double |
| `test/ServiceDefaults.Tests/` | Tests of the health server over loopback HTTP, and of hosts built with the defaults |
| `test/Web.Tests/` | Tests of each pipeline step on a loopback site, with a client build embedded in the assembly, and of the site itself |
| `src/ServiceDefaults/` | `AddServiceDefaults`: OpenTelemetry, service discovery and the health server on its own port |
| `src/Web/` | `AddWebDefaults` and the shared pipeline steps: forwarded headers, HSTS, cross-site guard, security headers, problem answers, cookie sign-in, rate limits, the client |
| `src/Web.Testing/` | `LoopbackSite`: a site on a loopback port of its own, whose logs are kept for assertions |
| `src/Templates/` | The `dotnet new` templates: `content/Repository/`, a whole service repository, and `content/Slice/`, a slice to add to one, which the repository template also uses for its first slice |
| `test/Templates.Tests/` | Tests that the templates use this repository's package versions, SDK and rules |
| `test/Packages.Tests/` | Tests that each package's `CHANGELOG.md` is well formed and agrees with its version |
| `test/Architecture.Tests/` | Tests of each check, and `RepositoryArchitectureTests`, which holds this repository to them |
| `test/Directory.Build.props` | Settings shared by test projects: xUnit v3, NSubstitute and its analyzers |
| `Directory.Build.props` | Repository settings; imports `src/Build/build/*.props`, so this repository builds with what it publishes |
| `Directory.Packages.props` | Every package version |
| `docs/agents/` | Temporary copies of the shared agent rules |
| `docs/releasing.md` | How package versions reach nuget.org and npmjs.com, and the one-time setup |
| `.github/workflows/` | `ci.yml` runs the finish commands on every pull request and push to `main`; `changelogs.yml` fails a pull request that changes a package without a changelog entry; `release.yml` publishes every unreleased package version, and a GitHub Release of their notes, when a `release/*` tag is pushed |
| `.github/dependabot.yml` | Weekly updates of the SDK, packages and actions, here and in the repository template, and of the npm workspace |
| `angular/` | The npm workspace: `angular.json`, the tools' versions in `package.json`, and the lock file |
| `angular/projects/angular-config/` | `@meadowlark-software/angular-config`: the tsconfig, ESLint and Prettier settings `angular 1` names |
| `angular/projects/schematics/` | `@meadowlark-software/schematics`: the `ng-new` schematic, whose `files/` are the client it makes, and `build.mjs`, which compiles it into `dist/schematics` and gives the client the workspace's versions |
| `angular/projects/angular/` | `@meadowlark-software/angular`: the clock, loads and paged loads, problems and form errors, the session and its guard, stale-chunk reload, page titles, theme and table sorting; `testing/` holds `FakeClock`, the problem answers for `HttpTestingController` and the axe check; `api/` holds the API reports |
| `scripts/` | `find-unreleased-packages.sh` and `find-unreleased-npm-packages.sh`, which find the packages whose version nuget.org or npmjs.com lacks; `write-package-notes.sh` and `write-release-notes.sh`, which make a release's notes; `check-changelogs.sh`, which `changelogs.yml` runs; `mark-released.sh`, for the pull request after a release; `check-templates.sh`, which builds and tests what the templates create |
| `assets/` | The packages' icon: `icon.svg`, Lucide's bird on an amber tile, and `icon.png`, rendered from it at 128×128; `THIRD-PARTY-NOTICES.md` at the root carries Lucide's license, and is packed with it |
| `notes/` | Feedback on the shared rules, to take back to `documents`, and `backlog.md`, the additions still to make |

## Packages

| Package | Purpose |
| --- | --- |
| `Meadowlark.Foundation.Build` | Enforcement for `csharp 1`, `6a`, `7`, `8`'s names, `9`'s positional records, `10`, `12`'s static state, `13`, `14`, `16`, `17`, `18`, `20` and `21`, and `AGENTS 9` and `13`, in a consuming repository |
| `Meadowlark.Foundation.Hosting` | Background work for a generic host: scheduled jobs, run in one process at a time, run-once jobs and step timings |
| `Meadowlark.Foundation.Persistence.Postgres` | EF Core on Postgres: context registration, a migration job that keeps a least-privilege role in step, Serializable retry, a job lock, a transactional outbox, keyset paging, a readiness check, shared data protection keys and sessions kept on the server |
| `Meadowlark.Foundation.Persistence.Postgres.Testing` | A Postgres container for tests, with an empty database per test; used only by tests |
| `Meadowlark.Foundation.Platform` | The seams `csharp 16` requires: `IFileSystem` and `IEnvironment` |
| `Meadowlark.Foundation.Platform.Testing` | In-memory doubles of those seams; used only by tests |
| `Meadowlark.Foundation.ServiceDefaults` | What every service shares: telemetry, service discovery and health probes on their own port |
| `Meadowlark.Foundation.Web` | What every web API that serves its own client shares: trusted proxies, HTTPS only, a cross-site guard, security headers, problem details, sign-in by a session cookie, rate limits and the client's files |
| `Meadowlark.Foundation.Web.Testing` | A loopback site for tests of a service's pipeline over real HTTP, with its logs kept; used only by tests |
| `Meadowlark.Foundation.Architecture` | The checks `csharp 4` and `5` name, and the solution check; used only by tests |
| `Meadowlark.Foundation.Architecture.Xunit` | xUnit v3 assertions for those checks; used only by tests |
| `Meadowlark.Foundation.Templates` | `dotnet new meadowlark`, a service repository with these packages, `AGENTS.md` and the finish commands in place, and `dotnet new meadowlark-slice` |

| `@meadowlark-software/angular-config` | Enforcement for `angular 1`, `2`, `7`, `8`, `10` and `13` in a consuming client |
| `@meadowlark-software/angular` | What every Angular client shares: the clock `angular 13` names, loads and paged loads as signals, server errors on form fields, a sign-in guard, a reload after a deploy, page titles, the theme and table sorting; and for its tests, a fake clock, fake problem answers and an accessibility check |
| `@meadowlark-software/schematics` | `ng new --collection @meadowlark-software/schematics`: the Angular client of a repository made by `dotnet new meadowlark`, with the shared packages, its first slice's page and the finish commands in place |

Packages are MIT licensed and published to nuget.org and npmjs.com; see [`docs/releasing.md`](docs/releasing.md). Each
project under `src/` except `Build.Analyzers`, which ships inside the Build package, is a package and needs a
`README.md` and a `CHANGELOG.md` beside it, which are packed, and `PublicAPI.Shipped.txt` and
`PublicAPI.Unshipped.txt`, which PublicApiAnalyzers checks against the package's public surface.
`@meadowlark-software/angular` declares its surface the same way, in the API Extractor reports under
`angular/projects/angular/api/`. Each npm package under `angular/projects/` has a `README.md` and a `CHANGELOG.md` too.

A consumer adds `<PackageReference Include="Meadowlark.Foundation.Build" />` in its root `Directory.Build.props`, so
every project references it directly; its `build/` files apply only to direct references. A package used only by
tests sets `<IsTestSupportProject>true</IsTestSupportProject>`, so the analyzers for rules that do not apply to tests
skip it.

## Dependencies

| Project | May reference |
| --- | --- |
| `Architecture` | `Platform` |
| `Architecture.Xunit` | `Architecture`; the `xunit.v3.assert` package |
| `Build` | `Build.Analyzers`, packed as an analyzer; the `Microsoft.CodeAnalysis.BannedApiAnalyzers` package, passed on to consumers |
| `Build.Analyzers` | No project; the `Microsoft.CodeAnalysis.CSharp` package |
| `Hosting` | No project and no package |
| `Persistence.Postgres` | `Hosting`; the ASP.NET Core framework; the `Npgsql.EntityFrameworkCore.PostgreSQL` and `EFCore.NamingConventions` packages |
| `Persistence.Postgres.Testing` | No project; the `Npgsql` and `Testcontainers.PostgreSql` packages |
| `Platform` | No project and no package |
| `Platform.Testing` | `Platform` |
| `ServiceDefaults` | No project; the ASP.NET Core framework, `Microsoft.Extensions.ServiceDiscovery` and the `OpenTelemetry` exporter, hosting and instrumentation packages |
| `Web` | No project; the ASP.NET Core framework |
| `Web.Testing` | No project; the ASP.NET Core framework and the `Microsoft.Extensions.Diagnostics.Testing` package |
| `Templates` | No project and no package; the projects under `content/` belong to the repositories it creates, not to this one |
| `Architecture.Tests` | `Architecture`, `Architecture.Xunit`, `Hosting`, `Persistence.Postgres`, `Platform.Testing`; the ASP.NET Core framework |
| `Build.Analyzers.Tests` | `Build.Analyzers`; the `Microsoft.CodeAnalysis.CSharp` package |
| `Build.Tests` | No project; it embeds `src/Build/build/*` instead |
| `Hosting.Tests` | `Hosting` |
| `Persistence.Postgres.Tests` | `Persistence.Postgres`, `Persistence.Postgres.Testing`, `Web`, `Web.Testing`; the ASP.NET Core framework |
| `Platform.Tests` | `Platform`, `Platform.Testing` |
| `ServiceDefaults.Tests` | `ServiceDefaults` |
| `Packages.Tests` | `Platform` |
| `Templates.Tests` | `Platform` |
| `Web.Tests` | `Web`, `Web.Testing` |

`RepositoryArchitectureTests` enforces this table. Every project also runs `Build.Analyzers` as an analyzer, through
`Directory.Build.props`, as consumers run it from the Build package; the table does not list that. The npm packages are
not in it: `@meadowlark-software/angular-config` has no dependencies of its own, only the tools it configures as peers,
and `@meadowlark-software/angular` has only Angular, RxJS and `tslib`, and `axe-core` as an optional peer for its
`testing` entry point, and `@meadowlark-software/schematics` has only `@angular-devkit/core` and
`@angular-devkit/schematics`.

## Finish commands

```bash
dotnet build
dotnet test
dotnet pack -o artifacts
```

In `angular/`:

```bash
npm ci
npm run check
```

Then, from the root:

```bash
scripts/check-templates.sh
scripts/check-changelogs.sh origin/main
```

`dotnet build` must report zero warnings. `dotnet pack` checks that each package still packs, that a released
package's breaking changes match its version, and that a package still at its released version matches that release.
`npm run check` lints, checks formatting, runs the tests, builds the library and the schematics, packs the npm packages
into `artifacts/`, and fails when `@meadowlark-software/angular`'s public API differs from its reports in `api/`;
`npm run api:update` rewrites them, and the change shows in review.
`scripts/check-templates.sh` makes a repository with the templates and its client with the schematics, checks both, then
adds a second slice and checks them again, all against the packages in `artifacts/`, and last packs a small library
with the Build package to check that comparison with a release; it needs Docker or Podman.

## Project rules

1. **Each package's version is set in its own project file or `package.json`, and a change that can fail a consumer's build or change
   its behavior raises it: the minor version before 1.0, the major after.**
   For `Build`, a new banned symbol or a stricter severity is such a change. Proposed for the shared set.
   **Enforced by.** `dotnet pack`, for a NuGet package still at its released version, whose dependencies and build
   files must match that release's.

2. **Analyzer severities and build settings are set only in `src/Build/build/`, never in `Directory.Build.props`, a
   project file or `.editorconfig`.**
   **Why.** This repository must build under exactly the settings it publishes.

3. **A package is released only by pushing a tag `release/<name>` on a commit of `main`, which releases every package
   whose version is not yet published, never by `dotnet nuget push` or `npm publish` from a machine.**
   Exception: the first version of a new package ID, if nuget.org refuses it from the workflow, and of a new npm
   package, since npm sets up Trusted Publishing only for a package that exists ([`docs/releasing.md`](docs/releasing.md)).
   Proposed for the shared set.
   **Enforced by.** `release.yml`, which rejects a tag on a commit that is not on `main` and publishes only versions
   nuget.org or npmjs.com lacks; for a released NuGet package, `dotnet pack`, which compares it with
   `PackageValidationBaselineVersion`.

4. **A change to what a package ships adds an entry under `## Unreleased` in that package's `CHANGELOG.md`, starting
   with `**Added**`, `**Changed**`, `**Fixed**`, `**Removed**` or `**Upgrading**`, and a breaking change adds an
   `**Upgrading**` entry saying what a consumer changes.**
   A change a consumer cannot notice, such as a refactor, needs no entry: label its pull request "no changelog". A
   package with Unreleased entries is past its released version, so an entry also needs the version raised.
   Proposed for the shared set.
   **Why.** The entries become the release's notes and the package's release notes, so an upgrade is a read, not a
   search.
   **Enforced by.** `changelogs.yml` (`scripts/check-changelogs.sh`), for an entry; `ChangelogTests`, for its form and
   the version.

## Overrides

- Differs from `csharp 1`: this repository imports the build package's files from `src/Build/build/` instead of
  referencing `Meadowlark.Foundation.Build`, because the package is built here.
- Differs from `angular 1`: the workspace takes its settings from `angular/projects/angular-config/` instead of the
  published package, for the same reason.
- Differs from `angular 3`, `4` and `10`: they are about an app's folders, its API and its own words. A library has
  no `core/`, `shared/` or features, calls no API, and shows no text, so the app words everything it shows.

## Existing code not to copy

None.
