# Meadowlark.Foundation.Templates

`dotnet new` templates for a Meadowlark service: a whole repository, and a slice to add to one.

```bash
dotnet new install Meadowlark.Foundation.Templates
dotnet new meadowlark -n Wren --slice Orders --item Order
```

`meadowlark` creates a repository named for the product, with its first slice:

- `src/Web.Api.Host`, the API on `AddServiceDefaults`, `AddWebDefaults` and `UseWebDefaults`, serving the client's
  files, which `dotnet publish` builds into its `wwwroot`, and its OpenAPI document, written to `openapi/` at build time
  by `scripts/update-api.sh`.
- `src/Persistence.Migrations.Host`, the migration job, which keeps the application role in step and stores a year of
  data protection keys ahead.
- `src/Host.Persistence`, with `HostContext` and its two migrations, in the `host` schema, where the API reads
  ASP.NET's data protection keys, encrypted outside development, so a restart or a deploy signs no one out and every
  replica reads the others' cookies, and each session, so signing out ends it in every browser.
- `src/AppHost`, an Aspire host that runs Postgres, the migration job, the API and the client.
- The slice: `src/Orders` (its contracts), `src/Orders.Services`, `src/Orders.Persistence` with its first migration,
  `src/Orders.WebApi` and `test/Orders.Tests`, against a real Postgres.
- `test/Architecture.Tests`, which holds the repository to its dependency table, its solution and its API document,
  and checks that the migration job migrates the context of every `*.Persistence` project.
- `AGENTS.md` with the map, the dependency table, the finish commands and the project rules; copies of the shared rules
  in `docs/agents/`; `scripts/add-migration.sh`; the CI workflow and Dependabot's weekly updates; and every package
  version in `Directory.Packages.props`.

The Angular client, in `angular-app/`, is made by `@meadowlark-software/schematics`, as the new repository's `README.md`
says.

`--slice` is the slice's plural name and `--item` the name of one of its items; the ports the hosts listen on are
chosen at random. Run `dotnet build` and `dotnet test`, with Docker or Podman running, and both pass.

`meadowlark-slice` adds a slice to a repository made this way, run from its root:

```bash
dotnet new meadowlark-slice -n Invoices --item Invoice --product Wren
```

It creates the slice's five projects, adds them to the solution and references them from the API and migration hosts,
through `dotnet sln add` and `dotnet reference add`; if either fails, it prints the command to run instead. `dotnet new`
asks before it runs `dotnet sln add`, which it runs as a command (`--allow-scripts yes` skips the question), since its
own action follows references and fails on a project two others reference. Then it prints the three lines to add by
hand, which the template engine cannot write into a file it did not create: `builder.AddInvoices(Database)` and
`api.MapInvoices()` in the API host, and `builder.AddInvoicesMigration(Database)` in the migration host. `AGENTS.md`'s
dependency table and the architecture tests cover every slice by name pattern, so neither changes. Last,
`scripts/update-api.sh` updates the API document, and `ng generate slice` from `@meadowlark-software/schematics` adds
the slice's page to the client.

The package versions in a new repository are those this release of the templates was tested with. Raise them as any
repository does; every Meadowlark package takes the one version in `MeadowlarkFoundationVersion`, in
`Directory.Packages.props`.
