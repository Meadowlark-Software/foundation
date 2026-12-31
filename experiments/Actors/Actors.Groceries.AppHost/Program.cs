using Aspire.Hosting;
using Aspire.Hosting.Docker;
using Aspire.Hosting.Dotnet;
using Meadowlark.Foundation.AppHost;

// Writes the Compose file with which the app runs on a server, beside the other sites there. deploy/pack.sh runs it, and it does nothing else.
var builder = DistributedApplication.CreateBuilder(args);
if (!builder.ExecutionContext.IsPublishMode)
{
    throw new InvalidOperationException("This only writes the Compose file. Run Actors.Groceries/deploy/pack.sh, or to try the app, run Actors.Groceries.");
}

var compose = builder.AddDockerComposeEnvironment("groceries").WithDashboard(false).WithServicesRestartedUnlessStopped().WithJournaldLogging();

// Only the app can reach it, as nothing else is on its network. By itself, it writes to the disk only every two minutes, and a server that
// lost its power would then lose what people were told is saved.
const string SaveAtOnce = "echo 'jetstream { store_dir: /data, sync_interval: always }' > /tmp/nats.conf && exec nats-server --config /tmp/nats.conf";
var nats = builder
    .AddContainer("groceries-nats", "nats", "2.12.15-alpine")
    .WithEntrypoint("sh")
    .WithArgs("-c", SaveAtOnce)
    .WithVolume("groceries-data", "/data")
    .WithComposeMemoryLimit(256);

var app = builder
    .AddDotnetProject("groceries-app", "../Actors.Groceries/Actors.Groceries.csproj")
    .WithEnvironment("Nats__Url", "nats://groceries-nats:4222")
    .WithEnvironment("SignIn__OpenId__Authority", "https://accounts.google.com")
    .WithEnvironment("SignIn__OpenId__ClientId", builder.AddParameter("google-client-id"))
    .WithEnvironment("SignIn__OpenId__ClientSecret", builder.AddParameter("google-client-secret", secret: true))
    .WithEnvironment("SignIn__OpenId__AllowedPeople__0", builder.AddParameter("person-1"))
    .WithEnvironment("SignIn__OpenId__AllowedPeople__1", builder.AddParameter("person-2"))
    .WithComposeMemoryLimit(512)
    .WaitFor(nats);
compose.AddCaddySite("groceries-site", builder.AddParameter("site-host"), app);

// Aspire also exposes a port that is a setting, which would have to be given on the server, and nothing uses.
compose.ConfigureComposeFile(file => file.Services["groceries-app"].Expose.Remove("${GROCERIES_APP_PORT}"));

await builder.Build().RunAsync();
