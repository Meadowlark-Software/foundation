# Starling

Starling is a Meadowlark service: a web API that serves its own Angular client, on Postgres, built from vertical slices.

Read [`docs/agents/AGENTS.md`](docs/agents/AGENTS.md), [`docs/agents/csharp.md`](docs/agents/csharp.md) and
[`docs/agents/angular.md`](docs/agents/angular.md) before changing anything; they bind here, with the project rules
below. Read [`docs/agents/commits.md`](docs/agents/commits.md) before committing, and
[`docs/agents/writing-rules.md`](docs/agents/writing-rules.md) before changing a rule. The files in `docs/agents/` are
temporary copies of the shared rules: change them there, never here.

```text
Angular → Web.Api.Host (endpoints from X.WebApi) → X.Services → X.Persistence → Postgres (one schema per slice)
```

## Map

| Path | What it is |
| --- | --- |
| `src/AppHost/` | The Aspire app host: Postgres, the migration job, the API and the client, run together with `aspire run` |
| `src/Web.Api.Host/` | The API's composition root: the web defaults, sign-in, each slice's services and endpoints, and the client's files |
| `src/Persistence.Migrations.Host/` | The migration job: migrates each slice's schema and the host's, keeps the application role in step, and exits |
| `src/Host.Persistence/` | What the API keeps that belongs to no slice: `HostContext`, in the `host` schema, with ASP.NET's data protection keys |
| `src/Notes/` | The notes slice's contracts: the requests and answers its API takes and gives |
| `src/Notes.Services/` | What the notes slice does, behind `INoteService`, and the repository interface it needs |
| `src/Notes.Persistence/` | The notes slice's `DbContext`, in the `notes` schema, its migrations and its repository |
| `src/Notes.WebApi/` | The notes slice's endpoints, mapped under `/api/notes` |
| `test/Notes.Tests/` | The notes slice's tests: its service, its repository against a real Postgres, and its endpoints |
| `test/Architecture.Tests/` | Holds the repository to the dependency table below, and the committed API document to the API |
| `openapi/` | The API's OpenAPI document, committed; the client's types are generated from it |
| `angular-app/` | The Angular client, made by `@meadowlark-software/schematics` |
| `scripts/` | `add-migration.sh` and `update-api.sh` |
| `docs/agents/` | Temporary copies of the shared agent rules |

## Dependencies

| Project | May reference |
| --- | --- |
| `AppHost` | No project; the Aspire hosting packages |
| `Web.Api.Host` | `Host.Persistence`, `Notes.Persistence`, `Notes.WebApi`; the `ServiceDefaults`, `Web` and OpenAPI packages |
| `Persistence.Migrations.Host` | `Host.Persistence`, `Notes.Persistence`; the `ServiceDefaults` and EF design packages |
| `Host.Persistence` | No project; the `Persistence.Postgres` package |
| `Notes` | No project and no package |
| `Notes.Services` | `Notes` |
| `Notes.Persistence` | `Notes.Services`; the `Persistence.Postgres` package |
| `Notes.WebApi` | `Notes.Services`; the `Web` package and the ASP.NET Core framework |
| `Architecture.Tests` | No project; the `Architecture.Xunit` and `Platform` packages |
| `Notes.Tests` | `Notes.Persistence`, `Notes.WebApi`; the `Persistence.Postgres.Testing`, `Web.Testing` and `TimeProvider.Testing` packages |

`test/Architecture.Tests` enforces this table. A slice's projects reference only the slice's own projects and the
hosts; slices never reference each other. `dotnet new meadowlark-slice` adds a slice; add its rows here.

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

1. **The API document in `openapi/` changes only through `scripts/update-api.sh`, in the same commit as the API change
   and the client's regenerated types.**
   **Enforced by.** `ApiDocumentTests`, and the client's `api:types:check`.

2. **Migrations are added only with `scripts/add-migration.sh <Slice> <Name>`, or `Host` for `HostContext`.**

## Overrides

None.

## Existing code not to copy

None.
