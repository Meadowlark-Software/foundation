using Meadowlark.Foundation.AppHost;

var builder = DistributedApplication.CreateBuilder(args);

// Postgres, and the migration job, which runs first and keeps the role the API connects as in step; the API never gets
// the administrator's login.
var database = builder.AddServiceDatabase("starling", "../Persistence.Migrations.Host/Persistence.Migrations.Host.csproj");

// The API serves the client from its own origin. Run here, the client's development server serves the pages and sends
// /api on to the API; published, the client's build is copied into the API's image, and no development server is.
var api = builder
    .AddDotnetProject("starling-api", "../Web.Api.Host/Web.Api.Host.csproj")
    .WithServiceDatabase(database)
    .WithHealthProbes()
    .WithClient("starling-client", "../../angular-app", "dist/starling-app/browser");

// A deployment names the hosts the API answers for, such as starling.example.com, separated by ';': outside Development
// the API refuses to start without them. Under aspire run it answers for any, as the client's development server
// reaches it by a name of its own.
if (builder.ExecutionContext.IsPublishMode)
{
    api.WithEnvironment("AllowedHosts", builder.AddParameter("starling-allowed-hosts"));
}

await builder.Build().RunAsync();
