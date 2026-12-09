using Meadowlark.Foundation.AppHost;

var builder = DistributedApplication.CreateBuilder(args);

// Postgres, and the migration job, which runs first and keeps the role the API connects as in step; the API never gets
// the administrator's login.
var database = builder.AddServiceDatabase("starling", "../Persistence.Migrations.Host/Persistence.Migrations.Host.csproj");

var api = builder
    .AddDotnetProject("starling-api", "../Web.Api.Host/Web.Api.Host.csproj")
    .WithServiceDatabase(database)
    .WithHealthProbes();

// A deployment names the hosts the API answers for, such as starling.example.com, separated by ';': outside Development
// the API refuses to start without them. Under aspire run it answers for any, as the client's development server
// reaches it by a name of its own.
if (builder.ExecutionContext.IsPublishMode)
{
    api.WithEnvironment("AllowedHosts", builder.AddParameter("starling-allowed-hosts"));
}

// The client's development server serves the pages and sends /api on to the API, so the site is one origin, as it is
// when the API serves the client's build. It runs only here: a deployment serves the client's build from the API, and
// must never publish a development server.
if (builder.ExecutionContext.IsRunMode)
{
    builder
        .AddJavaScriptApp("starling-client", "../../angular-app", "start")
        .WithReference(api)
        .WaitFor(api)
        .WithHttpEndpoint(env: "PORT")
        .WithExternalHttpEndpoints();
}

await builder.Build().RunAsync();
