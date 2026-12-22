using Meadowlark.Foundation.AppHost;

var builder = DistributedApplication.CreateBuilder(args);

// The migration job runs first and keeps the role the API connects as in step; the API never gets the administrator's
// login.
var database = builder.AddServiceDatabase("starling", "../Persistence.Migrations.Host/Persistence.Migrations.Host.csproj");

var api = builder
    .AddDotnetProject("starling-api", "../Web.Api.Host/Web.Api.Host.csproj")
    .WithServiceDatabase(database)
    .WithHealthProbes();

// The API serves the client from its own origin. Run here, the client's development server serves the pages and sends
// /api on to the API; published, the client's build is copied into the API's image, and no development server is. A
// statement of its own, because WithClient returns the client's builder, not the API's.
api.WithClient("starling-client", "../../angular-app", "dist/starling-app/browser");

// A deployment names the hosts the API answers for, such as starling.example.com, separated by ';': outside Development
// the API refuses to start without them. Under aspire run it answers for any, as the client's development server
// reaches it by a name of its own.
api.WithAllowedHosts(ReferenceExpression.Create($"{builder.AddParameter("starling-allowed-hosts")}"));

// Published to Docker Compose, the migration job, which stores the data protection keys, and the API, which reads them,
// encrypt them with the certificate the deploy names; on Azure Container Apps, WithKeyVaultDataProtection, from
// Meadowlark.Foundation.AppHost.Azure, takes their place. Run here, the keys need no encryption.
database.Migrations.WithCertificateDataProtection();
api.WithCertificateDataProtection();

await builder.Build().RunAsync();
