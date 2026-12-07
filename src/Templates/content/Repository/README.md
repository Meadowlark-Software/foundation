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
`HttpContext.SignInAsync`. Put a key that never changes, such as their user ID, in the `NameIdentifier` claim: each
slice keeps a person's data under it, as the sessions and rate limits do, falling back to the `Name` claim only when
there is none, and the client shows the `Name` claim. Call `HttpContext.SignOutAsync` first, so a sign-in on a
browser that already holds a session gets a new one. Until then every API endpoint answers 401. Each session is kept in
the `host` schema of the database (`AddPostgresSessions` on `HostContext`), so signing out ends it in every browser that
holds a copy of the cookie, and `IPersonSessions.EndAllAsync` ends every session of a person, such as one who changes
their password.

The API keeps ASP.NET's data protection keys, which protect the session cookie and the sessions, in the same schema, so
a restart or a deploy signs no one out, and every process of the API reads the cookies any of them wrote. Outside
development they are encrypted before they are stored, and the API refuses to start until `DataProtection:Protection`
says how:

- `Certificate`: `DataProtection:CertificatePath` names a PFX file, such as a mounted secret, and
  `DataProtection:CertificatePassword` its password.
- `AzureKeyVault`: `DataProtection:KeyId` names an RSA key in Azure Key Vault, such as
  `https://<vault>.vault.azure.net/keys/data-protection`, that the API's identity may wrap and unwrap keys with (the
  Key Vault Crypto Service Encryption User role). Make the key once, with
  `az keyvault key create --vault-name <vault> --name data-protection --kty RSA --size 3072`.

To protect them another way, add an entry to `Ways` in `src/Host.Persistence/KeyProtection.cs` that reads its own
settings from the `DataProtection` section.

## Publishing

The API serves the client's pages from its `wwwroot`. `dotnet publish src/Web.Api.Host`, which `aspire publish` and
`aspire deploy` run for the API, builds the client first, with `npm ci` and `npm run build` in `angular-app/`, and puts
its build, `angular-app/dist/starling-app/browser/`, in the published `wwwroot`. A CI job that has already built the
client passes `-p:BuildClient=false`, or sets `BuildClient=false` in the environment, and its build is taken as it is.
`dotnet build` never runs npm: in development, `aspire run` serves the pages from the client's development server.

## Day to day

- **A new slice.** `dotnet new meadowlark-slice -n Orders --item Order --product Starling` adds `src/Orders`, `Orders.Services`,
  `Orders.Persistence`, `Orders.WebApi` and `test/Orders.Tests`, adds them to the solution and references them from the
  hosts. Then call `builder.AddOrders(Database)` and `api.MapOrders()` in `src/Web.Api.Host/Program.cs` and
  `builder.AddOrdersMigration(Database)` in `src/Persistence.Migrations.Host/Program.cs`, run `scripts/update-api.sh`,
  and add the client's page with `npx ng generate slice --slice Orders --item Order` in `angular-app/`.
- **A migration.** `scripts/add-migration.sh Notes AddTags`; the migration job applies it on the next start.
- **An API change.** `scripts/update-api.sh` commits the new OpenAPI document and the client's types; a test fails
  until it has run.
