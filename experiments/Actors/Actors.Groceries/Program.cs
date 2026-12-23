using Meadowlark.Foundation.Actors;
using Meadowlark.Foundation.Actors.Groceries;
using Meadowlark.Foundation.Actors.Nats;
using NATS.Client.Core;

// "--urls http://0.0.0.0:5080" lets phones on the same network in, and "--nats" says where the server is.
var builder = WebApplication.CreateSlimBuilder(args);
builder.WebHost.UseUrls(builder.Configuration["urls"] ?? "http://localhost:5080");
builder.Logging.AddFilter("Microsoft.AspNetCore", LogLevel.Warning);
builder.Services.ConfigureHttpJsonOptions(json =>
{
    json.SerializerOptions.TypeInfoResolverChain.Insert(0, WebJson.Default);

    // Those of the context itself do not count here, and what a request leaves out would be null.
    json.SerializerOptions.RespectNullableAnnotations = true;
    json.SerializerOptions.RespectRequiredConstructorParameters = true;
});
await using var app = builder.Build();

await using var nats = new NatsConnection(new NatsOpts { Url = app.Configuration["nats"] ?? "nats://localhost:4222" });
var options = new ActorNodeOptions
{
    Name = "groceries",
    ActorFailed = (actor, error) => app.Logger.LogError(error, "{Actor} failed.", actor),
    Replaced = app.Lifetime.StopApplication,
};
await using var node = new ActorNode(options, await NatsActors.OpenAsync(nats, "groceries", CancellationToken.None), TimeProvider.System);
node.Serve(GroceryMessage.Kind, _ => new GroceryList());
node.Serve(WeekMessage.Kind, _ => new Week());
node.Serve(CookbookMessage.Kind, _ => new Cookbook());
node.Serve(HabitsMessage.Kind, _ => new Habits());
await node.StartAsync(CancellationToken.None);

app.UseDefaultFiles();
app.UseStaticFiles();
Api.Map(app, node, new Live(node, TimeProvider.System, app.Lifetime.ApplicationStopping));
await app.RunAsync();
