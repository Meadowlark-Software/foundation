# Meadowlark.Foundation.Templates

`dotnet new` templates for a Meadowlark service: a whole repository, and a slice to add to one.

```bash
dotnet new install Meadowlark.Foundation.Templates
dotnet new meadowlark -n Wren --slice Orders --item Order
```

`meadowlark` creates a repository named for the product, with its first slice:

- `src/Web.Api.Host`, the API on `AddServiceDefaults` and `AddWebDefaults`, serving the client's files and its
  OpenAPI document, written to `openapi/` at build time by `scripts/update-api.sh`.
- `src/Persistence.Migrations.Host`, the migration job, which keeps the application role in step.
- `src/Host.Persistence`, with `HostContext` and its first migration, in the `host` schema, where the API keeps
  ASP.NET's data protection keys, so a restart or a deploy signs no one out and every replica reads the others'
  cookies.
- `src/AppHost`, an Aspire host that runs Postgres, the migration job, the API and the client.
- The slice: `src/Orders` (its contracts), `src/Orders.Services`, `src/Orders.Persistence` with its first migration,
  `src/Orders.WebApi` and `test/Orders.Tests`, against a real Postgres.
- `test/Architecture.Tests`, which holds the repository to its dependency table, its solution and its API document.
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

It creates the slice's five projects and then prints what to do by hand: add them to the solution, reference them from
the hosts, call their registrations, add their rows to `AGENTS.md` and run `scripts/update-api.sh`. The template engine
cannot be trusted to change a project it did not create, so nothing outside the new folders is touched.

The package versions in a new repository are those this release of the templates was tested with. Raise them as any
repository does.
