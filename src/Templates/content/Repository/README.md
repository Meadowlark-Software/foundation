# Starling

A Meadowlark service: a web API on Postgres that serves its own Angular client, built from vertical slices on the
[Meadowlark Foundation](https://github.com/Meadowlark-Software/foundation) packages. [`AGENTS.md`](AGENTS.md) maps the
repository and holds its rules.

## Getting started

You need the .NET SDK named in `global.json`, Node.js, the [Aspire CLI](https://aspire.dev), and Docker or Podman.

1. Make the client, once, from the repository's root, then generate its API types and commit it:

   ```bash
   npx -p @angular/cli -p @meadowlark-software/schematics ng new angular-app --collection @meadowlark-software/schematics --product Starling --slice Notes --item Note
   cd angular-app && npm run api:types
   ```

2. Run everything (Postgres, the migration job, the API and the client) and open the dashboard it prints:

   ```bash
   aspire run
   ```

Sign-in is yours to add: `AddCookieSignIn` keeps the session once the app has checked who someone is and called
`HttpContext.SignInAsync`, naming them in the `Name` claim. Until then every API endpoint answers 401. To end sessions
on the server, such as every session of a person who changes their password, keep them in the database with
`AddPostgresSessions` on `HostContext` in `src/Host.Persistence`, and add a migration with `scripts/add-migration.sh Host
AddSessions`.

The API keeps ASP.NET's data protection keys, which protect the session cookie, in the `host` schema of its database
(`AddPostgresDataProtection` on `HostContext`), so a restart or a deploy signs no one out, and every process of the API
reads the cookies any of them wrote.

## Day to day

- **A new slice.** `dotnet new meadowlark-slice -n Orders --item Order --product Starling` adds `src/Orders`, `Orders.Services`,
  `Orders.Persistence`, `Orders.WebApi` and `test/Orders.Tests`, adds them to the solution and references them from the
  hosts. Then call `builder.AddOrders(Database)` and `api.MapOrders()` in `src/Web.Api.Host/Program.cs` and
  `builder.AddOrdersMigration(Database)` in `src/Persistence.Migrations.Host/Program.cs`, run `scripts/update-api.sh`,
  and add the client's page with `npx ng generate slice --slice Orders --item Order` in `angular-app/`.
- **A migration.** `scripts/add-migration.sh Notes AddTags`; the migration job applies it on the next start.
- **An API change.** `scripts/update-api.sh` commits the new OpenAPI document and the client's types; a test fails
  until it has run.
