using Meadowlark.Foundation.AppHost;

var builder = DistributedApplication.CreateBuilder(args);

// The migration job runs first and maintains the role the API connects as. The API never gets the administrator's login.
var database = builder.AddServiceDatabase("starling", "../Persistence.Migrations.Host/Persistence.Migrations.Host.csproj");

var api = builder
    .AddDotnetProject("starling-api", "../Web.Api.Host/Web.Api.Host.csproj")
    .WithServiceDatabase(database)
    .WithHealthProbes();

// The API serves the client from its own origin. Under aspire run, the client's development server serves the pages and
// proxies /api to the API. When published, the client's build is copied into the API's image.
api.WithClient("starling-client", "../../angular-app", "dist/starling-app/browser");

// From here on, everything is for the server, and does nothing under aspire run. The app is published as one of the sites
// that the server runs with Docker Compose, whose shared proxy sends visitors to the API. The API answers only for the
// host name in the site-host parameter.
builder.AddComposeSite("starling", api);

// The migration job stores the data protection keys and the API reads them, so both use the certificate that encrypts them.
database.Migrations.WithCertificateDataProtection();
api.WithCertificateDataProtection();

// So the app cannot use up the memory of the server's other sites. Deploying refuses a service without a limit.
api.WithComposeMemoryLimit(512);
database.Migrations.WithComposeMemoryLimit(512);
database.Server.WithComposeMemoryLimit(1024);

// The provider that people sign in with. Under aspire run, the API has a sign-in for development instead.
if (builder.ExecutionContext.IsPublishMode)
{
    api.WithEnvironment("SignIn__OpenId__Authority", builder.AddParameter("sign-in-authority"))
        .WithEnvironment("SignIn__OpenId__ClientId", builder.AddParameter("sign-in-client-id"))
        .WithEnvironment("SignIn__OpenId__ClientSecret", builder.AddParameter("sign-in-client-secret", secret: true));
}

await builder.Build().RunAsync();
