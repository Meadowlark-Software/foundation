using Meadowlark.Foundation.Actors;
using Meadowlark.Foundation.Actors.Groceries;
using Meadowlark.Foundation.Actors.Nats;
using Meadowlark.Foundation.Hosting.DependencyInjection;
using NATS.Client.Core;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.AddFilter("Microsoft.AspNetCore", LogLevel.Warning);
var settings = builder.AddSettings<NatsSettings>("Nats");
builder.AddGroceries();
builder.Services.AddSingleton(TimeProvider.System);

await using var nats = new NatsConnection(new NatsOpts { Url = settings.Url, AuthOpts = new NatsAuthOpts { Creds = settings.Credentials } });
var backend = await NatsActors.OpenAsync(nats, "groceries", CancellationToken.None, settings.MostBytes);
builder.Services.AddSingleton<ActorNode>(services =>
{
    var logger = services.GetRequiredService<ILogger<ActorNode>>();
    var options = new ActorNodeOptions
    {
        // Each container has its own, as a new version starts while the old one still runs, and would else take its name.
        Name = string.Concat((builder.Configuration["HOSTNAME"] ?? "groceries").Select(each => char.IsAsciiLetterOrDigit(each) ? each : '-')),
        ActorFailed = (actor, error) => logger.LogError(error, "{Actor} failed.", actor),
        Replaced = services.GetRequiredService<IHostApplicationLifetime>().StopApplication,
    };
    return new ActorNode(options, backend, TimeProvider.System);
});
builder.Services.AddSingleton<IActors>(services => services.GetRequiredService<ActorNode>());

await using var app = builder.Build();
var node = app.Services.GetRequiredService<ActorNode>();
node.Serve(GroceryMessage.Kind, _ => new GroceryList());
node.Serve(WeekMessage.Kind, _ => new Week());
node.Serve(CookbookMessage.Kind, _ => new Cookbook());
node.Serve(HabitsMessage.Kind, _ => new Habits());
node.Serve(SafeMessage.Kind, _ => new Safe());
await node.StartAsync(CancellationToken.None);

app.UseGroceries();
await app.RunAsync();
