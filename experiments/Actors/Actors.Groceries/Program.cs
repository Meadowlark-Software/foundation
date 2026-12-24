using Meadowlark.Foundation.Actors.Groceries;
using Meadowlark.Foundation.Actors.Web;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.AddFilter("Microsoft.AspNetCore", LogLevel.Warning);
builder.AddNatsActors("groceries", Groceries.Serve);
builder.AddGroceries();

await using var app = builder.Build();
app.UseGroceries();
await app.RunAsync();
