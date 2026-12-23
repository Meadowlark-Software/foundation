# Foundation

The shared libraries behind Meadowlark Software's applications: .NET packages on nuget.org and Angular packages on
npmjs.com. Every Meadowlark repository uses them, so build settings, background jobs, Postgres access, and web security
behave the same everywhere.

This is a personal project. It is public so that others can see the code and how it is made, and the packages are
published so that Meadowlark's repositories can install them. You are welcome to read, copy, or use anything here under
the MIT license, but expect no support, and expect breaking changes before version 1.0.

## Packages

### .NET

| Package | What it is |
| --- | --- |
| [`Meadowlark.Foundation.Build`](src/Build/README.md) | Build settings, analyzer severities, and banned APIs for every project in a repository |
| [`Meadowlark.Foundation.Platform`](src/Platform/README.md) | `IFileSystem`, `IEnvironment`, and `IConsole`, so that code never uses the disk, the process, or the console directly |
| [`Meadowlark.Foundation.Platform.Testing`](src/Platform.Testing/README.md) | In-memory versions of those interfaces, and recorded HTTP responses, for tests |
| [`Meadowlark.Foundation.FileFormats`](src/FileFormats/README.md) | Strict reading of versioned, handwritten JSON files that reports every error at once |
| [`Meadowlark.Foundation.Hosting`](src/Hosting/README.md) | Settings read strictly and checked at startup, and the key that identifies a signed-in person |
| [`Meadowlark.Foundation.Http`](src/Http/README.md) | Typed HTTP clients for third-party sources, with a contact in the `User-Agent`, bounded retries, and timeouts |
| [`Meadowlark.Foundation.Jobs`](src/Jobs/README.md) | Scheduled jobs that run in one process at a time, with a status board, run-once jobs, and step timings |
| [`Meadowlark.Foundation.ServiceDefaults`](src/ServiceDefaults/README.md) | OpenTelemetry, service discovery, and health probes on a separate port |
| [`Meadowlark.Foundation.Web`](src/Web/README.md) | Secure defaults for a web API: trusted proxies, HSTS, a cross-site request guard, security headers, problem details, cookie sign-in, rate limits, and client files |
| [`Meadowlark.Foundation.Web.SignIn`](src/Web.SignIn/README.md) | Sign-in through an OpenID Connect provider into Web's session cookie |
| [`Meadowlark.Foundation.Web.Testing`](src/Web.Testing/README.md) | A loopback site for testing a service's pipeline, with its logs kept for assertions |
| [`Meadowlark.Foundation.AppHost`](src/AppHost/README.md) | Aspire app host extensions: Postgres with a migration job and least-privilege role, health probes, and settings for Container Apps and Docker Compose |
| [`Meadowlark.Foundation.AppHost.Azure`](src/AppHost.Azure/README.md) | Publishing an app host to Azure: the service database on a flexible server, a Key Vault key for data protection, and the allowed hosts |
| [`Meadowlark.Foundation.DataProtection`](src/DataProtection/README.md) | Data protection keys that one process stores a year ahead and every other process only reads |
| [`Meadowlark.Foundation.DataProtection.Azure`](src/DataProtection.Azure/README.md) | Encryption of those keys with a key in Azure Key Vault |
| [`Meadowlark.Foundation.Persistence.Postgres`](src/Persistence.Postgres/README.md) | EF Core on Postgres: a migration job with a least-privilege role, Serializable retries, a job lock, a transactional outbox, keyset paging, a readiness check, and shared data protection keys |
| [`Meadowlark.Foundation.Persistence.Postgres.Testing`](src/Persistence.Postgres.Testing/README.md) | A Postgres container for tests, with a database per test, and a context's test database set up by the service's own registration |
| [`Meadowlark.Foundation.Commands`](src/Commands/README.md) | Command-line tools whose commands each register their own services |
| [`Meadowlark.Foundation.Processes`](src/Processes/README.md) | Interfaces for reading another process's memory and sending it input, with pattern scans and region searches |
| [`Meadowlark.Foundation.Processes.Windows`](src/Processes.Windows/README.md) | Those interfaces on Windows: a memory reader, windows, and injected, posted, or patched input |
| [`Meadowlark.Foundation.Architecture`](src/Architecture/README.md) | Checks, for use in tests, that a codebase follows its architecture rules |
| [`Meadowlark.Foundation.Templates`](src/Templates/README.md) | `dotnet new` templates for a service repository and for a slice of one |

### Angular

| Package | What it is |
| --- | --- |
| [`@meadowlark-software/typescript-config`](angular/projects/typescript-config/README.md) | TypeScript, ESLint, and Prettier settings for any TypeScript project |
| [`@meadowlark-software/angular-config`](angular/projects/angular-config/README.md) | TypeScript, ESLint, and Prettier settings for an Angular client |
| [`@meadowlark-software/angular`](angular/projects/angular/README.md) | A clock, loads and paged loads as signals, problem details, server errors on form fields, a sign-in guard, a reload after a deploy, page titles, the theme, and table sorting, with test helpers |
| [`@meadowlark-software/schematics`](angular/projects/schematics/README.md) | `ng new --collection @meadowlark-software/schematics`, which creates the Angular client of a repository made from the templates |

[`docs/finding.md`](docs/finding.md) lists what to use instead of writing it yourself.

## How it is made

AI coding agents write most of the code here. They follow written rules, and their work is reviewed before it is merged:

- [`AGENTS.md`](AGENTS.md) holds this repository's rules, and links to [`docs/map.md`](docs/map.md),
  [`docs/packages.md`](docs/packages.md), and [`docs/dependencies.md`](docs/dependencies.md).
- [`docs/agents/`](docs/agents/) holds the C# and Angular rules that every Meadowlark repository shares. They are
  tried out here first.
- [`notes/instruction-feedback.md`](notes/instruction-feedback.md) records the shared rules found to be unclear,
  contradictory, or wrong here, until they are corrected.

The build enforces the rules wherever it can: with analyzers, banned APIs, and public API files for .NET, with lint
settings for Angular, and with architecture tests that run this repository's own published checks.

## Building

Install the .NET SDK version in [`global.json`](global.json), Node.js 24 or later, and Docker or Podman, which the
Postgres tests use. Then, from the root:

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

To test the templates, run `scripts/check-templates.sh` from the root. It creates a repository and its client, and
builds and tests them against the packages you packed.

GitHub Actions publishes a release when a tag is pushed; see [`docs/releasing.md`](docs/releasing.md).

## License

[MIT](LICENSE).
