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

`src/AppHost/Program.cs` takes Postgres, the migration job, the role the API connects as and the API's health probes
from `Meadowlark.Foundation.AppHost`, whose README says what each does and how to change it, such as Postgres's image
tag. The role's password is generated on the first run and kept in the app host's user secrets.

Values for your machine alone go in `src/Web.Api.Host/appsettings.Local.json`, which git ignores and publish leaves
out. The API reads it in Development only, over `appsettings.Development.json`; user secrets and environment variables
still override it.

People sign in through an OpenID Connect provider (`AddOpenIdSignIn` in `src/Web.Api.Host/Program.cs`), such as
Microsoft Entra ID, Google, Auth0 or Keycloak. Under `aspire run` none is needed: in development with no provider set,
the client's sign-in page asks only for a name, and signs that name in, as the same person each time, with a warning in
the API's log; only a browser on the same machine may sign in this way. Each slice keeps a person's data under the `NameIdentifier` claim, the provider's `sub`, and the client
shows the `Name` claim. Each session is kept in the `host` schema of the database (`AddPostgresSessions` on
`HostContext`), so signing out ends it in every browser that holds a copy of the cookie, and
`IPersonSessions.EndAllAsync` ends every session of a person, such as one the provider has removed. Signing out also
ends every other session the person signed in to before it, as `IPersonSignOuts.SignOutEverywhereAsync` does, through
the API's `IDistributedCache`: in its own process unless it registers one every instance shares, such as Redis's, so
with more than one instance of the API, register one. Until then, the API logs a warning as it starts outside
development saying a sign-out reaches only its own instance.

To deploy, register the API with the provider as a web application whose redirect URI is
`https://<the API's host>/signin-oidc`, and give the API these settings, the secret from a secret store or the
environment, never a tracked file:

- `SignIn:OpenId:Authority`: the provider's address, such as `https://login.microsoftonline.com/<tenant>/v2.0`, whose
  `/.well-known/openid-configuration` it serves.
- `SignIn:OpenId:ClientId`: the client ID the provider gave the API.
- `SignIn:OpenId:ClientSecret`: its secret, if the provider gave one, such as `SignIn__OpenId__ClientSecret` in the
  environment or a Key Vault reference.
- `SignIn:OpenId:NameClaim`, if the provider's ID token names people in a claim other than `name`.
- `AllowedHosts`: the host names the API is reached by, separated by `;`, such as `starling.example.com`. `aspire
  publish` and `aspire deploy` ask for it as the `starling-allowed-hosts` parameter. Outside development the API refuses
  to start when it is unset or `*`, and answers 400 to a request for any other host.

Outside development the API refuses to start until `Authority` and `ClientId` are set. To sign in through the provider
under `aspire run` too, set them on the API in `src/AppHost/Program.cs`, the secret as a parameter with `secret: true`,
and register `http://localhost:<the client's port>/signin-oidc` with the provider as well; the client's development
server sends `/signin-oidc` on to the API with the rest of `/api`. Signing out ends the session here, not at the
provider.

The API reads ASP.NET's data protection keys, which protect the session cookie and the sessions, from the same schema,
so a restart or a deploy signs no one out, and every process of the API reads the cookies any of them wrote. The
migration job stores them, a year ahead, and the API may only read them, so whoever could write as the API cannot add a
key they know and forge sessions with it. The job runs at each deploy; a service left a year without one stops being
able to sign anyone in until it runs again. Outside development the keys are encrypted before they are stored, and the
API and the migration job each refuse to start until `DataProtection:Protection` says how, with the same settings for
both. The app host sets them when it publishes to a compute environment it adds:

- To Docker Compose, `builder.AddDockerComposeEnvironment(...)` from `Aspire.Hosting.Docker`,
  `WithCertificateDataProtection()`, in `src/AppHost/Program.cs`, mounts the PFX file the
  `data-protection-certificate-file` parameter names on the Docker host into both, with the
  `data-protection-certificate-password` secret, and sets the `Certificate` way. Make one with
  `openssl req -x509 -newkey rsa:3072 -nodes -days 3650 -subj /CN=starling-data-protection -keyout key.pem -out cert.pem`
  and `openssl pkcs12 -export -inkey key.pem -in cert.pem -out data-protection.pfx`, and keep a copy apart from the
  server: losing it signs everyone out.
- To Azure Container Apps, replace those two calls with `WithKeyVaultDataProtection(vault)`, from
  `Meadowlark.Foundation.AppHost.Azure`, on both, with a vault from `builder.AddAzureKeyVault`: the deploy makes the
  key, gives both identities the role to use it and sets the `AzureKeyVault` way.

Elsewhere, set the settings yourself:

- `Certificate`: `DataProtection:CertificatePath` names a PFX file, such as a mounted secret, and
  `DataProtection:CertificatePassword` its password. After a rotation, keep the old one in
  `DataProtection:PreviousCertificates:0:Path` and `:Password` until the keys it encrypted expire, a year at most.
- `AzureKeyVault`: `DataProtection:KeyVaultKeyId` names an RSA key in Azure Key Vault, such as
  `https://<vault>.vault.azure.net/keys/data-protection`, that the identities of the migration job, which wraps keys,
  and the API, which unwraps them, may use (the Key Vault Crypto User role).
  `DataProtection:ManagedIdentityClientId`, if set, names the managed identity to reach it as; unset, each process
  signs in as `DefaultAzureCredential` does, which takes `AZURE_CLIENT_ID`.

`Meadowlark.Foundation.DataProtection` reads these settings only when the host starts or the keys are first used, so a
test can build the API's host without them, and builds in `Certificate`; `AzureKeyVaultProtection.FromConfiguration`,
from `Meadowlark.Foundation.DataProtection.Azure`, adds `AzureKeyVault`. To protect them another way, call
`SharedDataProtection.FromConfiguration` with a way that names the settings of the `DataProtection` section it needs.
`DataProtection:ApplicationName`, if set, is the name values are protected under, which a worker that reads what the
API protected shares with it; unset, it is the API's own.

## Publishing

The API serves the client's pages from its `wwwroot`. The app host's `WithClient`, in `src/AppHost/Program.cs`, puts
them there when it is published: `aspire publish` and `aspire deploy` build the client in a Node.js image, with
`npm ci` and `npm run build` in `angular-app/`, on the version `angular-app/.nvmrc` names, and copy its build,
`angular-app/dist/starling-app/browser/`, into the API's image. The client itself is never deployed. `dotnet build`
and `dotnet publish` never run npm: in development, `aspire run` serves the pages from the client's development server.

## Day to day

- **A new slice.** `dotnet new meadowlark-slice -n <Slices> --item <Slice> --product Starling`, with the new slice's
  plural and singular names, such as `Invoices` and `Invoice`, adds `src/<Slices>`, `<Slices>.Services`,
  `<Slices>.Persistence`, `<Slices>.WebApi` and `test/<Slices>.Tests`, adds them to the solution and references them
  from the hosts. Then call `builder.Add<Slices>(Database)` and `api.Map<Slices>()` in `src/Web.Api.Host/Program.cs` and
  `builder.Add<Slices>Migration(Database)` in `src/Persistence.Migrations.Host/Program.cs`, with the `using` lines they
  need, run `scripts/update-api.sh`, and add the client's page with
  `npx ng generate slice --slice <Slices> --item <Slice>` in `angular-app/`.
- **A migration.** `scripts/add-migration.sh Notes AddTags`; the migration job applies it on the next start.
- **An API change.** `scripts/update-api.sh` rebuilds the API, copies its new OpenAPI document to `openapi/` and
  regenerates the client's types; commit them with the change. `ApiDocumentTests` fails when it has not run, after
  writing the document itself. The build writes the document by starting the API, with no database: the Meadowlark
  packages see that build and keep it off one, so the contexts need no connection string, the data protection keys are
  kept in memory and no scheduled job runs. Something of your own the API starts that would reach outside, such as a
  hosted service, checks `ApiDocumentBuild.IsRunning`.
- **Removing a slice.** Undo what adding it did, then clear what it left in the database:
  1. Remove the `builder.Add<Slices>(Database)` and `api.Map<Slices>()` calls and their `using` lines from
     `src/Web.Api.Host/Program.cs`, and `builder.Add<Slices>Migration(Database)` and its `using` line from
     `src/Persistence.Migrations.Host/Program.cs`.
  2. Remove the hosts' references to it: `dotnet reference remove src/<Slices>.Persistence/<Slices>.Persistence.csproj
     src/<Slices>.WebApi/<Slices>.WebApi.csproj --project src/Web.Api.Host/Web.Api.Host.csproj`, and
     `dotnet reference remove src/<Slices>.Persistence/<Slices>.Persistence.csproj --project
     src/Persistence.Migrations.Host/Persistence.Migrations.Host.csproj`.
  3. Take its five projects out of the solution with `dotnet sln remove`, then delete `src/<Slices>`,
     `src/<Slices>.Services`, `src/<Slices>.Persistence`, `src/<Slices>.WebApi` and `test/<Slices>.Tests`.
  4. Run `scripts/update-api.sh`. In `angular-app/`, delete the slice's folder in `src/app/`, its entry in
     `src/app/slices.ts`, and its messages, those whose keys start with its name, in `messages/en.json`.
  5. The migration job never drops a schema, so the slice's schema, with its tables, its migration history and the
     application role's grants on them, stays in each database the job ran against. Once no deployed code uses it,
     drop it as the database's administrator, which drops the grants with it: `DROP SCHEMA <name> CASCADE;`, with the
     name in `<Slices>Context.Schema`.
