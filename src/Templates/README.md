# Meadowlark.Foundation.Templates

`dotnet new` templates for a Meadowlark service: a whole repository, and a vertical slice to add to one.

```bash
dotnet new install Meadowlark.Foundation.Templates
dotnet new meadowlark -n Wren --slice Orders --item Order
```

## Repository

`meadowlark` creates a repository named for the product, with its first slice. `--slice` is the slice's plural name and
`--item` the name of one item; the hosts' ports are chosen at random. With Docker or Podman running, `dotnet build` and
`dotnet test` pass.

- `src/Web.Api.Host`: the API, on `AddServiceDefaults`, `AddWebDefaults`, and `UseWebDefaults`. It serves the client's
  files, which `dotnet publish` builds into its `wwwroot`, and its OpenAPI document, which `scripts/update-api.sh`
  writes to `openapi/` at build time.
- `src/Persistence.Migrations.Host`: the migration job. It keeps the application role up to date and stores a year of
  data protection keys ahead.
- `src/Host.Persistence`: `HostContext` and its migrations, in the `host` schema. It holds ASP.NET Core's data
  protection keys, encrypted outside Development, so a restart or deploy signs no one out and replicas share cookies;
  and each session, so signing out ends it in every browser.
- `src/AppHost`: an Aspire host that runs Postgres, the migration job, the API, and the client.
- The slice: `src/Orders` (contracts), `src/Orders.Services`, `src/Orders.Persistence` with its first migration,
  `src/Orders.WebApi`, and `test/Orders.Tests`, which runs against a real Postgres.
- `test/Architecture.Tests`: checks the dependency table, the solution, and the API document, and that the migration job
  migrates every `*.Persistence` project's context.
- `AGENTS.md` with the map, dependency table, finish commands, and project rules; the shared rules in `docs/agents/`;
  `scripts/add-migration.sh`; the CI workflow and weekly Dependabot updates; and every package version in
  `Directory.Packages.props`.

The Angular client, in `angular-app/`, is created with `@meadowlark-software/schematics`, as the new repository's
`README.md` describes.

## Slice

`meadowlark-slice` adds a slice to a repository created this way. Run it from the repository root:

```bash
dotnet new meadowlark-slice -n Invoices --item Invoice --product Wren
```

It creates the slice's five projects, adds them to the solution, and references them from the API and migration hosts
with `dotnet sln add` and `dotnet reference add`; if either fails, it prints the command to run instead. `dotnet new`
asks before it runs `dotnet sln add`; pass `--allow-scripts yes` to skip the question.

It then prints the lines to add by hand, which the template engine cannot write into existing files:
`builder.AddInvoices(Database)` and `api.MapInvoices()` in the API host, and `builder.AddInvoicesMigration(Database)`
in the migration host. The dependency table and architecture tests cover every slice by pattern, so they do not change.
Finally, run `scripts/update-api.sh` to update the API document, and `ng generate slice` from
`@meadowlark-software/schematics` to add the slice's page to the client.

## Package versions

A new repository uses the package versions this release of the templates was tested with. Every Meadowlark package uses
the one version in `MeadowlarkFoundationVersion`, in `Directory.Packages.props`.
