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
| `src/AppHost/` | The Aspire app host: Postgres, the migration job, the API and its client, from the Foundation AppHost package, run together with `aspire run`; published, the client's build goes into the API's image |
| `src/Web.Api.Host/` | The API's composition root: the web defaults, sign-in, each slice's services and endpoints, and the client's files |
| `src/Persistence.Migrations.Host/` | The migration job: migrates each slice's schema and the host's, stores a year of data protection keys ahead, keeps the application role in step, and exits |
| `src/Host.Persistence/` | What the API keeps that belongs to no slice: `HostContext`, in the `host` schema, with ASP.NET's data protection keys, which only the migration job stores, encrypted with a certificate or a Key Vault key, and the sessions |
| `src/X/` | Slice X's contracts, such as `src/Notes/`: the requests and answers its API takes and gives |
| `src/X.Services/` | What slice X does, such as `INoteService`, and the repository interface it needs |
| `src/X.Persistence/` | Slice X's `DbContext`, in a schema of its own, its migrations, its repository, and `AddX` and `AddXMigration`, the hosts' calls |
| `src/X.WebApi/` | Slice X's endpoints, mapped by `MapX`, such as `/api/notes` |
| `test/X.Tests/` | Slice X's tests: its service, its repository against a real Postgres, and its endpoints |
| `test/AppHost.Tests/` | Builds the API and the migration job with what the app host gives each when published: their settings, and that each service can be made |
| `test/Architecture.Tests/` | Holds the repository to the dependency table below, the committed API document to the API, and the migration job to every context |
| `openapi/` | The API's OpenAPI document, committed; the client's types are generated from it |
| `angular-app/` | The Angular client, made by `@meadowlark-software/schematics` |
| `scripts/` | `add-migration.sh` and `update-api.sh` |
| `docs/agents/` | Temporary copies of the shared agent rules |

## Dependencies

| Project | May reference |
| --- | --- |
| `AppHost` | No project; the Foundation AppHost package and the Aspire hosting packages |
| `Web.Api.Host` | `Host.Persistence`, `X.Persistence`, `X.WebApi`; the `Hosting`, `ServiceDefaults`, `Web`, `Web.SignIn` and OpenAPI packages |
| `Persistence.Migrations.Host` | `Host.Persistence`, `X.Persistence`; the `ServiceDefaults` and EF design packages |
| `Host.Persistence` | No project; the `Persistence.Postgres` and `DataProtection.Azure` packages |
| `AppHost.Tests` | `AppHost`, `Persistence.Migrations.Host`, `Web.Api.Host`; the `AppHost.Testing` and `Aspire.Hosting.Testing` packages |
| `Architecture.Tests` | `Persistence.Migrations.Host`; the `Architecture.Xunit`, `Platform`, `Platform.Testing` and `Web.Testing` packages |
| `X` | No project and no package |
| `X.Services` | its own `X`; the `Platform` package, for `Page` and `PageRequest` |
| `X.Persistence` | its own `X.Services`; the `Persistence.Postgres` package |
| `X.WebApi` | its own `X.Services`; the `Web` package and the ASP.NET Core framework |
| `X.Tests` | its own `X.Persistence` and `X.WebApi`; the `Persistence.Postgres.Testing`, `Web.Testing` and `TimeProvider.Testing` packages |

`test/Architecture.Tests` enforces this table, where `X` is any slice: a slice's projects reference only the slice's
own projects, the hosts reference every slice, and slices never reference each other. A slice made by
`dotnet new meadowlark-slice` matches these rows as it is.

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
