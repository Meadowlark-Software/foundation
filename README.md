# Foundation

The shared libraries behind Meadowlark Software's own applications: .NET packages on nuget.org and Angular packages on
npmjs.com. Every Meadowlark repository takes them from here, so things like build settings, background jobs, Postgres
access and web security behave the same everywhere.

This is a personal project, public so the code and the way it is made can be seen. The packages are published so the
other repositories can install them like any other dependency, not in search of users. You are welcome to read, copy or
use anything here under the MIT licence, but expect no support, and expect breaking changes while versions are below 1.0.

## Packages

### .NET

| Package | What it is |
| --- | --- |
| [`Meadowlark.Foundation.Build`](src/Build/README.md) | Build settings, analyzer severities and banned APIs, applied to every project of a repository |
| [`Meadowlark.Foundation.Platform`](src/Platform/README.md) | `IFileSystem` and `IEnvironment`, so code never touches the disk or the process directly |
| [`Meadowlark.Foundation.Platform.Testing`](src/Platform.Testing/README.md) | In-memory versions of those, and recorded HTTP responses, for tests |
| [`Meadowlark.Foundation.FileFormats`](src/FileFormats/README.md) | Versioned JSON files a person writes, read strictly, with everything wrong reported at once |
| [`Meadowlark.Foundation.Hosting`](src/Hosting/README.md) | Settings read strictly and checked as the host starts, and the key a signed-in person is known by |
| [`Meadowlark.Foundation.Http`](src/Http/README.md) | Typed HTTP clients for third-party sources, with a contact in the `User-Agent`, careful retries and timeouts |
| [`Meadowlark.Foundation.Jobs`](src/Jobs/README.md) | Scheduled jobs and their status board, run in one process at a time, run-once jobs and step timings |
| [`Meadowlark.Foundation.ServiceDefaults`](src/ServiceDefaults/README.md) | OpenTelemetry, service discovery and health probes on a port of their own |
| [`Meadowlark.Foundation.Web`](src/Web/README.md) | Trusted proxies, HTTPS only, a cross-site request guard, security headers, problem details, cookie sign-in, rate limits and serving a client app |
| [`Meadowlark.Foundation.Web.SignIn`](src/Web.SignIn/README.md) | Sign-in through an OpenID Connect provider into Web's session cookie |
| [`Meadowlark.Foundation.Web.Testing`](src/Web.Testing/README.md) | A loopback site for tests of a service's pipeline, with its logs kept for assertions |
| [`Meadowlark.Foundation.AppHost`](src/AppHost/README.md) | What a service's Aspire app host shares: Postgres with its migration job and least-privilege role, health probes, and what Container Apps and Docker Compose need |
| [`Meadowlark.Foundation.AppHost.Azure`](src/AppHost.Azure/README.md) | What an app host adds to publish to Azure: the service database on a flexible server, a Key Vault key for data protection, and the service's allowed hosts |
| [`Meadowlark.Foundation.DataProtection`](src/DataProtection/README.md) | Data protection keys that one process stores a year ahead and every other only reads, encrypted as configuration says |
| [`Meadowlark.Foundation.DataProtection.Azure`](src/DataProtection.Azure/README.md) | The `AzureKeyVault` way of encrypting those keys, with a key in Azure Key Vault |
| [`Meadowlark.Foundation.Persistence.Postgres`](src/Persistence.Postgres/README.md) | EF Core on Postgres, a migration job with a least-privilege role, retried Serializable work, a job lock, a transactional outbox, keyset paging, a readiness check and shared data protection keys |
| [`Meadowlark.Foundation.Persistence.Postgres.Testing`](src/Persistence.Postgres.Testing/README.md) | A Postgres container for tests, with a database per test and an EF context's test database |
| [`Meadowlark.Foundation.Commands`](src/Commands/README.md) | Command-line tools whose commands each register their own services |
| [`Meadowlark.Foundation.Processes`](src/Processes/README.md) | Interfaces for reading another process's memory and sending it input, with pattern scans and region searches |
| [`Meadowlark.Foundation.Processes.Windows`](src/Processes.Windows/README.md) | Those interfaces on Windows: a memory reader, windows, and injected, posted or patched input |
| [`Meadowlark.Foundation.Architecture`](src/Architecture/README.md) | Checks that a codebase follows its architecture rules, for use in tests |
| [`Meadowlark.Foundation.Architecture.Xunit`](src/Architecture.Xunit/README.md) | xUnit assertions for those checks |
| [`Meadowlark.Foundation.Templates`](src/Templates/README.md) | `dotnet new` templates for a whole service repository and for a slice in one, with these packages, `AGENTS.md` and the finish commands in place |

### Angular

| Package | What it is |
| --- | --- |
| [`@meadowlark-software/typescript-config`](angular/projects/typescript-config/README.md) | The TypeScript, ESLint and Prettier settings of any TypeScript project |
| [`@meadowlark-software/angular-config`](angular/projects/angular-config/README.md) | The TypeScript, ESLint and Prettier settings every client builds with |
| [`@meadowlark-software/angular`](angular/projects/angular/README.md) | A clock, loads and paged loads as signals, problem details and server errors on form fields, a sign-in guard, a reload after a deploy, page titles, the theme and table sorting, and test helpers: a fake clock, fake problem answers and an accessibility check |
| [`@meadowlark-software/schematics`](angular/projects/schematics/README.md) | `ng new --collection @meadowlark-software/schematics`, the Angular client of a repository made by the templates |

## How it is made

Most of the code here is written by AI coding agents, working to written rules and reviewed before it is merged:

- [`AGENTS.md`](AGENTS.md) gives the repository's own rules, and links [`docs/map.md`](docs/map.md),
  [`docs/packages.md`](docs/packages.md) and [`docs/dependencies.md`](docs/dependencies.md).
- [`docs/agents/`](docs/agents/) holds the rules shared by every Meadowlark repository, for C# and for Angular. This
  repository is where they are tried first.
- [`notes/instruction-feedback.md`](notes/instruction-feedback.md) collects where a shared rule turns out unclear,
  contradictory or wrong here, until the shared rules are changed to match.

The rules are enforced by the build wherever they can be: analyzers, banned APIs and public API files for .NET, lint
settings for Angular, and architecture tests that hold this repository to the checks it publishes.

## Building

You need the .NET SDK named in [`global.json`](global.json), Node.js 24 or later, and Docker or Podman for the Postgres
tests.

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

Then, from the root, `scripts/check-templates.sh` makes a repository and its client with the templates and checks
them against the packages just packed.

Releases go out from GitHub Actions when a tag is pushed; see [`docs/releasing.md`](docs/releasing.md).

## Licence

[MIT](LICENSE).
