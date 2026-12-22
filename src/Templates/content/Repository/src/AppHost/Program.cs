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

// A deployment sets the hosts the API answers for, separated by ';', such as starling.example.com. Outside Development,
// the API refuses to start without them. Under aspire run it answers for any host, because the client's development
// server uses a different one.
api.WithAllowedHosts(ReferenceExpression.Create($"{builder.AddParameter("starling-allowed-hosts")}"));

// When published to Docker Compose, the migration job, which stores the data protection keys, and the API, which reads
// them, use the certificate the deployment names. For Azure Container Apps, replace these calls with
// WithKeyVaultDataProtection from Meadowlark.Foundation.AppHost.Azure. Under aspire run, the keys are not encrypted.
database.Migrations.WithCertificateDataProtection();
api.WithCertificateDataProtection();

await builder.Build().RunAsync();
