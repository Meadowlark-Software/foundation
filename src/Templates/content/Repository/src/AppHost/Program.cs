using Meadowlark.Starling.AppHost;

const string Database = "starling-db";
const string ApplicationRole = "starling_app";

var builder = DistributedApplication.CreateBuilder(args);

// The API connects as a role that may change rows but not tables, which the migration job keeps in step with this
// password; only the migration job has the administrator's login.
var applicationRolePassword = builder.AddParameter(
    "starling-db-app-password", new GenerateParameterDefault { MinLength = 32, Special = false }, secret: true, persist: true);

// A container with a volume, so the data survives a restart.
var server = builder.AddPostgres("starling-postgres").WithDataVolume();
var database = server.AddDatabase(Database, "starling");
var applicationConnection = ReferenceExpression.Create(
    $"Host={server.Resource.Host};Port={server.Resource.Port};Database=starling;Username={ApplicationRole};Password={applicationRolePassword}");

// Migrates the database and exits; the API starts only once it has finished.
var migrations = builder
    .AddDotnetProject("starling-migrations", "../Persistence.Migrations.Host/Persistence.Migrations.Host.csproj")
    .WithReference(database)
    .WithEnvironment("Persistence__ApplicationRole__Name", ApplicationRole)
    .WithEnvironment("Persistence__ApplicationRole__Password", applicationRolePassword)
    .WaitFor(database);

var api = builder
    .AddDotnetProject("starling-api", "../Web.Api.Host/Web.Api.Host.csproj")
    .WithEnvironment($"ConnectionStrings__{Database}", applicationConnection)
    .WaitFor(database)
    .WaitForCompletion(migrations)
    .WithHealthProbes();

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
