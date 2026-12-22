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

Register the API with the provider as a web application whose redirect URI is `https://<the API's host>/signin-oidc`.
Then give the API these settings. Take the secret from a secret store or the environment, never from a tracked file:

- `SignIn:OpenId:Authority`: the provider's address, which serves `/.well-known/openid-configuration`, such as
  `https://login.microsoftonline.com/<tenant>/v2.0`.
- `SignIn:OpenId:ClientId`: the client ID the provider gave the API.
- `SignIn:OpenId:ClientSecret`: the client secret, if the provider gave one, such as from `SignIn__OpenId__ClientSecret`
  in the environment or a Key Vault reference.
- `SignIn:OpenId:NameClaim`: the claim that holds a person's name, if the provider's ID token does not use `name`.
- `AllowedHosts`: the host names the API is reached by, separated by `;`, such as `starling.example.com`.
  `aspire publish` and `aspire deploy` ask for it as the `starling-allowed-hosts` parameter. The API answers 400 to a
  request for any other host.

Outside development, the API refuses to start until `Authority` and `ClientId` are set, and while `AllowedHosts` is
unset or `*`.

To use the provider under `aspire run` too, set `Authority`, `ClientId`, and the secret on the API in
`src/AppHost/Program.cs`, with the secret as a parameter with `secret: true`. Also register
`http://localhost:<the client's port>/signin-oidc` with the provider. The client's development server proxies
`/signin-oidc` to the API, as it does `/api`.

## Data protection keys

ASP.NET's data protection keys protect the session cookie and the sessions. The API reads them from the `host` schema,
so a restart or a deployment signs no one out, and every process of the API reads the cookies any of them wrote.

The migration job stores the keys a year ahead, and the API can only read them, so an attacker who can write as the API
cannot add a known key and forge sessions with it. The job runs at each deployment. A service that goes a year without
one cannot sign anyone in until the job runs again.

Outside development, the keys are encrypted before they are stored. The API and the migration job each refuse to start
until `DataProtection:Protection` says how, and both must have the same settings. The app host sets them when it
publishes to a compute environment you add:

- **Docker Compose**, added with `builder.AddDockerComposeEnvironment(...)` from `Aspire.Hosting.Docker`. The
  `WithCertificateDataProtection()` calls in `src/AppHost/Program.cs` select `Certificate` and mount a PFX file from the
  Docker host into both. The `data-protection-certificate-file` parameter names the file, and the
  `data-protection-certificate-password` secret holds its password. Create the file with
  these commands, and keep a copy apart from the server, because losing it signs everyone out:

  ```bash
  openssl req -x509 -newkey rsa:3072 -nodes -days 3650 -subj /CN=starling-data-protection -keyout key.pem -out cert.pem
  openssl pkcs12 -export -inkey key.pem -in cert.pem -out data-protection.pfx
  ```

- **Azure Container Apps.** Replace both calls with `WithKeyVaultDataProtection(vault)` from
  `Meadowlark.Foundation.AppHost.Azure`, with a vault from `builder.AddAzureKeyVault`. The deployment creates the key,
  gives both identities the role to use it, and selects `AzureKeyVault`.

For any other target, set `DataProtection:Protection` and its settings yourself:

- `Certificate`: `DataProtection:CertificatePath` names a PFX file, such as a mounted secret, and
  `DataProtection:CertificatePassword` is its password. After a rotation, keep the old certificate in
  `DataProtection:PreviousCertificates:0:Path` and `:Password` until every key it encrypted has expired, which takes up
  to 15 months.
- `AzureKeyVault`: `DataProtection:KeyVaultKeyId` names an RSA key in Azure Key Vault, such as
  `https://<vault>.vault.azure.net/keys/data-protection`. The migration job, which wraps keys, and the API, which
  unwraps them, must be allowed to use it, such as through the Key Vault Crypto User role.
  `DataProtection:ManagedIdentityClientId` names the managed identity to use. If it is not set, each process signs in as
  `DefaultAzureCredential` does, which uses `AZURE_CLIENT_ID`.

The settings are read only when the host starts or the keys are first used, so a test can build the API's host without
them. `Certificate` is built into `Meadowlark.Foundation.DataProtection`, and
`AzureKeyVaultProtection.FromConfiguration` from `Meadowlark.Foundation.DataProtection.Azure` adds `AzureKeyVault`. To
encrypt the keys another way, call `SharedDataProtection.FromConfiguration` with a way that names the settings it needs
from the `DataProtection` section.

`DataProtection:ApplicationName` sets the name values are protected under. The default is the API's own name. A worker
that reads what the API protected must use the same name.

## Publishing

The API serves the client's pages from its `wwwroot`. `aspire publish` and `aspire deploy` put them there, through
`WithClient` in `src/AppHost/Program.cs`. They build the client in a Node.js image, with `npm ci` and `npm run build` in
`angular-app/`, on the version `angular-app/.nvmrc` names, and copy `angular-app/dist/starling-app/browser/` into the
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
