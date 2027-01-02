# Starling

A Meadowlark service: a web API on Postgres that serves its own Angular client, built from vertical slices on the
[Meadowlark Foundation](https://github.com/Meadowlark-Software/foundation) packages. [`AGENTS.md`](AGENTS.md) maps the
repository and holds its rules.

## Getting started

You need the .NET SDK named in `global.json`, Node.js, the [Aspire CLI](https://aspire.dev), and Docker or Podman.

1. Create the client once, from the repository's root. Then generate its API types and commit it:

   ```bash
   npx -p @angular/cli -p @meadowlark-software/schematics ng new angular-app --collection @meadowlark-software/schematics --product Starling --slice Notes --item Note
   cd angular-app && npm run api:types
   ```

2. Run Postgres, the migration job, the API, and the client, and then open the dashboard URL that `aspire run` prints:

   ```bash
   aspire run
   ```

`src/AppHost/Program.cs` gets Postgres, the migration job, the role the API connects as, and the API's health probes
from `Meadowlark.Foundation.AppHost`. The package's README shows how to change them, such as Postgres's image tag. The
role's password is generated on the first run and kept in the app host's user secrets.

Put settings for your machine alone in `src/Web.Api.Host/appsettings.Local.json`, which Git ignores and publishing
leaves out. The API reads it only in Development. It overrides `appsettings.Development.json`, and user secrets and
environment variables override it.

## Sign-in

People sign in through an OpenID Connect provider, such as Microsoft Entra ID, Google, Auth0, or Keycloak, which
`AddOpenIdSignIn` in `src/Web.Api.Host/Program.cs` registers.

In development with no provider set, as under `aspire run`, the client's sign-in page asks only for a name. The same
name signs in as the same person each time, the API logs a warning, and only a browser on the same machine can sign in
this way.

Each slice keeps a person's data under the `NameIdentifier` claim, which is the provider's `sub`. The client shows the
`Name` claim.

`AddPostgresSessions` keeps each session in the `host` schema of the database, through `HostContext`. Signing out ends
every session of the person, in every browser and on every instance of the API, but not the provider's own session. To
sign out someone else, such as a person the provider has removed, call `IPersonSignOuts.SignOutEverywhereAsync`.

## Deploying

The app runs with Docker Compose on a server that several sites share. The
[server repository](https://github.com/Meadowlark-Software/server) says how to prepare the server and add a site, and its
shared proxy gets the site's certificate. `src/AppHost/Program.cs` says what the app needs of the server, such as each
service's memory limit.

Before the first deploy:

1. Point an `A` record for the site's name, such as `starling.example.com`, at the server. Add no `AAAA` record.
2. Register the API with the sign-in provider as a web application whose redirect URI is
   `https://<the site's name>/signin-oidc`.
3. Add the site `starling` to the server, as its repository says, with these settings in
   `/srv/starling/.env.production`. Never put one in a tracked file:

   | Setting | What it is |
   | --- | --- |
   | `SITE_HOST` | The site's name. The API answers 400 to a request for any other host |
   | `SIGN_IN_AUTHORITY` | The provider's address, which serves `/.well-known/openid-configuration`, such as `https://login.microsoftonline.com/<tenant>/v2.0` |
   | `SIGN_IN_CLIENT_ID`, `SIGN_IN_CLIENT_SECRET` | What the provider gave you. If it gave no secret, remove the line that sets it from `src/AppHost/Program.cs` |
   | `STARLING_POSTGRES_PASSWORD`, `STARLING_DB_APP_PASSWORD` | Two passwords that you generate, such as with `openssl rand -hex 32`, for the database's administrator and for the role the API connects as. Postgres keeps the administrator's from its first start |
   | `DATA_PROTECTION_CERTIFICATE_FILE`, `DATA_PROTECTION_CERTIFICATE_PASSWORD` | The path of the [certificate](#data-protection-keys) on the server, which must be in `/srv/starling/`, and its password |

4. On GitHub, create the environment `production`, which only `main` may use. The server repository's
   `connect-github.sh` then gives it the secrets that `.github/workflows/deploy.yml` reads: `DEPLOY_HOST`, `DEPLOY_KEY`,
   and `DEPLOY_KNOWN_HOSTS`.

To deploy `main`, the first time too, run the workflow: **Actions** > **Deploy** > **Run workflow**. It runs CI's checks,
packs the images and the Compose file, and sends them to the server, which refuses a version that needs a setting it does
not have, and names the setting.

`AppHost.Tests` makes the checks that a deploy makes first, so a service without a memory limit fails there. Give each
service and job that you add a limit with `WithComposeMemoryLimit`, and mark one that runs once and exits with
`PublishAsComposeJob`.

If the provider's ID token does not hold a person's name in `name`, set `SignIn__OpenId__NameClaim` on the API in
`src/AppHost/Program.cs`. To use the provider under `aspire run` too, give the API its settings there as well, and
register `http://localhost:<the client's port>/signin-oidc` with the provider. The client's development server proxies
`/signin-oidc` to the API, as it does `/api`.

## Data protection keys

ASP.NET's data protection keys protect the session cookie and the sessions. The API reads them from the `host` schema,
so a restart or a deployment signs no one out, and every process of the API reads the cookies any of them wrote.

The migration job stores the keys a year ahead, and the API can only read them, so an attacker who can write as the API
cannot add a known key and forge sessions with it. The job runs at each deployment. A service that goes a year without
one cannot sign anyone in until the job runs again.

Outside development, the keys are encrypted before they are stored, with a certificate that the API and the migration job
share. Both refuse to start without it. `WithCertificateDataProtection()` in `src/AppHost/Program.cs` mounts the
certificate's file from the server into both. Create the file with these commands, and keep a copy apart from the server,
because losing it signs everyone out:

```bash
openssl req -x509 -newkey rsa:3072 -nodes -days 3650 -subj /CN=starling-data-protection -keyout key.pem -out cert.pem
openssl pkcs12 -export -inkey key.pem -in cert.pem -out data-protection.pfx
```

Copy the file to the server, and let only the containers' user, `1654`, read it:

```bash
sudo chown 1654 /srv/starling/data-protection.pfx && sudo chmod 400 /srv/starling/data-protection.pfx
```

After a rotation, keep the old
certificate in `DataProtection:PreviousCertificates:0:Path` and `:Password` until every key it encrypted has expired,
which takes up to 15 months.

The settings are read only when the host starts or the keys are first used, so a test can build the API's host without
them. To encrypt the keys another way, call `SharedDataProtection.FromConfiguration` with a way that names the settings
it needs from the `DataProtection` section.

`DataProtection:ApplicationName` sets the name values are protected under. The default is the API's own name. A worker
that reads what the API protected must use the same name.

## Publishing

The API serves the client's pages from its `wwwroot`. Publishing puts them there, through `WithClient` in
`src/AppHost/Program.cs`. It builds the client in a Node.js image, with `npm ci` and `npm run build` in
`angular-app/`, on the version `angular-app/.nvmrc` names, and copies `angular-app/dist/starling-app/browser/` into the
API's image. The client itself is never deployed.

`dotnet build` and `dotnet publish` never run npm. In development, `aspire run` serves the pages from the client's
development server.

## Day to day

- **A new slice.** Run `scripts/add-slice.sh` with the slice's plural and singular names, such as
  `scripts/add-slice.sh Invoices Invoice`. It needs the templates, which
  `dotnet new install Meadowlark.Foundation.Templates` installs. The script:
  1. Runs `dotnet new meadowlark-slice`, which adds `src/<Slices>`, `src/<Slices>.Services`,
     `src/<Slices>.Persistence`, `src/<Slices>.WebApi`, and `test/<Slices>.Tests` to the solution, and references them
     from the hosts.
  2. Calls `builder.Add<Slices>(Database)` and `api.Map<Slices>()` in `src/Web.Api.Host/Program.cs`, and
     `builder.Add<Slices>Migration(Database)` in `src/Persistence.Migrations.Host/Program.cs`, with the `using` lines
     they need.
  3. Runs `scripts/update-api.sh`.
  4. Adds the client's page: in `angular-app/`, it runs `npx ng generate slice --slice <Slices> --item <Slice>`.

  If it cannot find where to add the calls, it changes nothing; take these steps by hand.
- **A migration.** Run `scripts/add-migration.sh Notes AddTags`. The migration job applies it on the next start.
- **An API change.** Run `scripts/update-api.sh`, which rebuilds the API, copies its new OpenAPI document to `openapi/`,
  and regenerates the client's types. Commit them with the change. If you did not run it, `ApiDocumentTests` writes the
  document itself and fails.

  The build writes the document by starting the API without a database. The Meadowlark packages detect that build, so
  the contexts need no connection string, the data protection keys are kept in memory, and no scheduled job runs. If you
  add something that reaches outside the process at startup, such as a hosted service, check
  `ApiDocumentBuild.IsRunning` first.
- **Removing a slice.** Undo what adding it did, and then remove its data from the database:
  1. Remove the `builder.Add<Slices>(Database)` and `api.Map<Slices>()` calls and their `using` lines from
     `src/Web.Api.Host/Program.cs`, and `builder.Add<Slices>Migration(Database)` and its `using` line from
     `src/Persistence.Migrations.Host/Program.cs`.
  2. Remove the hosts' references to it: `dotnet reference remove src/<Slices>.Persistence/<Slices>.Persistence.csproj
     src/<Slices>.WebApi/<Slices>.WebApi.csproj --project src/Web.Api.Host/Web.Api.Host.csproj`, and
     `dotnet reference remove src/<Slices>.Persistence/<Slices>.Persistence.csproj --project
     src/Persistence.Migrations.Host/Persistence.Migrations.Host.csproj`.
  3. Remove its five projects from the solution with `dotnet sln remove`. Then delete `src/<Slices>`,
     `src/<Slices>.Services`, `src/<Slices>.Persistence`, `src/<Slices>.WebApi`, and `test/<Slices>.Tests`.
  4. Run `scripts/update-api.sh`. In `angular-app/`, delete the slice's folder in `src/app/`, its entry in
     `src/app/slices.ts`, and the messages in `messages/en.json` whose keys start with its name.
  5. Once no deployed code uses the slice's schema, drop it as the database's administrator in each database the
     migration job ran against, because the job never drops a schema: `DROP SCHEMA <name> CASCADE;`, with the name in
     `<Slices>Context.Schema`. This also drops its tables, its migration history, and the application role's grants.
