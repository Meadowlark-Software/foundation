# Starling

Starling is a Meadowlark service: a web API that serves its own Angular client, on Postgres, built from vertical slices.

Read [`docs/agents/AGENTS.md`](docs/agents/AGENTS.md), [`docs/agents/csharp.md`](docs/agents/csharp.md),
[`docs/agents/typescript.md`](docs/agents/typescript.md) and [`docs/agents/angular.md`](docs/agents/angular.md) before
changing anything; they bind here, with the project rules below. Read [`docs/agents/commits.md`](docs/agents/commits.md)
before committing, and [`docs/agents/writing-rules.md`](docs/agents/writing-rules.md) before changing a rule. The files
in `docs/agents/` are temporary copies of the shared rules: change them there, never here.

```text
Angular → Web.Api.Host (endpoints from X.WebApi) → X.Services → X.Persistence → Postgres (one schema per slice)
```

## Map

| Path | What it is |
| --- | --- |
| `src/AppHost/` | The Aspire app host, built on the Foundation AppHost package: runs Postgres, the migration job, the API, and its client with `aspire run`; when published, puts the client's build in the API's image, and writes the Docker Compose file for the server that runs the app |
| `src/Web.Api.Host/` | The API's composition root: the web defaults, sign-in, each slice's services and endpoints, and the client's files |
| `src/Persistence.Migrations.Host/` | The migration job: migrates each slice's schema and the host's, stores data protection keys a year ahead, maintains the application role, and exits |
| `src/Host.Persistence/` | The data that belongs to no slice: `HostContext`, in the `host` schema, with the sessions and ASP.NET's data protection keys, which only the migration job stores, encrypted with a certificate |
| `src/X/` | Slice X's contracts, such as `src/Notes/`: its API's requests and responses |
| `src/X.Services/` | What slice X does, such as `INoteService`, and the repository interface it needs |
| `src/X.Persistence/` | Slice X's `DbContext`, in a schema of its own, its migrations, its repository, and `AddX` and `AddXMigration`, which the hosts call |
| `src/X.WebApi/` | Slice X's endpoints, mapped by `MapX`, such as `/api/notes` |
| `test/X.Tests/` | Slice X's tests: its service, its repository against a real Postgres, and its endpoints |
| `test/AppHost.Tests/` | Builds the API and the migration job with the settings the app host publishes, and checks that every service can be created, and that the server can run the Compose file |
| `test/Architecture.Tests/` | Checks that the projects follow the dependency table below, the committed API document matches the API, the API maps every slice, and the migration job migrates every context |
| `openapi/` | The API's committed OpenAPI document, from which the client's types are generated |
| `angular-app/` | The Angular client, created with `@meadowlark-software/schematics` |
| `.github/workflows/` | `ci.yml`, and `deploy.yml`, which a person runs to deploy `main` |
| `scripts/` | `add-slice.sh`, `add-migration.sh`, and `update-api.sh` |
| `docs/agents/` | Temporary copies of the shared agent rules |

Before writing a helper, a background job, or a test host, look for it in the Foundation packages:
[what to use for each task](https://github.com/Meadowlark-Software/foundation/blob/main/docs/finding.md).

## Dependencies

| Project | May reference |
| --- | --- |
| `AppHost` | No project; the Foundation AppHost package and the Aspire hosting packages |
| `Web.Api.Host` | `Host.Persistence`, `X.Persistence`, `X.WebApi`; the `Hosting`, `ServiceDefaults`, `Web`, `Web.SignIn` and OpenAPI packages |
| `Persistence.Migrations.Host` | `Host.Persistence`, `X.Persistence`; the `ServiceDefaults` and EF design packages |
| `Host.Persistence` | No project; the `Persistence.Postgres` package |
| `AppHost.Tests` | `AppHost`, `Persistence.Migrations.Host`, `Web.Api.Host`; the `AppHost.Testing` package |
| `Architecture.Tests` | `Persistence.Migrations.Host`, and `Web.Api.Host` only to build it first; the `Architecture`, `Platform`, `Platform.Testing`, and `Web.Testing` packages |
| `X` | No project and no package |
| `X.Services` | its own `X`; the `Platform` package, for `Page` and `PageRequest` |
| `X.Persistence` | its own `X.Services`; the `Persistence.Postgres` package |
| `X.WebApi` | its own `X.Services`; the `Web` package and the ASP.NET Core framework |
| `X.Tests` | its own `X.Persistence` and `X.WebApi`; the `Persistence.Postgres.Testing`, `Web.Testing`, and `TimeProvider.Testing` packages |

`test/Architecture.Tests` enforces this table, where `X` is any slice: a slice's projects reference only the slice's own
projects, the hosts reference every slice, and slices never reference each other. A slice made by
`scripts/add-slice.sh` matches these rows without changes.

## Finish commands

```bash
dotnet build
dotnet test
```

In `angular-app/`:

```bash
npm ci
npm run check
```

`dotnet test` needs Docker, or Podman with its Docker socket, for the Postgres tests.

## Project rules

1. **The API document in `openapi/` is never edited by hand: `scripts/update-api.sh` writes it, and it is committed with
   the API change and the client's regenerated types.**
   **Enforced by.** `ApiDocumentTests`, and the client's `api:types:check`.

2. **Migrations are added only with `scripts/add-migration.sh <Slice> <Name>`, or `Host` for `HostContext`.**

## Overrides

None.

## Existing code not to copy

None.
